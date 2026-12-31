using jcdcdev.Umbraco.CloudflareMediaCache.Api;
using jcdcdev.Umbraco.CloudflareMediaCache.Api.Models;
using jcdcdev.Umbraco.CloudflareMediaCache.Models;
using Microsoft.Extensions.Options;
using Umbraco.Cms.Core.HealthChecks;

namespace jcdcdev.Umbraco.CloudflareMediaCache;

[HealthCheck(HealthCheckId, HealthCheckName, Description = "Checks the Cloudflare API to ensure it is available.", Group = "Cloudflare")]
public class CloudflareCacheHealthCheck(IOptions<CloudflareCacheOptions> options, ICloudflareCacheApiClient client) : HealthCheck
{
    private const string HealthCheckId = "3f0bbea9-d82e-4805-b9c0-aae4c8bf96eb";
    private const string HealthCheckName = "Cloudflare Cache Health Check";
    private readonly CloudflareCacheOptions _options = options.Value;

    public override async Task<IEnumerable<HealthCheckStatus>> GetStatusAsync()
    {
        if (!_options.Enabled)
        {
            return new[]
            {
                new HealthCheckStatus("Cloudflare Cache is not enabled.")
                {
                    Description = "Enable Cloudflare Cache in settings.",
                    ResultType = StatusResultType.Info
                }
            };
        }

        var statuses = new List<HealthCheckStatus>();

        if (_options.Mode == PurgeCacheMode.Unknown)
        {
            statuses.Add(new HealthCheckStatus("Cloudflare Cache Mode is not set.")
            {
                Description = "Set Cloudflare Cache Mode in settings.",
                ResultType = StatusResultType.Error
            });
        }

        var response = await client.GetZoneDetails();
        var zoneResponse = response.Result;
        if (!response.Success)
        {
            var description = "Check your ZoneId and Key are correct.";
            if (zoneResponse?.Errors.Any() ?? false)
            {
                description += $"\n\n{string.Join("\n", zoneResponse!.Errors.Select(x => $"{x.Code}: {x.Message}"))}";
            }

            statuses.Add(new HealthCheckStatus("Cloudflare API is not available.")
            {
                Description = description,
                ResultType = StatusResultType.Error
            });
            return statuses;
        }

        statuses.Add(GetPermissionStatus(zoneResponse));
        var planStatus = GetPlanStatus(_options.Mode);
        if (planStatus != null)
        {
            statuses.Add(planStatus);
        }

        return statuses;
    }

    private static HealthCheckStatus GetPermissionStatus(ZoneResponse? zoneResponse)
    {
        var name = zoneResponse?.Result.Name ?? "Unknown";
        var permissions = string.Join("\n", zoneResponse?.Result.Permissions ?? []);
        return new HealthCheckStatus("Cloudflare API is available.")
        {
            Description = $"Zone: {name}\n{permissions}",
            ResultType = StatusResultType.Success
        };
    }

    private static HealthCheckStatus? GetPlanStatus(PurgeCacheMode mode)
    {
        switch (mode)
        {
            case PurgeCacheMode.All:
                return
                    new HealthCheckStatus($"Cache Mode {mode} - Cloudflare Plan")
                    {
                        Description =
                            "All Cloudflare plans support purging by Prefix (per media URL). Enable it in settings to reduce purge scope.",
                        ResultType = StatusResultType.Warning
                    };
            case PurgeCacheMode.Prefix:
                return
                    new HealthCheckStatus($"Cache Mode {mode} - Cloudflare Plan")
                    {
                        Description =
                            "All Cloudflare plans support purging by Prefix (per media URL).",
                        ResultType = StatusResultType.Success
                    };
            case PurgeCacheMode.Unknown:
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }

        return null;
    }


    public override HealthCheckStatus ExecuteAction(HealthCheckAction action) => new("How did you get here?")
    {
        ResultType = StatusResultType.Info
    };
}
