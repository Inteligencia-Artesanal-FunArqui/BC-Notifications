using MassTransit;
using OsitoPolar.Shared.Events.Events;

namespace OsitoPolar.Notifications.Service.Application.EventHandlers;

public class WorkOrderCompletedEventConsumer : IConsumer<WorkOrderCompletedEvent>
{
    private readonly ILogger<WorkOrderCompletedEventConsumer> _logger;

    public WorkOrderCompletedEventConsumer(ILogger<WorkOrderCompletedEventConsumer> logger)
    {
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<WorkOrderCompletedEvent> context)
    {
        var eventData = context.Message;

        _logger.LogInformation(
            "[Notifications] Received WorkOrderCompletedEvent for WorkOrderId={WorkOrderId}, Status={Status}",
            eventData.WorkOrderId, eventData.FinalStatus);

        try
        {
            // In a real implementation, send notification to client about completed work order
            _logger.LogInformation(
                "[Notifications] Would send notification: WorkOrder {WorkOrderId} has been completed with status {Status}",
                eventData.WorkOrderId, eventData.FinalStatus);

            // Simulate async work
            await Task.CompletedTask;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "[Notifications] Error processing WorkOrderCompletedEvent for WorkOrderId={WorkOrderId}",
                eventData.WorkOrderId);
            throw;
        }
    }
}
