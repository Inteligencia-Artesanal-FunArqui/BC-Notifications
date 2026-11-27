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
            var response = await _httpClient.GetAsync($"/api/v1/profiles/providers/{providerId}/user-id");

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

    private record UserIdResponse(int UserId);
}
