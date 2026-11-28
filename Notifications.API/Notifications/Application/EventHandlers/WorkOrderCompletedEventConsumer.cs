using MassTransit;
using OsitoPolar.Shared.Events.Events;
using OsitoPolar.Notifications.Service.Domain.Services;
using OsitoPolar.Notifications.Service.Domain.Model.Commands;
using OsitoPolar.Notifications.Service.Infrastructure.External.Http;
using OsitoPolar.Notifications.Service.Shared.Infrastructure.Inbox;

namespace OsitoPolar.Notifications.Service.Application.EventHandlers;

/// <summary>
/// Consumes WorkOrderCompletedEvent from WorkOrders Service
/// Sends notification to equipment owner about completed work order
/// </summary>
public class WorkOrderCompletedEventConsumer : IConsumer<WorkOrderCompletedEvent>
{
    private readonly IInAppNotificationCommandService _notificationService;
    private readonly IEquipmentHttpFacade _equipmentFacade;
    private readonly IServiceRequestsHttpFacade _serviceRequestsFacade;
    private readonly IProfilesHttpFacade _profilesFacade;
    private readonly IInbox _inbox;
    private readonly ILogger<WorkOrderCompletedEventConsumer> _logger;

    public WorkOrderCompletedEventConsumer(
        IInAppNotificationCommandService notificationService,
        IEquipmentHttpFacade equipmentFacade,
        IServiceRequestsHttpFacade serviceRequestsFacade,
        IProfilesHttpFacade profilesFacade,
        IInbox inbox,
        ILogger<WorkOrderCompletedEventConsumer> logger)
    {
        _inbox = inbox;
        _notificationService = notificationService;
        _equipmentFacade = equipmentFacade;
        _serviceRequestsFacade = serviceRequestsFacade;
        _profilesFacade = profilesFacade;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<WorkOrderCompletedEvent> context)
    {
        var eventData = context.Message;

        _logger.LogInformation(
            "[Notifications->WorkOrders] WorkOrderCompletedEvent received - WorkOrderId={WorkOrderId}, Status={Status}, ServiceRequestId={ServiceRequestId}",
            eventData.WorkOrderId, eventData.FinalStatus, eventData.ServiceRequestId);

        try
        {
            // One notification per work order: redeliveries are skipped by the inbox.
            await _inbox.RunOnceAsync("WorkOrderCompleted", $"wo:{eventData.WorkOrderId}", async () =>
            {
            // Get equipment name for better notification message
            var equipmentName = await _equipmentFacade.GetEquipmentNameById(eventData.EquipmentId);
            var equipmentInfo = !string.IsNullOrEmpty(equipmentName) ? equipmentName : $"Equipment #{eventData.EquipmentId}";

            // Build notification message based on completion status
            var title = eventData.FinalStatus == "CompletedWithIssues"
                ? "Work Order Completed (With Issues)"
                : "Work Order Completed";

            var message = eventData.FinalStatus == "CompletedWithIssues"
                ? $"Work order for {equipmentInfo} has been completed with some issues. "
                : $"Work order for {equipmentInfo} has been completed successfully. ";

            if (!string.IsNullOrEmpty(eventData.CompletionNotes))
            {
                message += $"Notes: {eventData.CompletionNotes}";
            }

            var severity = eventData.FinalStatus == "CompletedWithIssues" ? "warning" : "success";

            // Get owner ID from ServiceRequest using the new facade
            var ownerProfileId = await _serviceRequestsFacade.GetOwnerIdByServiceRequestId(eventData.ServiceRequestId);
            // The request carries the owner PROFILE id; in-app notifications are addressed to the USER id.
            int? ownerId = ownerProfileId.HasValue
                ? await _profilesFacade.GetOwnerUserIdByOwnerId(ownerProfileId.Value) is var uid and > 0 ? uid : null
                : null;

            if (ownerId.HasValue)
            {
                var command = new CreateInAppNotificationCommand(
                    UserId: ownerId.Value,
                    Title: title,
                    Message: message,
                    Type: "work_order_completed",
                    Severity: severity,
                    EquipmentId: eventData.EquipmentId,
                    ServiceRequestId: eventData.ServiceRequestId
                );
                await _notificationService.Handle(command);

                _logger.LogInformation(
                    "[Notifications->WorkOrders] WorkOrderCompletedEvent processed - Notification sent to owner {OwnerId} for WorkOrderId={WorkOrderId}",
                    ownerId.Value, eventData.WorkOrderId);
            }
            else
            {
                _logger.LogWarning(
                    "[Notifications->WorkOrders] Could not find owner for ServiceRequestId {ServiceRequestId}, notification not sent",
                    eventData.ServiceRequestId);
            }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "[Notifications->WorkOrders] Error processing WorkOrderCompletedEvent for WorkOrderId={WorkOrderId}",
                eventData.WorkOrderId);
            throw;
        }
    }
}
