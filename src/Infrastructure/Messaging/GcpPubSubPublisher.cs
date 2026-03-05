using System.Text.Json;
using Google.Cloud.PubSub.V1;
using Google.Protobuf;
using InformixMigration.Core.Interfaces;

namespace InformixMigration.Infrastructure.Messaging;

/// <summary>
/// GCP Cloud Pub/Sub publisher.
/// Replaces the side-effects of Informix triggers (audit, CRM sync, status changes)
/// with application-layer events published after successful DB writes.
///
/// Topic naming convention: "{project-id}" pulled from PUBSUB_PROJECT_ID env var.
/// Topic IDs:  customer-inserted, customer-delete-attempted,
///             order-placed, order-items-added, order-shipped, inventory-updated
/// </summary>
public sealed class GcpPubSubPublisher : IGcpEventPublisher, IAsyncDisposable
{
    private readonly string _projectId;
    private readonly Dictionary<string, PublisherClient> _clients = new();
    private readonly JsonSerializerOptions _jsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public GcpPubSubPublisher(string projectId)
    {
        _projectId = projectId;
    }

    /// <summary>Publish a typed event to the given Pub/Sub topic ID.</summary>
    public async Task PublishAsync<T>(string topicId, T payload, CancellationToken ct = default)
        where T : class
    {
        var client = await GetOrCreateClientAsync(topicId);
        var json = JsonSerializer.Serialize(payload, _jsonOpts);
        var message = new PubsubMessage
        {
            Data = ByteString.CopyFromUtf8(json),
            Attributes = { { "eventType", topicId }, { "source", "informix-migration-api" } }
        };
        await client.PublishAsync(message);
    }

    private async Task<PublisherClient> GetOrCreateClientAsync(string topicId)
    {
        if (_clients.TryGetValue(topicId, out var existing))
            return existing;

        var topicName = TopicName.FromProjectTopic(_projectId, topicId);
        var client = await PublisherClient.CreateAsync(topicName);
        _clients[topicId] = client;
        return client;
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients.Values)
            await client.ShutdownAsync(TimeSpan.FromSeconds(5));
    }
}
