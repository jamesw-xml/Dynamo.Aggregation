using Dynamo.Aggregation.Contracts.Models;
using Dynamo.Aggregation.Services;
using System.Text.Json;

// Example domain events
public record OrderCreated : Event
{
    public string CustomerId { get; init; } = default!;
    public OrderCreated(string aggregateId, string customerId)
    {
        AggregateId = aggregateId;
        CustomerId = customerId;
    }
}
public record ItemAdded(string Sku, int Qty) : Event;
public record OrderConfirmed() :  Event;

// Simple aggregate state (rehydrated from events)
public class OrderState : AggregateBase
{
    public bool Created { get; private set; }
    public bool Confirmed { get; private set; }
    public Dictionary<string, int> Lines { get; } = new();

    public OrderState()
    {
        RegisterApply<OrderCreated>(Apply);
        RegisterApply<ItemAdded>(Apply);
        RegisterApply<OrderConfirmed>(Apply);
    }

    public void Apply(OrderCreated e)
    {
        Created = true;
    }

    public void Apply(ItemAdded e)
    {
        Lines[e.Sku] = Lines.GetValueOrDefault(e.Sku) + e.Qty;
    }

    public void Apply(OrderConfirmed e)
    {
        Confirmed = true;
    }

    public void Create(string aggregateId, string customerId)
    {
        if (string.IsNullOrWhiteSpace(customerId))
            throw new ArgumentException("CustomerId is required", nameof(customerId));
        if (Created)
            throw new InvalidOperationException("Order already created");
        RaiseEvent(new OrderCreated(aggregateId, customerId));
    }

    public void AddItem(string sku, int qty)
    {
        if (!Created)
            throw new InvalidOperationException("Order not created");
        if (Confirmed)
            throw new InvalidOperationException("Order already confirmed");
        if (string.IsNullOrWhiteSpace(sku))
            throw new ArgumentException("SKU is required", nameof(sku));
        if (qty <= 0)
            throw new ArgumentException("Qty must be positive", nameof(qty));
        RaiseEvent(new ItemAdded(sku, qty));
    }

    public void RemoveItem(string sku) {
        if (!Created)
            throw new InvalidOperationException("Order not created");
        if (Confirmed)
            throw new InvalidOperationException("Order already confirmed");
        if (string.IsNullOrWhiteSpace(sku))
            throw new ArgumentException("SKU is required", nameof(sku));
        if (!Lines.ContainsKey(sku))
            throw new InvalidOperationException("Item not in order");
        RaiseEvent(new ItemAdded(sku, -Lines[sku]));
    }

    public void Confirm()
    {
        if (!Created)
            throw new InvalidOperationException("Order not created");
        if (Confirmed)
            throw new InvalidOperationException("Order already confirmed");
        if (Lines.Count == 0)
            throw new InvalidOperationException("Order has no items");
        RaiseEvent(new OrderConfirmed());
    }
}
