using System.Text.Json;

namespace OsitoPolar.Notifications.Service.Infrastructure.External.Http;

/// <summary>
/// HTTP Facade implementation for ServiceRequests microservice communication.
/// Makes HTTP calls to ServiceRequests service to fetch service request data.
/// </summary>
public class ServiceRequestsHttpFacade : IServiceRequestsHttpFacade
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<ServiceRequestsHttpFacade> _logger;

    public ServiceRequestsHttpFacade(HttpClient httpClient, ILogger<ServiceRequestsHttpFacade> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<int?> GetOwnerIdByServiceRequestId(int serviceRequestId)
    {
        try
        {
            _logger.LogInformation(
                "[Notifications->ServiceRequests] Fetching owner ID for ServiceRequest {ServiceRequestId}",
                serviceRequestId);

            var response = await _httpClient.GetAsync($"/api/v1/service-requests/{serviceRequestId}");

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<ServiceRequestResponse>(content,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (result != null)
                {
                    _logger.LogInformation(
                        "[Notifications->ServiceRequests] Found ClientId {ClientId} for ServiceRequest {ServiceRequestId}",
                        result.ClientId, serviceRequestId);
                    return result.ClientId;
                }
            }
            else
            {
                _logger.LogWarning(
                    "[Notifications->ServiceRequests] Failed to fetch ServiceRequest {ServiceRequestId}: {StatusCode}",
                    serviceRequestId, response.StatusCode);
            }

            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "[Notifications->ServiceRequests] Error fetching owner ID for ServiceRequest {ServiceRequestId}",
                serviceRequestId);
            return null;
        }
    }

    // DTO for deserialization (only fields we need)
    private record ServiceRequestResponse(int Id, int ClientId);
}
