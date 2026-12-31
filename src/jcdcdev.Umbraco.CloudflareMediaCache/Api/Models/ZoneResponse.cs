using System.Text.Json.Serialization;

namespace jcdcdev.Umbraco.CloudflareMediaCache.Api.Models;

public class ZoneResponse
{
    [JsonPropertyName("result")] public Result Result { get; set; } = new();

    [JsonPropertyName("success")] public bool Success { get; set; }

    [JsonPropertyName("errors")] public List<CloudflareError> Errors { get; set; } = [];

    [JsonPropertyName("messages")] public List<CloudflareError> Messages { get; set; } = [];
}
