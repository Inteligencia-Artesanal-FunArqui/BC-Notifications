using MassTransit;
using OsitoPolar.Shared.Events.Events;
using OsitoPolar.Notifications.Service.Domain.Services;
using OsitoPolar.Notifications.Service.Domain.Model.Commands;
using OsitoPolar.Notifications.Service.Infrastructure.External.Http;
using OsitoPolar.Notifications.Service.Shared.Infrastructure.Inbox;

namespace OsitoPolar.Notifications.Service.Application.EventHandlers;

/// <summary>
/// Consumes EquipmentRentalCompletedEvent from Equipment Service
/// Sends notifications to both the renter (owner) and the provider
/// </summary>
public class EquipmentRentalCompletedEventConsumer : IConsumer<EquipmentRentalCompletedEvent>
{
    private readonly IInAppNotificationCommandService _notificationService;
    private readonly IProfilesHttpFacade _profilesFacade;
    private readonly IInbox _inbox;
    private readonly ILogger<EquipmentRentalCompletedEventConsumer> _logger;

    public EquipmentRentalCompletedEventConsumer(
        IInAppNotificationCommandService notificationService,
        IProfilesHttpFacade profilesFacade,
        IInbox inbox,
        ILogger<EquipmentRentalCompletedEventConsumer> logger)
    {
        _inbox = inbox;
        _notificationService = notificationService;
        _profilesFacade = profilesFacade;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<EquipmentRentalCompletedEvent> context)
    {
        var eventData = context.Message;

        _logger.LogInformation(
            "[Notifications->Equipment] EquipmentRentalCompletedEvent received - EquipmentId={EquipmentId}, EquipmentName={EquipmentName}, Duration={Months} months",
            eventData.EquipmentId, eventData.EquipmentName, eventData.RentalDurationMonths);

        try
        {
            // Notify the renter (owner) about successful rental
            var renterMessage = $"You have successfully rented {eventData.EquipmentName} for {eventData.RentalDurationMonths} month(s). " +
                               $"Total: ${eventData.TotalAmount:F2}. Rental ends on {eventData.RentalEndDate:yyyy-MM-dd}.";

            // OwnerId on the event is the owner PROFILE id; in-app notifications are addressed to the USER id.
            var ownerUserId = await _profilesFacade.GetOwnerUserIdByOwnerId(eventData.OwnerId);

            var renterCommand = new CreateInAppNotificationCommand(
                UserId: ownerUserId,
                Title: "Equipment Rental Confirmed",
                Message: renterMessage,
                Type: "equipment_rental",
                Severity: "success",
                EquipmentId: eventData.EquipmentId
            );

            // Owner and provider notifications are deduped separately so a retry after a partial failure
            // does not notify the owner twice.
            var rentalKey = string.IsNullOrEmpty(eventData.StripeSessionId) ? $"eq:{eventData.EquipmentId}:{eventData.RentalStartDate:O}" : eventData.StripeSessionId;
            if (ownerUserId > 0)
            {
                await _inbox.RunOnceAsync("RentalOwnerNotice", rentalKey, async () => { await _notificationService.Handle(renterCommand); });
                _logger.LogInformation(
                    "[Notifications->Equipment] Rental confirmation sent to owner {OwnerId} (UserId={UserId})",
                    eventData.OwnerId, ownerUserId);
            }
            else
            {
                // Never fall back to the profile id: it would notify an unrelated user.
                _logger.LogWarning(
                    "[Notifications->Equipment] Could not resolve the user id of owner profile {OwnerId}, owner notification not sent",
                    eventData.OwnerId);
            }

            // Notify the provider about payment received
            var providerUserId = await _profilesFacade.GetProviderUserIdByProviderId(eventData.ProviderId);
            if (providerUserId > 0)
            {
                var providerMessage = $"Payment of ${eventData.ProviderAmount:F2} received for rental of {eventData.EquipmentName} " +
                                     $"({eventData.RentalDurationMonths} months). Platform fee: ${eventData.PlatformFee:F2}.";

                var providerCommand = new CreateInAppNotificationCommand(
                    UserId: providerUserId,
                    Title: "Rental Payment Received",
                    Message: providerMessage,
                    Type: "equipment_rental_payment",
                    Severity: "success",
                    EquipmentId: eventData.EquipmentId
                );

                await _inbox.RunOnceAsync("RentalProviderNotice", rentalKey, async () => { await _notificationService.Handle(providerCommand); });

                _logger.LogInformation(
                    "[Notifications->Equipment] Rental payment notification sent to provider {ProviderId} (UserId={UserId})",
                    eventData.ProviderId, providerUserId);
            }
            else
            {
                _logger.LogWarning(
                    "[Notifications->Equipment] Could not get userId for provider {ProviderId}, provider notification not sent",
                    eventData.ProviderId);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "[Notifications->Equipment] Error processing EquipmentRentalCompletedEvent for EquipmentId={EquipmentId}",
                eventData.EquipmentId);
            throw;
        }
    }
}
