using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace OsitoPolar.Notifications.Service.Infrastructure.Persistence.EFC.Configuration;

/// <summary>Used only by "dotnet ef" (no DB connection is made to scaffold migrations).</summary>
public class NotificationsDbContextFactory : IDesignTimeDbContextFactory<NotificationsDbContext>
{
    public NotificationsDbContext CreateDbContext(string[] args)
    {
        var conn = Environment.GetEnvironmentVariable("DESIGN_TIME_CONNECTION")
                   ?? "Server=localhost;Database=design;User=design;Password=design";
        var b = new DbContextOptionsBuilder<NotificationsDbContext>();
        b.UseMySQL(conn);
        return new NotificationsDbContext(b.Options);
    }
}
