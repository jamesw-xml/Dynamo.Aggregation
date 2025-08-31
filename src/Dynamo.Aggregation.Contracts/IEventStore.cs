using Dynamo.Aggregation.Contracts.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Dynamo.Aggregation.Contracts;

public interface IEventStore
{
    Task AppendAsync<TAggregate>(IEnumerable<Event> events)
            where TAggregate : IAggregate;
    Task<T> LoadAsync<T>(string aggregateId) where T : IAggregate, new();
}
