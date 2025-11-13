using Microsoft.EntityFrameworkCore;
using OsitoPolar.Notifications.Service.Domain.Model.Entities;
using OsitoPolar.Notifications.Service.Domain.Repositories;
using OsitoPolar.Notifications.Service.Infrastructure.Persistence.EFC.Configuration;
using OsitoPolar.Notifications.Service.Shared.Infrastructure.Persistence.EFC.Repositories;

namespace OsitoPolar.Notifications.Service.Infrastructure.Persistence.EFC.Repositories;

/// <summary>
/// Repository implementation for notification logs
/// </summary>
public class NotificationRepository : BaseRepository<NotificationLog>, INotificationRepository
{
    public NotificationRepository(NotificationsDbContext context) : base(context)
    {
    }

    public async Task<IEnumerable<NotificationLog>> GetByRecipientAsync(string recipient)
    {
        return await Context.Set<NotificationLog>()
            .Where(n => n.Recipient == recipient)
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync();
    }

    public async Task<IEnumerable<NotificationLog>> GetFailedNotificationsAsync()
    {
        return await Context.Set<NotificationLog>()
            .Where(n => n.Status == Domain.Model.ValueObjects.NotificationStatus.Failed)
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync();
    }
}
