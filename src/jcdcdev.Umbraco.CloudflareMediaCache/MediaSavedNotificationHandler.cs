using jcdcdev.Umbraco.CloudflareMediaCache.Api;
using jcdcdev.Umbraco.CloudflareMediaCache.Api.Models;
using jcdcdev.Umbraco.CloudflareMediaCache.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Routing;
using Umbraco.Cms.Core.Web;
using Umbraco.Extensions;

namespace jcdcdev.Umbraco.CloudflareMediaCache;

public class MediaSavedNotificationHandler(
    IOptions<CloudflareCacheOptions> options,
    IUmbracoContextFactory umbracoContextFactory,
    IPublishedUrlProvider publishedUrlProvider,
    ICloudflareCacheApiClient cloudflareCacheApiClient,
    ILogger<MediaSavedNotificationHandler> logger)
    : INotificationAsyncHandler<MediaSavedNotification>
{
    private const int MaxPrefixesPerRequest = 100;
    private readonly ILogger _logger = logger;
    private readonly CloudflareCacheOptions _options = options.Value;

    public async Task HandleAsync(MediaSavedNotification notification, CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Cloudflare cache purging is disabled");
            return;
        }

        switch (_options.Mode)
        {
            case PurgeCacheMode.All:
            {
                await PurgeAll();
                return;
            }
            case PurgeCacheMode.Prefix:
            {
                await PurgeByPrefix(notification.SavedEntities);
                return;
            }
            case PurgeCacheMode.Unknown:
                _logger.LogError("Cloudflare cache mode is unknown");
                return;
            default:
                throw new ArgumentOutOfRangeException();
        }
    }

    private async Task PurgeByPrefix(IEnumerable<IMedia> savedMedia)
    {
        using var ctx = umbracoContextFactory.EnsureUmbracoContext();
        var mediaCache = ctx.UmbracoContext.Media;
        if (mediaCache == null)
        {
            _logger.LogError("Failed to get published media cache");
            return;
        }

        var publishedMedia = new List<IPublishedContent>();
        foreach (var saved in savedMedia)
        {
            var media = mediaCache.GetById(saved.Id);
            if (media == null)
            {
                _logger.LogWarning("Failed to get published media with id {Id}", saved.Id);
                continue;
            }

            publishedMedia.Add(media);
        }

        var prefixes = GetPurgePrefixes(publishedMedia);
        if (prefixes.Count == 0)
        {
            _logger.LogInformation("No Cloudflare cache prefixes to purge");
            return;
        }

        foreach (var batch in prefixes.Chunk(MaxPrefixesPerRequest))
        {
            var request = new PurgeCacheRequest
            {
                Prefixes = batch.ToList()
            };
            _logger.LogInformation("Purging Cloudflare cache {Mode} for {Count} prefixes", _options.Mode, batch.Length);
            var result = await cloudflareCacheApiClient.SendPurgeRequest(request);
            if (!result)
            {
                _logger.LogError("Failed to purge Cloudflare cache for {Count} prefixes", batch.Length);
            }
        }
    }

    private async Task PurgeAll()
    {
        _logger.LogInformation("Purging all Cloudflare cache");
        var result = await cloudflareCacheApiClient.SendPurgeAllRequest();
        if (!result)
        {
            _logger.LogError("Failed to purge Cloudflare cache");
        }
        else
        {
            _logger.LogInformation("Successfully purged Cloudflare cache");
        }
    }

    private List<string> GetPurgePrefixes(List<IPublishedContent> publishedMedia)
    {
        var prefixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var media in publishedMedia)
        {
            foreach (var mediaCulture in media.Cultures)
            {
                var url = media.MediaUrl(publishedUrlProvider, mediaCulture.Key, UrlMode.Absolute);
                var uri = new UriBuilder(url);
                uri.Path = string.Join("/", uri.Path.Split("/").SkipLast());
                prefixes.Add($"{uri.Host}{uri.Path}");
            }
        }

        return prefixes.ToList();
    }
}
