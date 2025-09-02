using Amazon;
using Amazon.DynamoDBv2;
using Dynamo.Aggregation.Contracts;
using Dynamo.Aggregation.Services;

// region: use what you set in `aws configure` (e.g., eu-west-2 for UK)
var ddb = new AmazonDynamoDBClient(new AmazonDynamoDBConfig
{
    ServiceURL = "http://localhost:8000", // Local DynamoDB
    RegionEndpoint = RegionEndpoint.EUWest2
});

var eventStore = new EventStore(ddb, new Dictionary<Type, string>
{
    [typeof(OrderState)] = "Events"
});

var aggregateId = $"order-{Guid.NewGuid():N}";

var agg = new OrderState();
agg.Create(aggregateId, "CUST-123");
ApplyEvents(eventStore, agg);

// 3) Rehydrate aggregate
agg = await eventStore.LoadAsync<OrderState>(aggregateId);
agg.AddItem("SKU-456", 2);
agg.AddItem("SKU-3232", 9);
ApplyEvents(eventStore, agg);


agg = await eventStore.LoadAsync<OrderState>(aggregateId);
Console.WriteLine($"Order {aggregateId} has {agg.Lines.Count} lines");
agg.Confirm();
ApplyEvents(eventStore, agg);
agg = await eventStore.LoadAsync<OrderState>(aggregateId);
Console.WriteLine($"Order {aggregateId} confirmed: {agg.Confirmed}");


static void ApplyEvents(IEventStore eventStore, IAggregate aggregate)
{
    eventStore.AppendAsync<OrderState>(aggregate.UncommittedEvents).GetAwaiter().GetResult();
    aggregate.ClearUncommittedEvents();
}
