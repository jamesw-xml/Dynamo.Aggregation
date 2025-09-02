using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.DocumentModel;
using Amazon.DynamoDBv2.Model;
using Dynamo.Aggregation.Contracts;
using Dynamo.Aggregation.Contracts.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Threading.Tasks;

namespace Dynamo.Aggregation.Services;

public class EventStore : IEventStore
{
    protected readonly IAmazonDynamoDB _dynamoDb;
    private readonly IDictionary<Type, string> _eventTypeToTableName;
    private readonly JsonSerializerOptions _jsonOptions;
    public EventStore(IAmazonDynamoDB dynamoDb, IDictionary<Type, string> eventTypeToTableName)
    {
        _dynamoDb = dynamoDb;
        _eventTypeToTableName = eventTypeToTableName;
        _jsonOptions = CreateOptions();
    }

    public async Task AppendAsync<TAggregate>(IEnumerable<Event> events)
        where TAggregate : IAggregate
    {
        if (!_eventTypeToTableName.TryGetValue(typeof(TAggregate), out var tableName))
            throw new InvalidOperationException($"No table mapping for aggregate type {typeof(TAggregate).Name}");

        // Materialize once; DynamoDB transactions are limited to 25 ops
        var batch = events?.ToList() ?? throw new ArgumentNullException(nameof(events));
        if (batch.Count == 0) return;

        // (optional) ensure all events belong to the same aggregate
        var aggregateId = batch[0].AggregateId;
        if (batch.Any(e => e.AggregateId != aggregateId || e.AggregateId == null))
            throw new InvalidOperationException("All events in a single append must share the same AggregateId.");

        foreach (var chunk in batch.Chunk(25))
        {
            var tx = new TransactWriteItemsRequest
            {
                TransactItems = chunk.Select(e =>
                {
                    var json = JsonSerializer.Serialize((object)e, e.GetType(), _jsonOptions);
                    var doc = Amazon.DynamoDBv2.DocumentModel.Document.FromJson(json);
                    var item = doc.ToAttributeMap();

                    return new TransactWriteItem
                    {
                        Put = new Put
                        {
                            TableName = tableName,
                            Item = item,
                            ConditionExpression = "attribute_not_exists(aggregateId) AND attribute_not_exists(version)"
                        }
                    };
                }).ToList()
            };

            try
            {
                await _dynamoDb.TransactWriteItemsAsync(tx).ConfigureAwait(false);
            }
            catch (Amazon.DynamoDBv2.Model.TransactionCanceledException ex)
            {
                var reasons = ex.CancellationReasons?
                    .Select((r, i) => $"[{i}] Code={r.Code}, Msg={r.Message}")
                    ?? Enumerable.Empty<string>();
                var details = string.Join("; ", reasons);
                throw new InvalidOperationException($"TransactWrite failed: {details}", ex);
            }
        }
    }

    public async Task<T> LoadAsync<T>(string aggregateId) where T : IAggregate, new()
    {
        var type = typeof(T);
        if (!_eventTypeToTableName.TryGetValue(type, out var tableName))
            throw new InvalidOperationException($"No table mapping for aggregate type {type.Name}");
        var request = new QueryRequest
        {
            TableName = tableName,
            KeyConditionExpression = "aggregateId = :id",
            ExpressionAttributeValues = new Dictionary<string, AttributeValue>
            {
                [":id"] = new AttributeValue { S = aggregateId }
            },
            ScanIndexForward = true,
            ConsistentRead = true
        };

        var allItems = new List<Dictionary<string, AttributeValue>>();

        QueryResponse resp;
        do
        {
            resp = await _dynamoDb.QueryAsync(request).ConfigureAwait(false);
            allItems.AddRange(resp.Items);
            request.ExclusiveStartKey = resp.LastEvaluatedKey;
        } while (resp.LastEvaluatedKey != null && resp.LastEvaluatedKey.Count > 0);

        var aggregate = new T();
        foreach (var item in allItems)
        {
            var e = DeserializeEvent(item);
            if (aggregate.Handlers.TryGetValue(e.GetType(), out var handler))
            {
                handler(e);
            }
            else
            {
                throw new InvalidOperationException($"No handler registered for event type {e.GetType().Name} in aggregate {type.Name}");
            }
        }
        return aggregate;


    }

    protected Event DeserializeEvent(Dictionary<string, AttributeValue> item)
    {
        var doc = Document.FromAttributeMap(item);
        var json = doc.ToJson();
        return JsonSerializer.Deserialize<Event>(json, _jsonOptions)!;
    }

    private JsonSerializerOptions CreateOptions()
    {
        var opts = _jsonOptions ?? new JsonSerializerOptions 
        { 
            PropertyNameCaseInsensitive = true ,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase
        };

        opts.Converters.Add(new EventConverter());

        return opts;
    }

    public sealed class EventConverter : JsonConverter<Event>
    {
        private readonly Dictionary<string, Type> _typeMap;

        public EventConverter(IEnumerable<Assembly>? assemblies = null)
        {
            var source = assemblies ?? AppDomain.CurrentDomain.GetAssemblies();
            _typeMap = source
                .SelectMany(a =>
                {
                    try { return a.GetTypes(); } catch { return Array.Empty<Type>(); }
                })
                .Where(t => t.IsClass && !t.IsAbstract && typeof(Event).IsAssignableFrom(t))
                .ToDictionary(t => t.Name, t => t, StringComparer.Ordinal);
        }

        public override Event? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using var doc = JsonDocument.ParseValue(ref reader);
            if (!doc.RootElement.TryGetProperty("eventType", out var discProp))
                throw new JsonException("Missing discriminator 'eventType'.");

            var disc = discProp.GetString();
            if (disc is null || !_typeMap.TryGetValue(disc, out var target))
                throw new JsonException($"Unknown eventType '{disc}'.");

            var json = doc.RootElement.GetRawText();
            return (Event)JsonSerializer.Deserialize(json, target, options)!;
        }

        public override void Write(Utf8JsonWriter writer, Event value, JsonSerializerOptions options)
        {
            // Ensure eventType is present and matches the CLR name
            var clone = value with { EventType = value.EventType is { Length: > 0 } ? value.EventType : value.GetType().Name };
            JsonSerializer.Serialize(writer, (object)clone, clone.GetType(), options);
        }
    }
}
