using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.OutputCaching;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;

namespace Fleet.Web.Website.FleetDashboard;

/// <summary>
/// Output caching of the live refresh endpoint: many open dashboards polling every minute cost one
/// render per Fleet page per minute at most.
/// </summary>
public static class FleetOutputCache
{
    public const string PolicyName = "FleetVehicles";

    public const string Tag = "fleet";

    public static readonly TimeSpan Duration = TimeSpan.FromSeconds(60);

    public static void AddPolicy(OutputCacheOptions options)
        => options.AddPolicy(PolicyName, policy => policy
            .Expire(Duration)
            .SetVaryByQuery("fleet")
            .Tag(Tag));
}

/// <summary>
/// Evicts the cached endpoint responses when a Fleet or Vehicle node is published or unpublished, so a new
/// snapshot shows on the next poll instead of after the cache expires.
/// </summary>
/// <remarks>
/// The output cache is in memory per instance. On a load-balanced site the other instances keep their copy
/// until it expires, which is still within <see cref="FleetOutputCache.Duration"/>.
/// </remarks>
public sealed class FleetOutputCacheEvictionHandler :
    INotificationAsyncHandler<ContentPublishedNotification>,
    INotificationAsyncHandler<ContentUnpublishedNotification>
{
    private static readonly HashSet<string> ContentTypes = new(StringComparer.OrdinalIgnoreCase) { "fleet", "vehicle" };

    private readonly IOutputCacheStore _outputCacheStore;

    public FleetOutputCacheEvictionHandler(IOutputCacheStore outputCacheStore) => _outputCacheStore = outputCacheStore;

    public Task HandleAsync(ContentPublishedNotification notification, CancellationToken cancellationToken)
        => EvictAsync(notification.PublishedEntities, cancellationToken);

    public Task HandleAsync(ContentUnpublishedNotification notification, CancellationToken cancellationToken)
        => EvictAsync(notification.UnpublishedEntities, cancellationToken);

    private async Task EvictAsync(IEnumerable<IContent> entities, CancellationToken cancellationToken)
    {
        if (entities.Any(e => ContentTypes.Contains(e.ContentType.Alias)))
        {
            await _outputCacheStore.EvictByTagAsync(FleetOutputCache.Tag, cancellationToken);
        }
    }
}
