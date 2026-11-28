using OsitoPolar.Notifications.Service.Shared.Infrastructure.Pipeline.Middleware;
using OsitoPolar.Notifications.Service.Shared.Infrastructure.Tokens.JWT.Services;
using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;
using OsitoPolar.Notifications.Service.Domain.Model.Commands;
using OsitoPolar.Notifications.Service.Domain.Model.Queries;
using OsitoPolar.Notifications.Service.Domain.Services;

namespace OsitoPolar.Notifications.Service.Interfaces.REST.Controllers;

/// <summary>
/// Controller for managing in-app notifications - called by other microservices
/// </summary>
[ApiController]
[Route("api/v1/notifications/in-app")]
[Produces(MediaTypeNames.Application.Json)]
[SwaggerTag("In-App Notifications - Microservice Communication")]
public class InAppNotificationsController : ControllerBase
{
    private readonly IInAppNotificationCommandService _commandService;
    private readonly IInAppNotificationQueryService _queryService;
    private readonly ILogger<InAppNotificationsController> _logger;

    public InAppNotificationsController(
        IInAppNotificationCommandService commandService,
        IInAppNotificationQueryService queryService,
        ILogger<InAppNotificationsController> logger)
    {
        _commandService = commandService;
        _queryService = queryService;
        _logger = logger;
    }

