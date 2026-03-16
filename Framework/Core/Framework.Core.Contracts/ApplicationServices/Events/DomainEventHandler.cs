using System;
using System.Threading.Tasks;
using Framework.Core.Domain.Events;

namespace Framework.Core.Contracts.ApplicationServices.Events;

public abstract class DomainEventHandler<TDomainEvent> : IDomainEvent where TDomainEvent : IDomainEvent
{
    public DateTimeOffset OccurredOn => DateTimeOffset.Now;
    public abstract Task Handle(TDomainEvent Event);
}
