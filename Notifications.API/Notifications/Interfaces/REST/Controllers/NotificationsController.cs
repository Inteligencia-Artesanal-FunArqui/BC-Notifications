using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;
using OsitoPolar.Notifications.Service.Domain.Model.Commands;
using OsitoPolar.Notifications.Service.Domain.Model.Queries;
using OsitoPolar.Notifications.Service.Domain.Services;
using OsitoPolar.Notifications.Service.Shared.Contracts;
using OsitoPolar.Notifications.Service.Shared.Domain.Model;

namespace OsitoPolar.Notifications.Service.Interfaces.REST.Controllers;

/// <summary>
/// Controller for authenticated notification endpoints - requires JWT token
/// These endpoints extract userId from the JWT token
/// </summary>
[ApiController]
[Route("api/v1/notifications")]
[Produces(MediaTypeNames.Application.Json)]
[SwaggerTag("Authenticated Notification Endpoints")]
public class NotificationsController : ControllerBase
{
    private readonly IInAppNotificationCommandService _commandService;
    private readonly IInAppNotificationQueryService _queryService;
    private readonly ILogger<NotificationsController> _logger;

    public NotificationsController(
        IInAppNotificationCommandService commandService,
        IInAppNotificationQueryService queryService,
        ILogger<NotificationsController> logger)
    {
        _commandService = commandService;
        _queryService = queryService;
        _logger = logger;
    }

    /// <summary>
    /// Get the authenticated user from the JWT token
    /// </summary>
    private User? GetAuthenticatedUser()
    {
        return HttpContext.Items["User"] as User;
    }

