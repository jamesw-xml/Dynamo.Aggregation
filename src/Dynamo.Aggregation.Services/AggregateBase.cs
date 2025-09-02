using Dynamo.Aggregation.Contracts;
using Dynamo.Aggregation.Contracts.Models;

namespace Dynamo.Aggregation.Services;

public class AggregateBase : IAggregate
{
    public string AggregateId { get; private set; }
    public long Version { get; private set; } = 0;
    private readonly Dictionary<Type, Action<Event>> _handlers = new();
    private readonly List<Event> _uncommittedEvents = new();

    public IDictionary<Type, Action<Event>> Handlers => _handlers;
    public IEnumerable<Event> UncommittedEvents => _uncommittedEvents.AsReadOnly();

    public void ClearUncommittedEvents() => _uncommittedEvents.Clear();

    private void ApplyInternal(Event e)
    {
        SetAggregateId(e.AggregateId);
        SetVersion(e.Version);
    }

    private void SetVersion(long version) => Version = version;

    private void SetAggregateId(string aggregateId) => AggregateId = aggregateId;

    public void RegisterApply<T>(Action<T> apply) where T : Event
    {
        _handlers[typeof(T)] = (e) => {
            ApplyInternal(e);
            apply((T)e);
        };
    }

    public void RaiseEvent<TEvent>(TEvent e) where TEvent : Event
    {
        if(e.AggregateId is not null)
        {
            SetAggregateId(e.AggregateId);
        }
        if(AggregateId is null)
        {
            throw new InvalidOperationException("AggregateId must be set before raising events");
        }
        var enriched = e with
        {
            AggregateId = AggregateId,
            Version = Version + 1,
            EventType = typeof(TEvent).Name,
            TimeStamp = DateTime.UtcNow
        };
        if (_handlers.TryGetValue(typeof(TEvent), out var handler))
            handler(enriched);
        else
            throw new InvalidOperationException($"No handler for {typeof(TEvent).Name}");
        _uncommittedEvents.Add(enriched);
    }
}
