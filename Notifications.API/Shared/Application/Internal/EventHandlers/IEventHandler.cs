using Cortex.Mediator.Notifications;
using OsitoPolar.Notifications.Service.Shared.Domain.Model.Events;

namespace OsitoPolar.Notifications.Service.Shared.Application.Internal.EventHandlers;

public interface IEventHandler<in TEvent> : INotificationHandler<TEvent> where TEvent : IEvent
{
    
}