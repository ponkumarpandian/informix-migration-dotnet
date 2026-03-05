namespace InformixMigration.Core.Interfaces;

/// <summary>
/// Publishes domain events to GCP Cloud Pub/Sub topics.
/// Each write operation (insert/update/delete) that originated from an Informix
/// trigger is now raised at the application layer here.
/// </summary>
public interface IGcpEventPublisher
{
    /// <summary>Publish a JSON payload to the given Pub/Sub topic.</summary>
    /// <param name="topicId">Short topic name, e.g. "customer-inserted"</param>
    /// <param name="payload">Serialisable event object</param>
    Task PublishAsync<T>(string topicId, T payload, CancellationToken ct = default) where T : class;
}