    /// <summary>
    /// Get count of unread notifications for the authenticated user
    /// This endpoint extracts userId from the JWT token
    /// </summary>
    [HttpGet("unread-count")]
    [SwaggerOperation(
        Summary = "Get Unread Notification Count (Authenticated)",
        Description = "Returns the count of unread notifications for the authenticated user. Uses JWT token to identify user.",
        OperationId = "GetAuthenticatedUnreadNotificationCount")]
    [SwaggerResponse(StatusCodes.Status200OK, "Unread count")]
    [SwaggerResponse(StatusCodes.Status401Unauthorized, "User not authenticated")]
    public async Task<IActionResult> GetUnreadNotificationCount()
    {
        try
        {
            var user = GetAuthenticatedUser();
            if (user == null)
            {
                _logger.LogWarning("Unauthorized access attempt to unread-count endpoint");
                return Unauthorized(new { message = "User not authenticated" });
            }

            _logger.LogInformation("Fetching unread notification count for user {UserId}", user.Id);

            var query = new GetUnreadNotificationCountQuery(user.Id);
            var count = await _queryService.Handle(query);

            return Ok(new { userId = user.Id, unreadCount = count });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting unread count for authenticated user");
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    /// <summary>
    /// Get the authenticated user's notifications, newest first. Shape matches the frontend
    /// (description/status) and keeps the original fields (message/isRead). Paging via page/pageSize.
    /// </summary>
    [HttpGet]
    [SwaggerOperation(
        Summary = "Get My Notifications (Authenticated)",
        Description = "Returns all notifications for the authenticated user, ordered by newest first.",
        OperationId = "GetMyNotifications")]
    [SwaggerResponse(StatusCodes.Status200OK, "List of notifications")]
    [SwaggerResponse(StatusCodes.Status401Unauthorized, "User not authenticated")]
    public async Task<IActionResult> GetMyNotifications([FromQuery] int? page = null, [FromQuery] int? pageSize = null)
    {
        var user = GetAuthenticatedUser();
        if (user == null)
        {
            return Unauthorized(new { message = "User not authenticated" });
        }

        var notifications = await _queryService.Handle(new GetNotificationsByUserIdQuery(user.Id));
        var response = notifications.OrderByDescending(n => n.Timestamp).Select(ToResource).ToList();
        return this.PagedOk(response, page, pageSize);
    }

    /// <summary>
    /// Frontend alias: PATCH /notifications/{id} with {status:'read'} (or {isRead:true}).
    /// </summary>
    [HttpPatch("{notificationId:int}")]
    [SwaggerOperation(Summary = "Update Notification (mark read)", OperationId = "PatchNotification")]
    public async Task<IActionResult> PatchNotification(int notificationId, [FromBody] PatchNotificationRequest request)
    {
        var user = GetAuthenticatedUser();
        if (user == null) return Unauthorized(new { message = "User not authenticated" });

        var markRead = string.Equals(request.Status, "read", StringComparison.OrdinalIgnoreCase) || request.IsRead == true;
        if (!markRead)
            return new ObjectResult(new ProblemDetails { Status = 400, Title = "Validation failed", Detail = "Only status 'read' is supported." }) { StatusCode = 400 };

        var notification = await _commandService.Handle(new MarkNotificationAsReadCommand(notificationId, user.Id));
        if (notification == null)
            return new ObjectResult(new ProblemDetails { Status = 404, Title = "Not found", Detail = "Notification not found." }) { StatusCode = 404 };
        return Ok(ToResource(notification));
    }

    private static object ToResource(Domain.Model.Aggregates.InAppNotification n) => new
    {
        id = n.Id,
        userId = n.UserId,
        title = n.Title,
        message = n.Message,
        description = n.Message,
        type = n.Type,
        severity = n.Severity,
        equipmentId = n.EquipmentId,
        serviceRequestId = n.ServiceRequestId,
        isRead = n.IsRead,
        status = n.IsRead ? "read" : "unread",
        timestamp = n.Timestamp,
        readAt = n.ReadAt,
        metadata = n.Metadata
    };

    /// <summary>
    /// Mark a specific notification as read (authenticated)
    /// </summary>
    [HttpPatch("{notificationId:int}/read")]
    [SwaggerOperation(
        Summary = "Mark Notification as Read (Authenticated)",
        Description = "Marks a specific notification as read for the authenticated user.",
        OperationId = "MarkMyNotificationAsRead")]
    [SwaggerResponse(StatusCodes.Status200OK, "Notification marked as read")]
    [SwaggerResponse(StatusCodes.Status401Unauthorized, "User not authenticated")]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Notification not found")]
    public async Task<IActionResult> MarkAsRead(int notificationId)
    {
        try
        {
            var user = GetAuthenticatedUser();
            if (user == null)
            {
                return Unauthorized(new { message = "User not authenticated" });
            }

            _logger.LogInformation("Marking notification {NotificationId} as read for user {UserId}",
                notificationId, user.Id);

            var command = new MarkNotificationAsReadCommand(notificationId, user.Id);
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
    /// Mark all notifications as read for the authenticated user
    /// </summary>
    [HttpPatch("read-all")]
    [SwaggerOperation(
        Summary = "Mark All Notifications as Read (Authenticated)",
        Description = "Marks all notifications as read for the authenticated user.",
        OperationId = "MarkAllMyNotificationsAsRead")]
    [SwaggerResponse(StatusCodes.Status200OK, "All notifications marked as read")]
    [SwaggerResponse(StatusCodes.Status401Unauthorized, "User not authenticated")]
    public async Task<IActionResult> MarkAllAsRead()
    {
        try
        {
            var user = GetAuthenticatedUser();
            if (user == null)
            {
                return Unauthorized(new { message = "User not authenticated" });
            }

            _logger.LogInformation("Marking all notifications as read for user {UserId}", user.Id);

            var command = new MarkAllNotificationsAsReadCommand(user.Id);
            await _commandService.Handle(command);

            return Ok(new { message = "All notifications marked as read", userId = user.Id });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error marking all notifications as read for authenticated user");
            return StatusCode(500, new { message = "Internal server error" });
        }
    }
}

public class PatchNotificationRequest
{
    public string? Status { get; set; }
    public bool? IsRead { get; set; }
}
