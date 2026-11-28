namespace OsitoPolar.Notifications.Service.Infrastructure.External.Http;

/// <summary>
/// HTTP Facade for communicating with the ServiceRequests microservice.
/// Used to fetch owner information for work order completion notifications.
/// </summary>
public interface IServiceRequestsHttpFacade
{
    /// <summary>
    /// Get the owner (client) ID from a service request.
    /// Used to send notifications when work orders complete.
    /// </summary>
    /// <param name="serviceRequestId">The service request ID</param>
    /// <returns>The client/owner ID if found, null otherwise</returns>
    Task<int?> GetOwnerIdByServiceRequestId(int serviceRequestId);
}
