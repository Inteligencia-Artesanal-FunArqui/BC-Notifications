using OsitoPolar.Shared.Caching;
using OsitoPolar.Shared.Resilience;
using OsitoPolar.Shared.Health;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using MySql.EntityFrameworkCore.Extensions;
using OsitoPolar.Notifications.Service.Domain.Repositories;
using OsitoPolar.Notifications.Service.Domain.Services;
using OsitoPolar.Notifications.Service.Application.Internal.CommandServices;
using OsitoPolar.Notifications.Service.Application.Internal.QueryServices;
using OsitoPolar.Notifications.Service.Infrastructure.Persistence.EFC.Configuration;
using OsitoPolar.Notifications.Service.Infrastructure.Persistence.EFC.Repositories;
using OsitoPolar.Notifications.Service.Infrastructure.External.MailerSend;
using OsitoPolar.Notifications.Service.Infrastructure.Services;
using OsitoPolar.Notifications.Service.Infrastructure.External.Http;
using OsitoPolar.Notifications.Service.Shared.Infrastructure.Persistence.EFC.Configuration.Extensions;
using OsitoPolar.Notifications.Service.Shared.Infrastructure.Interfaces.ASP.Configuration;
using OsitoPolar.Notifications.Service.Shared.Domain.Repositories;
using OsitoPolar.Notifications.Service.Shared.Infrastructure.Persistence.EFC.Repositories;
using OsitoPolar.Notifications.Service.Shared.Infrastructure.Tokens.JWT.Configuration;
using OsitoPolar.Notifications.Service.Shared.Infrastructure.Tokens.JWT.Services;
using OsitoPolar.Notifications.Service.Shared.Infrastructure.Pipeline.Middleware.Extensions;
using MassTransit;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

// CORS Configuration
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAllPolicy",
        policy => policy.AllowAnyOrigin()
            .AllowAnyMethod()
            .AllowAnyHeader()
            .WithExposedHeaders("Retry-After"));
});

// Database Configuration
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("ConnectionStrings__DefaultConnection is not configured (set it via environment).");

builder.Services.AddDbContext<NotificationsDbContext>(options =>
{
    if (connectionString != null)
    {
        options.UseMySQL(connectionString)
            .EnableSensitiveDataLogging()
            .EnableDetailedErrors();
    }
});

// Register DbContext as base class for UnitOfWork and BaseRepository
builder.Services.AddScoped<DbContext>(provider => provider.GetRequiredService<NotificationsDbContext>());

// MailerSend Configuration (using IOptions pattern like monolith)
builder.Services.Configure<MailerSendConfiguration>(
    builder.Configuration.GetSection("EmailProviders:MailerSend"));

// Dependency Injection - Repositories
builder.Services.AddScoped<OsitoPolar.Notifications.Service.Shared.Infrastructure.Inbox.IInbox, OsitoPolar.Notifications.Service.Shared.Infrastructure.Inbox.EfInbox>();
builder.Services.AddScoped<INotificationRepository, NotificationRepository>();
builder.Services.AddScoped<IInAppNotificationRepository, InAppNotificationRepository>();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

// Dependency Injection - Services
builder.Services.AddScoped<IEmailCommandService, EmailCommandService>();
builder.Services.AddScoped<IInAppNotificationCommandService, InAppNotificationCommandService>();
builder.Services.AddScoped<IInAppNotificationQueryService, InAppNotificationQueryService>();
builder.Services.AddScoped<IEmailProvider, MailerSendEmailProvider>();
builder.Services.AddScoped<ITemplateRenderer, TemplateRenderer>();

// JWT Token Configuration - Must use same secret as IAM Service
builder.Services.Configure<TokenSettings>(builder.Configuration.GetSection("TokenSettings"));
if (string.IsNullOrWhiteSpace(builder.Configuration["TokenSettings:Secret"]))
    throw new InvalidOperationException("TokenSettings__Secret is not configured (set it via environment).");
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddTransient<ServiceTokenHandler>();

// Dependency Injection - ACL Facades
builder.Services.AddScoped<OsitoPolar.Notifications.Service.Interfaces.ACL.INotificationContextFacade,
    OsitoPolar.Notifications.Service.Application.ACL.NotificationContextFacade>();

// ===========================
// FASE 2: HTTP Facades for Microservices Communication
// ===========================
// Profiles Service - for getting user information (provider userId, etc.)
builder.Services.AddHttpClient<IProfilesHttpFacade, ProfilesHttpFacade>(client =>
{
    var profilesUrl = builder.Configuration["ServiceUrls:ProfilesService"]
        ?? throw new InvalidOperationException("ProfilesService URL not configured");

    client.BaseAddress = new Uri(profilesUrl);
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Add("User-Agent", "Notifications-Service/1.0");
}).AddOsitoResilience().AddHttpMessageHandler<ServiceTokenHandler>();

