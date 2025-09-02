using Dynamo.Aggregation.Contracts.Models;

namespace Dynamo.Aggregation.Contracts;

public interface IAggregate
{
    public string AggregateId { get; }
    public long Version { get; }
    public IDictionary<Type, Action<Event>> Handlers { get; }
    public IEnumerable<Event> UncommittedEvents { get; }
    void ClearUncommittedEvents();
}