    /// <summary>
    /// Create a new in-app notification (called by other services)
    /// </summary>
    [RequireRoles(Roles.Service, Roles.Admin)]
    [HttpPost]
    [SwaggerOperation(
        Summary = "Create In-App Notification",
        Description = "Creates a new in-app notification for a user. Used by other microservices to notify users of events.",
        OperationId = "CreateInAppNotification")]
    [SwaggerResponse(StatusCodes.Status201Created, "Notification created successfully")]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "Invalid request")]
    [SwaggerResponse(StatusCodes.Status500InternalServerError, "Failed to create notification")]
    public async Task<IActionResult> CreateNotification([FromBody] CreateInAppNotificationRequest request)
    {
        try
        {
            _logger.LogInformation("Creating in-app notification for user {UserId}", request.UserId);

            var command = new CreateInAppNotificationCommand(
                request.UserId,
                request.Title,
                request.Message,
                request.Type,
                request.Severity ?? "info",
                request.EquipmentId,
                request.ServiceRequestId,
                request.Metadata
            );

            var notification = await _commandService.Handle(command);

            var response = new
            {
                id = notification.Id,
                userId = notification.UserId,
                title = notification.Title,
                message = notification.Message,
                type = notification.Type,
                severity = notification.Severity,
                equipmentId = notification.EquipmentId,
                serviceRequestId = notification.ServiceRequestId,
                isRead = notification.IsRead,
                timestamp = notification.Timestamp,
                metadata = notification.Metadata
            };

            return CreatedAtAction(nameof(GetUserNotifications), new { userId = notification.UserId }, response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating notification for user {UserId}", request.UserId);
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    /// <summary>
    /// Get all notifications for a user
    /// </summary>
    [HttpGet("user/{userId:int}")]
    [SwaggerOperation(
        Summary = "Get User Notifications",
        Description = "Returns all notifications for a specific user, ordered by newest first.",
        OperationId = "GetUserNotifications")]
    [SwaggerResponse(StatusCodes.Status200OK, "List of notifications")]
    [SwaggerResponse(StatusCodes.Status404NotFound, "User not found")]
    public async Task<IActionResult> GetUserNotifications(int userId)
    {
        var denied = HttpContext.EnsureSelfOrPrivileged(userId);
        if (denied != null) return denied;

        try
        {
            _logger.LogInformation("Fetching notifications for user {UserId}", userId);

            var query = new GetNotificationsByUserIdQuery(userId);
            var notifications = await _queryService.Handle(query);

            var response = notifications.Select(n => new
            {
                id = n.Id,
                userId = n.UserId,
                title = n.Title,
                message = n.Message,
                type = n.Type,
                severity = n.Severity,
                equipmentId = n.EquipmentId,
                serviceRequestId = n.ServiceRequestId,
                isRead = n.IsRead,
                timestamp = n.Timestamp,
                readAt = n.ReadAt,
                metadata = n.Metadata
            });

            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting notifications for user {UserId}", userId);
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    /// <summary>
    /// Get count of unread notifications for a user
    /// </summary>
    [HttpGet("user/{userId:int}/unread-count")]
    [SwaggerOperation(
        Summary = "Get Unread Notification Count",
        Description = "Returns the count of unread notifications for a user. Perfect for displaying in a notification badge.",
        OperationId = "GetUnreadNotificationCount")]
    [SwaggerResponse(StatusCodes.Status200OK, "Unread count")]
    [SwaggerResponse(StatusCodes.Status404NotFound, "User not found")]
    public async Task<IActionResult> GetUnreadNotificationCount(int userId)
    {
        var denied = HttpContext.EnsureSelfOrPrivileged(userId);
        if (denied != null) return denied;

        try
        {
            _logger.LogInformation("Fetching unread notification count for user {UserId}", userId);

            var query = new GetUnreadNotificationCountQuery(userId);
            var count = await _queryService.Handle(query);

            return Ok(new { userId, unreadCount = count });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting unread count for user {UserId}", userId);
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    /// <summary>
    /// Mark a specific notification as read
    /// </summary>
    [HttpPatch("{notificationId:int}/read")]
    [SwaggerOperation(
        Summary = "Mark Notification as Read",
        Description = "Marks a specific notification as read.",
        OperationId = "MarkNotificationAsRead")]
    [SwaggerResponse(StatusCodes.Status200OK, "Notification marked as read")]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Notification not found")]
    public async Task<IActionResult> MarkAsRead(int notificationId, [FromQuery] int userId = 0)
    {
        var denied = HttpContext.EnsureSelfOrPrivileged(userId);
        if (denied != null) return denied;
        if (userId == 0) userId = HttpContext.GetCaller()!.Id;

        try
        {
            _logger.LogInformation("Marking notification {NotificationId} as read for user {UserId}",
                notificationId, userId);

            var command = new MarkNotificationAsReadCommand(notificationId, userId);
            var notification = await _commandService.Handle(command);

            if (notification == null)
            {
                return NotFound(new { message = "Notification not found" });
            }

            return Ok(new
            {
                message = "Notification marked as read",
                notification = new
                {
                    id = notification.Id,
                    isRead = notification.IsRead,
                    readAt = notification.ReadAt
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error marking notification {NotificationId} as read", notificationId);
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    /// <summary>
    /// Mark all notifications as read for a user
    /// </summary>
    [HttpPatch("user/{userId:int}/read-all")]
    [SwaggerOperation(
        Summary = "Mark All Notifications as Read",
        Description = "Marks all notifications as read for a specific user.",
        OperationId = "MarkAllNotificationsAsRead")]
    [SwaggerResponse(StatusCodes.Status200OK, "All notifications marked as read")]
    public async Task<IActionResult> MarkAllAsRead(int userId)
    {
        var denied = HttpContext.EnsureSelfOrPrivileged(userId);
        if (denied != null) return denied;

        try
        {
            _logger.LogInformation("Marking all notifications as read for user {UserId}", userId);

            var command = new MarkAllNotificationsAsReadCommand(userId);
            await _commandService.Handle(command);

            return Ok(new { message = "All notifications marked as read", userId });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error marking all notifications as read for user {UserId}", userId);
            return StatusCode(500, new { message = "Internal server error" });
        }
    }
}

// DTOs for in-app notification requests
public record CreateInAppNotificationRequest(
    int UserId,
    string Title,
    string Message,
    string Type,
    string? Severity = "info",
    int? EquipmentId = null,
    int? ServiceRequestId = null,
    string? Metadata = null
);
