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
using OsitoPolar.Notifications.Service.Shared.Infrastructure.Persistence.EFC.Configuration.Extensions;
using OsitoPolar.Notifications.Service.Shared.Infrastructure.Interfaces.ASP.Configuration;
using OsitoPolar.Notifications.Service.Shared.Domain.Repositories;
using OsitoPolar.Notifications.Service.Shared.Infrastructure.Persistence.EFC.Repositories;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

// CORS Configuration
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAllPolicy",
        policy => policy.AllowAnyOrigin()
            .AllowAnyMethod()
            .AllowAnyHeader());
});

// Database Configuration
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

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

// MailerSend Configuration
var mailerSendConfig = new MailerSendConfiguration
{
    SmtpHost = builder.Configuration["MailerSend:SmtpHost"] ?? "smtp.mailersend.net",
    SmtpPort = int.Parse(builder.Configuration["MailerSend:SmtpPort"] ?? "587"),
    SmtpUsername = builder.Configuration["MailerSend:SmtpUsername"] ?? throw new InvalidOperationException("MailerSend username not configured"),
    SmtpPassword = builder.Configuration["MailerSend:SmtpPassword"] ?? throw new InvalidOperationException("MailerSend password not configured"),
    FromEmail = builder.Configuration["MailerSend:FromEmail"] ?? "noreply@ositopolar.com",
    FromName = builder.Configuration["MailerSend:FromName"] ?? "OsitoPolar",
    EnableSsl = bool.Parse(builder.Configuration["MailerSend:EnableSsl"] ?? "true")
};

builder.Services.AddSingleton(mailerSendConfig);

// Dependency Injection - Repositories
builder.Services.AddScoped<INotificationRepository, NotificationRepository>();
builder.Services.AddScoped<IInAppNotificationRepository, InAppNotificationRepository>();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

// Dependency Injection - Services
builder.Services.AddScoped<IEmailCommandService, EmailCommandService>();
builder.Services.AddScoped<IInAppNotificationCommandService, InAppNotificationCommandService>();
builder.Services.AddScoped<IInAppNotificationQueryService, InAppNotificationQueryService>();
builder.Services.AddScoped<IEmailProvider, MailerSendEmailProvider>();
builder.Services.AddScoped<ITemplateRenderer, TemplateRenderer>();

// Dependency Injection - ACL Facades
// ⚠️ DISABLED: NotificationContextFacade namespace issue - needs investigation
// builder.Services.AddScoped<OsitoPolar.Notifications.Service.Notifications.Interfaces.ACL.INotificationContextFacade,
//     OsitoPolar.Notifications.Service.Notifications.Application.ACL.NotificationContextFacade>();

// Controllers
builder.Services.AddControllers(options =>
{
    options.Conventions.Add(new KebabCaseRouteNamingConvention());
});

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

var app = builder.Build();

// Verify database connection on startup
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var context = services.GetRequiredService<NotificationsDbContext>();
    try
    {
        context.Database.CanConnect();
        Console.WriteLine("✅ Database connection successful");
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

app.UseCors("AllowAllPolicy");

app.UseAuthorization();

app.MapControllers();

Console.WriteLine("🚀 Notifications Service running on port 5007");

app.Run();
