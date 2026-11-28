using OsitoPolar.Shared.Caching;
using System.Text.Json;

namespace OsitoPolar.Notifications.Service.Infrastructure.External.Http;

public class ProfilesHttpFacade : IProfilesHttpFacade
{
    private readonly LookupCache? _lookups;
    private readonly HttpClient _httpClient;
    private readonly ILogger<ProfilesHttpFacade> _logger;

    public ProfilesHttpFacade(HttpClient httpClient, ILogger<ProfilesHttpFacade> logger, LookupCache? lookups = null)
    {
        _lookups = lookups;
        _httpClient = httpClient;
        _logger = logger;
    }

    public Task<int> GetProviderUserIdByProviderId(int providerId) =>
        LookupCache.Cached(_lookups, $"ProfilesHttpFacade:GetProviderUserIdByProviderId:{providerId}", () => GetProviderUserIdByProviderIdCore(providerId));

    private async Task<int> GetProviderUserIdByProviderIdCore(int providerId)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/profiles/providers/{providerId}");

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<UserIdResponse>(content,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                return result?.UserId ?? 0;
            }

            _logger.LogWarning("[Notifications->Profiles] Failed to get userId for provider {ProviderId}: {StatusCode}",
                providerId, response.StatusCode);
            return 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Notifications->Profiles] Error getting userId for provider {ProviderId}", providerId);
            return 0;
        }
    }

    public Task<int> GetOwnerUserIdByOwnerId(int ownerId) =>
        LookupCache.Cached(_lookups, $"ProfilesHttpFacade:GetOwnerUserIdByOwnerId:{ownerId}", () => GetUserIdAsync($"/api/v1/profiles/owners/{ownerId}", $"owner {ownerId}"));

    private async Task<int> GetUserIdAsync(string path, string what)
    {
        try
        {
            var response = await _httpClient.GetAsync(path);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("[Notifications->Profiles] Failed to get userId for {What}: {StatusCode}", what, response.StatusCode);
                return 0;
            }
            var result = JsonSerializer.Deserialize<UserIdResponse>(await response.Content.ReadAsStringAsync(),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            return result?.UserId ?? 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Notifications->Profiles] Error getting userId for {What}", what);
            return 0;
        }
    }

    private record UserIdResponse(int UserId);
}
