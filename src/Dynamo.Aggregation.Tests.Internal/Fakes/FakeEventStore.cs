using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using Dynamo.Aggregation.Contracts;
using Dynamo.Aggregation.Contracts.Models;
using Dynamo.Aggregation.Services;
using Moq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Dynamo.Aggregation.Tests.Internal.Fakes
{
    public class FakeEventStore : EventStore
    {
        private readonly Mock<IAmazonDynamoDB> _dynamoDbMock;
        private readonly IList<TransactWriteItemsRequest> _capturedRequests = new List<TransactWriteItemsRequest>();

        public FakeEventStore(Mock<IAmazonDynamoDB> dynamoDb, IDictionary<Type, string> eventTypeToTableName)
            : base(dynamoDb.Object, eventTypeToTableName)
        {
            _dynamoDbMock = dynamoDb;

            _dynamoDbMock
                .Setup(x => x.TransactWriteItemsAsync(It.IsAny<TransactWriteItemsRequest>(), It.IsAny<CancellationToken>()))
                .Callback<TransactWriteItemsRequest, CancellationToken>((req, token) =>
                {
                    _capturedRequests.Add(req);   // save what was passed in
                })
                .ReturnsAsync(new TransactWriteItemsResponse());

            _dynamoDbMock.Setup(X=>X.QueryAsync(It.IsAny<QueryRequest>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new QueryResponse
                {
                    Items = _capturedRequests.SelectMany(r => r.TransactItems)
                        .Select(ti => ti.Put.Item)
                        .ToList()
                });
        }

        public IReadOnlyList<TransactWriteItemsRequest> CapturedRequests => _capturedRequests.AsReadOnly();
        public IList<Event> AllAppendedEvents;

        public new async Task AppendAsync<TAggregate>(IEnumerable<Event> events)
            where TAggregate : IAggregate
        {
            AllAppendedEvents = (AllAppendedEvents ?? new List<Event>()).Concat(events).ToList();
            await base.AppendAsync<TAggregate>(events);
        }

    }
}
