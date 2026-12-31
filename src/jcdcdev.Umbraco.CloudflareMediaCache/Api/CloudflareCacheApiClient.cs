using System.Net.Http.Json;
using System.Text.Json;
using jcdcdev.Umbraco.CloudflareMediaCache.Api.Models;
using jcdcdev.Umbraco.CloudflareMediaCache.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Umbraco.Cms.Core;

namespace jcdcdev.Umbraco.CloudflareMediaCache.Api;

public class CloudflareCacheApiClient(HttpClient httpClient, IOptions<CloudflareCacheOptions> options, ILogger<CloudflareCacheApiClient> logger)
    : ICloudflareCacheApiClient
{
    private readonly JsonSerializerOptions _jsonSerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly ILogger _logger = logger;
    private readonly CloudflareCacheOptions _options = options.Value;

    public async Task<bool> SendPurgeRequest(PurgeCacheRequest request) => await PurgeInternal(request);

    public async Task<bool> SendPurgeAllRequest() => await PurgeInternal(new PurgeCacheRequest
    {
        PurgeEverything = true
    });

    public async Task<Attempt<ZoneResponse?>> GetZoneDetails()
    {
        try
        {
            var response = await httpClient.GetFromJsonAsync<ZoneResponse>($"zones/{_options.ZoneId}");

            return Attempt.If(response?.Success ?? false, response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get zone details");
            return Attempt<ZoneResponse?>.Fail(ex);
        }
    }

    private async Task<bool> PurgeInternal(PurgeCacheRequest? request = null)
    {
        var url = $"zones/{_options.ZoneId}/purge_cache";
        _logger.LogDebug("Purging Cloudflare cache {Url}", url);
        var response = await httpClient.PostAsJsonAsync(url, request, _jsonSerializerOptions);

        var body = await response.Content.ReadAsStringAsync();
        PurgeCacheResponse? purgeResponse = null;
        if (!string.IsNullOrWhiteSpace(body))
        {
            try
            {
                purgeResponse = JsonSerializer.Deserialize<PurgeCacheResponse>(body, _jsonSerializerOptions);
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex, "Failed to parse Cloudflare purge response");
            }
        }

        if (!response.IsSuccessStatusCode || purgeResponse?.Success != true)
        {
            var errors = purgeResponse?.Errors is { Count: > 0 }
                ? string.Join("; ", purgeResponse.Errors.Select(x => $"{x.Code}: {x.Message}"))
                : body;
            _logger.LogError("Failed to purge Cloudflare cache {StatusCode}: {Errors}", response.StatusCode, errors);
            return false;
        }

        _logger.LogDebug("{Body}", purgeResponse);
        return true;
    }
}
