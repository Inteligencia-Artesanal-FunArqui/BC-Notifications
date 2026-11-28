using Microsoft.EntityFrameworkCore;
using OsitoPolar.Notifications.Service.Shared.Infrastructure.Inbox;
using EntityFrameworkCore.CreatedUpdatedDate.Extensions;
using OsitoPolar.Notifications.Service.Infrastructure.Persistence.EFC.Configuration.Extensions;
using OsitoPolar.Notifications.Service.Domain.Model.Entities;
using OsitoPolar.Notifications.Service.Shared.Infrastructure.Persistence.EFC.Configuration.Extensions;

namespace OsitoPolar.Notifications.Service.Infrastructure.Persistence.EFC.Configuration;

/// <summary>
/// Notifications Bounded Context database context
/// </summary>
public class NotificationsDbContext(DbContextOptions<NotificationsDbContext> options) : DbContext(options)
{
    // Notifications
    public DbSet<NotificationLog> NotificationLogs { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder builder)
    {
        // Add the created and updated interceptor
        builder.AddCreatedUpdatedInterceptor();
        base.OnConfiguring(builder);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Apply Notifications context configuration
        builder.ApplyNotificationsConfiguration();
        builder.ApplyInboxConfiguration();

        // Apply snake_case naming convention
        builder.UseSnakeCaseNamingConvention();
    }
}
