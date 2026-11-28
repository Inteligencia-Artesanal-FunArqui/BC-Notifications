using System.Text.Json;

namespace OsitoPolar.Notifications.Service.Infrastructure.External.Http;

public class EquipmentHttpFacade : IEquipmentHttpFacade
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<EquipmentHttpFacade> _logger;

    public EquipmentHttpFacade(HttpClient httpClient, ILogger<EquipmentHttpFacade> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<string?> GetEquipmentNameById(int equipmentId)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/equipments/{equipmentId}");

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<EquipmentResponse>(content,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                return result?.Name;
            }

            _logger.LogWarning("[Notifications->Equipment] Failed to get equipment {EquipmentId}: {StatusCode}",
                equipmentId, response.StatusCode);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Notifications->Equipment] Error getting equipment {EquipmentId}", equipmentId);
            return null;
        }
    }

    private record EquipmentResponse(int Id, string Name);
}
