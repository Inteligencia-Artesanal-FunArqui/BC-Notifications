using OsitoPolar.Notifications.Service.Domain.Model.Entities;
using OsitoPolar.Notifications.Service.Shared.Domain.Repositories;

namespace OsitoPolar.Notifications.Service.Domain.Repositories;

/// <summary>
/// Repository for notification logs
/// </summary>
public interface INotificationRepository : IBaseRepository<NotificationLog>
{
    Task<IEnumerable<NotificationLog>> GetByRecipientAsync(string recipient);
    Task<IEnumerable<NotificationLog>> GetFailedNotificationsAsync();
}
