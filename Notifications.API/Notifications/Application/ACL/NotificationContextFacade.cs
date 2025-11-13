using OsitoPolar.Notifications.Service.Domain.Repositories;
using OsitoPolar.Notifications.Service.Domain.Model.Aggregates;
using OsitoPolar.Notifications.Service.Application.Internal.CommandServices;
using OsitoPolar.Notifications.Service.Interfaces.ACL;
using OsitoPolar.Notifications.Service.Shared.Domain.Repositories;

namespace OsitoPolar.Notifications.Service.Application.ACL;

/// <summary>
/// Facade implementation for the Notifications context
/// </summary>
/// <param name="emailCommandService">The email command service</param>
/// <param name="inAppNotificationRepository">The in-app notification repository</param>
/// <param name="unitOfWork">The unit of work</param>
public class NotificationContextFacade(
    IEmailCommandService emailCommandService,
    IInAppNotificationRepository inAppNotificationRepository,
    IUnitOfWork unitOfWork) : INotificationContextFacade
{
    public async Task<bool> SendEmailNotification(string to, string recipientName, string subject, string body)
    {
        try
        {
            await emailCommandService.SendRawEmailAsync(to, recipientName ?? "", subject, body);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public async Task<int> CreateInAppNotification(int userId, string title, string message)
    {
        var notification = new InAppNotification(
            userId: userId,
            title: title,
            message: message,
            type: "system",
            severity: "info"
        );

        await inAppNotificationRepository.AddAsync(notification);
        await unitOfWork.CompleteAsync();
        return notification.Id;
    }

    public async Task<bool> MarkNotificationAsRead(int notificationId)
    {
        var notification = await inAppNotificationRepository.FindByIdAsync(notificationId);
        if (notification == null) return false;

        notification.MarkAsRead();
        inAppNotificationRepository.Update(notification);
        await unitOfWork.CompleteAsync();
        return true;
    }
}
