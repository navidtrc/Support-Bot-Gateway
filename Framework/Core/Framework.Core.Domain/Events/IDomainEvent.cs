using System;
using System.Threading.Tasks;

namespace Framework.Core.Domain.Events;

public interface IDomainEvent
{
    DateTimeOffset OccurredOn { get; }
}