// Equipment Service - for getting equipment names in notifications
builder.Services.AddHttpClient<IEquipmentHttpFacade, EquipmentHttpFacade>(client =>
{
    var equipmentUrl = builder.Configuration["ServiceUrls:EquipmentService"]
        ?? throw new InvalidOperationException("EquipmentService URL not configured");

    client.BaseAddress = new Uri(equipmentUrl);
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Add("User-Agent", "Notifications-Service/1.0");
}).AddOsitoResilience().AddHttpMessageHandler<ServiceTokenHandler>();

// ServiceRequests Service - for getting owner ID from service requests (work order notifications)
builder.Services.AddHttpClient<IServiceRequestsHttpFacade, ServiceRequestsHttpFacade>(client =>
{
    var serviceRequestsUrl = builder.Configuration["ServiceUrls:ServiceRequestsService"]
        ?? throw new InvalidOperationException("ServiceRequestsService URL not configured");

    client.BaseAddress = new Uri(serviceRequestsUrl);
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Add("User-Agent", "Notifications-Service/1.0");
}).AddOsitoResilience().AddHttpMessageHandler<ServiceTokenHandler>();

// ===========================
// MassTransit + RabbitMQ Configuration
// ===========================
builder.Services.AddMassTransit(x =>
{
    // One queue per service+consumer ("notifications-<Message>"): the default name is the consumer class name, so two services with a same-named consumer would compete for one queue and split the messages.
    x.SetEndpointNameFormatter(new DefaultEndpointNameFormatter("notifications-", includeNamespace: false));

    // Register Event Consumers
    x.AddConsumer<OsitoPolar.Notifications.Service.Application.EventHandlers.WorkOrderCompletedEventConsumer>();
    x.AddConsumer<OsitoPolar.Notifications.Service.Application.EventHandlers.PaymentProcessedEventConsumer>();
    x.AddConsumer<OsitoPolar.Notifications.Service.Application.EventHandlers.EquipmentRentalCompletedEventConsumer>();
    x.AddConsumer<OsitoPolar.Notifications.Service.Application.EventHandlers.UserRegisteredEventConsumer>();

    // Configure RabbitMQ
    x.UsingRabbitMq((context, cfg) =>
    {
        var rabbitMqHost = builder.Configuration["RabbitMQ:Host"] ?? "localhost";
        var rabbitMqPort = builder.Configuration["RabbitMQ:Port"] ?? "5672";
        var rabbitMqUser = builder.Configuration["RabbitMQ:Username"] ?? "guest";
        var rabbitMqPass = builder.Configuration["RabbitMQ:Password"] is { Length: > 0 } rmqPass ? rmqPass : "guest";

        cfg.Host($"rabbitmq://{rabbitMqHost}:{rabbitMqPort}", h =>
        {
            h.Username(rabbitMqUser);
            h.Password(rabbitMqPass);
        });

        // Configure message retry policy
        cfg.UseMessageRetry(r => r.Incremental(3, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2)));

        // Auto-configure all consumers
        cfg.ConfigureEndpoints(context);
    });
});

Console.WriteLine("✅ MassTransit + RabbitMQ configured for Notifications Service");

// Controllers
builder.Services.AddControllers(options =>
{
    options.Conventions.Add(new KebabCaseRouteNamingConvention());
})
    .AddJsonOptions(o => OsitoPolar.Notifications.Service.Shared.Contracts.ApiJson.Configure(o.JsonSerializerOptions));
OsitoPolar.Notifications.Service.Shared.Contracts.ApiContractExtensions.AddApiContract(builder.Services);

// Swagger/OpenAPI
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "OsitoPolar Notifications Service API",
        Version = "v1",
        Description = "Notifications Microservice - Email & In-App Notifications"
    });
    options.EnableAnnotations();
});

builder.Services.AddOsitoHealth().AddDbContextReadyCheck<NotificationsDbContext>();

builder.Services.AddLookupCache();

var app = builder.Build();

// Verify database connection on startup
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var context = services.GetRequiredService<NotificationsDbContext>();
    try
    {
        if (builder.Configuration.GetValue<bool>("Database:UseMigrations")) context.Database.Migrate(); // baseline first, see SCHEMA-CHANGES.md
        else
        {
            context.Database.EnsureCreated();
            // Databases created by an older model never get new tables/columns from EnsureCreated: add them (additive, idempotent, never throws).
            if (builder.Configuration.GetValue("Database:AutoUpgrade", true))
                OsitoPolar.Shared.Schema.SchemaUpgrader.UpgradeAsync(context, scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("SchemaUpgrader")).GetAwaiter().GetResult();
        }
        Console.WriteLine("✅ Database connection successful and schema ensured");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"❌ Database connection failed: {ex.Message}");
    }
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

OsitoPolar.Notifications.Service.Shared.Contracts.ApiContractExtensions.UseApiExceptionHandler(app);
app.UseCors("AllowAllPolicy");

// JWT Authorization Middleware - validates tokens and sets HttpContext.Items["User"]
app.UseRequestAuthorization();

app.UseAuthorization();

app.MapControllers();
app.MapOsitoHealth();

Console.WriteLine("🚀 Notifications Service running on port 5007");

app.Run();
