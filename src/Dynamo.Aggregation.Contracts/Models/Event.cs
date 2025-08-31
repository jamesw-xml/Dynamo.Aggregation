using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Dynamo.Aggregation.Contracts.Models;

public abstract record Event
{
    public string AggregateId { get; init; } = default!;
    public string EventType { get; init; } = default!;
    public long Version { get; init; }
    public DateTime TimeStamp { get; set; }
}
