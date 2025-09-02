using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.DocumentModel;
using Amazon.DynamoDBv2.Model;
using Dynamo.Aggregation.Contracts;
using Dynamo.Aggregation.Services;
using Dynamo.Aggregation.Tests.Internal.Fakes;
using Moq;
using System.Text.Json;

namespace Dynamo.Aggregation.Tests.Internal;

public class Tests
{
    private Mock<IAmazonDynamoDB> _dynamoDbMock;
    private FakeEventStore _eventStore;
    private OrderState _aggregate;
    [SetUp]
    public void Setup()
    {
        _dynamoDbMock = new Mock<IAmazonDynamoDB>();
        _eventStore = new FakeEventStore(_dynamoDbMock, new Dictionary<Type, string>
        {
            { typeof(OrderState), "TestTable" }
        });
        _aggregate = new OrderState();
    }

    [Test]
    public void AggregateId_Is_Set_On_First_Event()
    {
        var aggregateId = Guid.NewGuid().ToString();
        _aggregate.Create(aggregateId, "C123");
        Assert.That(_aggregate.AggregateId, Is.EqualTo(aggregateId));
    }

    [Test]
    public void AggregateId_Is_Preserved()
    {
        var aggregateId = Guid.NewGuid().ToString();
        _aggregate.Create(aggregateId, "C123");
        _eventStore.AppendAsync<OrderState>(_aggregate.UncommittedEvents).Wait();
        _aggregate.ClearUncommittedEvents();
        _eventStore.LoadAsync<OrderState>(aggregateId).Wait();
        _aggregate.AddItem("SKU1", 2);
        _eventStore.AppendAsync<OrderState>(_aggregate.UncommittedEvents).Wait();

        Assert.That(_eventStore.AllAppendedEvents.Last().AggregateId, Is.EqualTo(aggregateId));
        Assert.That(_eventStore.AllAppendedEvents.Count(), Is.EqualTo(2));
    }
}