using MassTransit;
using OsitoPolar.Shared.Events.Events;
using OsitoPolar.Notifications.Service.Domain.Services;
using OsitoPolar.Notifications.Service.Domain.Model.Commands;
using OsitoPolar.Notifications.Service.Shared.Infrastructure.Inbox;

namespace OsitoPolar.Notifications.Service.Application.EventHandlers;

/// <summary>
/// Consumes UserRegisteredEvent from IAM. There is no e-mail service, so the welcome message is an in-app notification
/// (one per user: redeliveries are skipped by the inbox).
/// </summary>
public class UserRegisteredEventConsumer(
    IInAppNotificationCommandService notificationService,
    IInbox inbox,
    ILogger<UserRegisteredEventConsumer> logger) : IConsumer<UserRegisteredEvent>
{
    public async Task Consume(ConsumeContext<UserRegisteredEvent> context)
    {
        var e = context.Message;
        try
        {
            await inbox.RunOnceAsync("UserRegistered", $"user:{e.UserId}", async () =>
            {
                var what = e.Role.Equals("Provider", StringComparison.OrdinalIgnoreCase)
                    ? "Add your first client and equipment, and start managing service requests."
                    : "Register your first equipment to start monitoring temperature and energy.";
                await notificationService.Handle(new CreateInAppNotificationCommand(
                    UserId: e.UserId,
                    Title: "Welcome to OsitoPolar",
                    Message: $"Your account is ready. {what}",
                    Type: "system",
                    Severity: "success"));
                logger.LogInformation("[Notifications] Welcome notification created for user {UserId}", e.UserId);
            });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[Notifications] Error processing UserRegisteredEvent for user {UserId}", e.UserId);
            throw;
        }
    }
}
