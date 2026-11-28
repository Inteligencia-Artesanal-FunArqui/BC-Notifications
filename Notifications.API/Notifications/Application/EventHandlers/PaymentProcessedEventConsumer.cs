using MassTransit;
using OsitoPolar.Shared.Events.Events;
using OsitoPolar.Notifications.Service.Domain.Services;
using OsitoPolar.Notifications.Service.Domain.Model.Commands;
using OsitoPolar.Notifications.Service.Shared.Infrastructure.Inbox;

namespace OsitoPolar.Notifications.Service.Application.EventHandlers;

/// <summary>
/// Consumes PaymentProcessedEvent from Subscriptions Service
/// Sends in-app notification to user when payment is processed successfully
/// </summary>
public class PaymentProcessedEventConsumer : IConsumer<PaymentProcessedEvent>
{
    private readonly IInAppNotificationCommandService _notificationService;
    private readonly IInbox _inbox;
    private readonly ILogger<PaymentProcessedEventConsumer> _logger;

    public PaymentProcessedEventConsumer(
        IInAppNotificationCommandService notificationService,
        IInbox inbox,
        ILogger<PaymentProcessedEventConsumer> logger)
    {
        _notificationService = notificationService;
        _inbox = inbox;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<PaymentProcessedEvent> context)
    {
        var eventData = context.Message;

        _logger.LogInformation(
            "[Notifications->Subscriptions] PaymentProcessedEvent received - PaymentId={PaymentId}, UserId={UserId}, Amount=${Amount} {Currency}, Status={Status}",
            eventData.PaymentId, eventData.UserId, eventData.Amount, eventData.Currency, eventData.Status);

        try
        {
            // One notification per payment: redeliveries are skipped by the inbox.
            await _inbox.RunOnceAsync("PaymentProcessed", $"payment:{eventData.PaymentId}:{eventData.Status}", async () =>
            {
            // Only send notification if payment succeeded
            if (eventData.Status == "Succeeded")
            {
                var command = new CreateInAppNotificationCommand(
                    UserId: eventData.UserId,
                    Title: "Payment Confirmed",
                    Message: $"Your subscription payment of ${eventData.Amount:F2} {eventData.Currency} has been processed successfully.",
                    Type: "payment",
                    Severity: "success"
                );

                await _notificationService.Handle(command);

                _logger.LogInformation(
                    "[Notifications->Subscriptions] Payment success notification sent to user {UserId} for payment {PaymentId}",
                    eventData.UserId, eventData.PaymentId);
            }
            else if (eventData.Status == "Failed")
            {
                var command = new CreateInAppNotificationCommand(
                    UserId: eventData.UserId,
                    Title: "Payment Failed",
                    Message: $"Your subscription payment of ${eventData.Amount:F2} {eventData.Currency} could not be processed. Please update your payment method.",
                    Type: "payment",
                    Severity: "error"
                );

                await _notificationService.Handle(command);

                _logger.LogWarning(
                    "[Notifications->Subscriptions] Payment failure notification sent to user {UserId} for payment {PaymentId}",
                    eventData.UserId, eventData.PaymentId);
            }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "[Notifications->Subscriptions] Error processing PaymentProcessedEvent for PaymentId={PaymentId}",
                eventData.PaymentId);
            throw;
        }
    }
}
