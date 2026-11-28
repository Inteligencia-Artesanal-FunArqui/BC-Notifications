namespace OsitoPolar.Notifications.Service.Infrastructure.External.Http;

/// <summary>
/// HTTP Facade for Equipment service
/// Used to get equipment information for notifications
/// </summary>
public interface IEquipmentHttpFacade
{
    /// <summary>
    /// Get equipment name by ID
    /// Used in equipment rental notifications
    /// </summary>
    Task<string?> GetEquipmentNameById(int equipmentId);
}
