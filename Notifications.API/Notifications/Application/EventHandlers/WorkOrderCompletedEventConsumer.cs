using MassTransit;
using OsitoPolar.Shared.Events.Events;
using OsitoPolar.Notifications.Service.Domain.Services;
using OsitoPolar.Notifications.Service.Domain.Model.Commands;
using OsitoPolar.Notifications.Service.Infrastructure.External.Http;

namespace OsitoPolar.Notifications.Service.Application.EventHandlers;

/// <summary>
/// Consumes WorkOrderCompletedEvent from WorkOrders Service
/// Sends notification to equipment owner about completed work order
/// </summary>
public class WorkOrderCompletedEventConsumer : IConsumer<WorkOrderCompletedEvent>
{
    private readonly IInAppNotificationCommandService _notificationService;
    private readonly IEquipmentHttpFacade _equipmentFacade;
    private readonly ILogger<WorkOrderCompletedEventConsumer> _logger;

    public WorkOrderCompletedEventConsumer(
        IInAppNotificationCommandService notificationService,
        IEquipmentHttpFacade equipmentFacade,
        ILogger<WorkOrderCompletedEventConsumer> logger)
    {
        _notificationService = notificationService;
        _equipmentFacade = equipmentFacade;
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

            // TODO: We need to get the owner userId from ServiceRequest
            // For now, we'll log a warning since we don't have a ServiceRequestsHttpFacade yet
            // This will be fixed when we implement ServiceRequests HTTP communication
            _logger.LogWarning(
                "[Notifications->WorkOrders] Cannot send notification - need ServiceRequestsHttpFacade to get owner from ServiceRequestId {ServiceRequestId}",
                eventData.ServiceRequestId);

            // When ServiceRequestsHttpFacade is implemented, we'll do:
            // var ownerId = await _serviceRequestsFacade.GetOwnerIdByServiceRequestId(eventData.ServiceRequestId);
            // var command = new CreateInAppNotificationCommand(
            //     UserId: ownerId,
            //     Title: title,
            //     Message: message,
            //     Type: "work_order_completed",
            //     Severity: severity,
            //     EquipmentId: eventData.EquipmentId,
            //     ServiceRequestId: eventData.ServiceRequestId
            // );
            // await _notificationService.Handle(command);

            _logger.LogInformation(
                "[Notifications->WorkOrders] WorkOrderCompletedEvent processed (notification pending ServiceRequests facade implementation)",
                eventData.WorkOrderId);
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
