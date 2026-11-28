namespace OsitoPolar.Notifications.Service.Infrastructure.External.Http;

/// <summary>
/// HTTP Facade for Profiles service
/// Used to get user information for notifications
/// </summary>
public interface IProfilesHttpFacade
{
    /// <summary>
    /// Get user ID of a provider by provider ID
    /// Needed for sending notifications to providers
    /// </summary>
    Task<int> GetProviderUserIdByProviderId(int providerId);

    /// <summary>User ID behind an owner profile ID (notifications are addressed to users, service requests carry owner profile IDs). 0 when unknown.</summary>
    Task<int> GetOwnerUserIdByOwnerId(int ownerId);
}
