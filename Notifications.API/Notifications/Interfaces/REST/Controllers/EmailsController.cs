using OsitoPolar.Notifications.Service.Shared.Infrastructure.Pipeline.Middleware;
using OsitoPolar.Notifications.Service.Shared.Infrastructure.Tokens.JWT.Services;
using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;
using OsitoPolar.Notifications.Service.Application.Internal.CommandServices;
using OsitoPolar.Notifications.Service.Domain.Model.Commands;
using OsitoPolar.Notifications.Service.Domain.Model.ValueObjects;

namespace OsitoPolar.Notifications.Service.Interfaces.REST.Controllers;

/// <summary>
/// Controller for sending emails - called by other microservices
/// </summary>
[RequireRoles(Roles.Service, Roles.Admin)]
[ApiController]
[Route("api/v1/notifications/emails")]
[Produces(MediaTypeNames.Application.Json)]
[SwaggerTag("Email Notifications - Microservice Communication")]
public class EmailsController : ControllerBase
{
    private readonly IEmailCommandService _emailCommandService;
    private readonly ILogger<EmailsController> _logger;

    public EmailsController(
        IEmailCommandService emailCommandService,
        ILogger<EmailsController> logger)
    {
        _emailCommandService = emailCommandService;
        _logger = logger;
    }

    /// <summary>
    /// Send a simple email (called by other services)
    /// </summary>
    [HttpPost("simple")]
    [SwaggerOperation(
        Summary = "Send Simple Email",
        Description = "Sends a simple HTML email. Used by other microservices to send basic notifications.",
        OperationId = "SendSimpleEmail")]
    [SwaggerResponse(StatusCodes.Status200OK, "Email sent successfully")]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "Invalid request")]
    [SwaggerResponse(StatusCodes.Status500InternalServerError, "Failed to send email")]
    public async Task<IActionResult> SendSimpleEmail([FromBody] SendSimpleEmailRequest request)
    {
        try
        {
            _logger.LogInformation("Received request to send simple email to {Email}", request.To);

            var success = await _emailCommandService.SendRawEmailAsync(
                request.To,
                request.ToName,
                request.Subject,
                request.Body
            );

            if (success)
            {
                return Ok(new { message = "Email sent successfully", recipient = request.To });
            }

            return StatusCode(500, new { message = "Failed to send email" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending simple email to {Email}", request.To);
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    /// <summary>
    /// Send a templated email (called by other services)
    /// </summary>
    [HttpPost("templated")]
    [SwaggerOperation(
        Summary = "Send Templated Email",
        Description = "Sends an email using a predefined template. Used by other microservices for consistent email formatting.",
        OperationId = "SendTemplatedEmail")]
    [SwaggerResponse(StatusCodes.Status200OK, "Email sent successfully")]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "Invalid request or template")]
    [SwaggerResponse(StatusCodes.Status500InternalServerError, "Failed to send email")]
    public async Task<IActionResult> SendTemplatedEmail([FromBody] SendTemplatedEmailRequest request)
    {
        try
        {
            _logger.LogInformation("Received request to send templated email to {Email} with template {Template}",
                request.To, request.TemplateName);

            // Parse template name to enum
            if (!Enum.TryParse<EmailTemplate>(request.TemplateName, ignoreCase: true, out var template))
            {
                return BadRequest(new { message = $"Invalid template name: {request.TemplateName}" });
            }

            var command = new SendEmailCommand
            {
                To = request.To,
                ToName = request.ToName,
                Template = template,
                TemplateData = request.TemplateData ?? new Dictionary<string, object>()
            };

            var success = await _emailCommandService.SendTemplatedEmailAsync(command);

            if (success)
            {
                return Ok(new { message = "Email sent successfully", recipient = request.To, template = request.TemplateName });
            }

            return StatusCode(500, new { message = "Failed to send email" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending templated email to {Email}", request.To);
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    /// <summary>
    /// Send welcome email (convenience endpoint for IAM Service)
    /// </summary>
    [HttpPost("welcome")]
    [SwaggerOperation(
        Summary = "Send Welcome Email",
        Description = "Convenience endpoint to send a welcome email to a new user. Called by IAM Service after registration.",
        OperationId = "SendWelcomeEmail")]
    [SwaggerResponse(StatusCodes.Status200OK, "Email sent successfully")]
    [SwaggerResponse(StatusCodes.Status500InternalServerError, "Failed to send email")]
    public async Task<IActionResult> SendWelcomeEmail([FromBody] SendWelcomeEmailRequest request)
    {
        try
        {
            _logger.LogInformation("Sending welcome email to {Email}", request.Email);

            var command = new SendEmailCommand
            {
                To = request.Email,
                ToName = request.FullName,
                Template = EmailTemplate.Welcome,
                TemplateData = new Dictionary<string, object>
                {
                    { "name", request.FullName },
                    { "planName", "Free Plan" },
                    { "dashboardUrl", "https://app.ositopolar.com/dashboard" }
                }
            };

            var success = await _emailCommandService.SendTemplatedEmailAsync(command);

            if (success)
            {
                return Ok(new { message = "Welcome email sent successfully", recipient = request.Email });
            }

            return StatusCode(500, new { message = "Failed to send welcome email" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending welcome email to {Email}", request.Email);
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    /// <summary>
    /// Send 2FA code email (convenience endpoint for IAM Service)
    /// </summary>
    [HttpPost("2fa-code")]
    [SwaggerOperation(
        Summary = "Send 2FA Code Email",
        Description = "Sends a 2FA verification code email. Called by IAM Service during 2FA setup/verification.",
        OperationId = "Send2FACodeEmail")]
    [SwaggerResponse(StatusCodes.Status200OK, "Email sent successfully")]
    [SwaggerResponse(StatusCodes.Status500InternalServerError, "Failed to send email")]
    public async Task<IActionResult> Send2FACodeEmail([FromBody] Send2FACodeEmailRequest request)
    {
        try
        {
            _logger.LogInformation("Sending 2FA code email to {Email}", request.Email);

            var htmlBody = $@"
                <!DOCTYPE html>
                <html>
                <head>
                    <style>
                        body {{ font-family: Arial, sans-serif; padding: 20px; }}
                        .container {{ max-width: 600px; margin: 0 auto; background: #f5f5f5; padding: 30px; border-radius: 8px; }}
                        .code {{ font-size: 32px; font-weight: bold; color: #4A90E2; text-align: center; padding: 20px; background: white; border-radius: 8px; }}
                    </style>
                </head>
                <body>
                    <div class='container'>
                        <h1>🔐 Your 2FA Verification Code</h1>
                        <p>Your verification code is:</p>
                        <div class='code'>{request.Code}</div>
                        <p>This code expires in 10 minutes.</p>
                        <p>If you didn't request this code, please ignore this email.</p>
                    </div>
                </body>
                </html>
            ";

            var success = await _emailCommandService.SendRawEmailAsync(
                request.Email,
                string.Empty,
                "Your 2FA Verification Code",
                htmlBody
            );

            if (success)
            {
                return Ok(new { message = "2FA code email sent successfully", recipient = request.Email });
            }

            return StatusCode(500, new { message = "Failed to send 2FA code email" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending 2FA code email to {Email}", request.Email);
            return StatusCode(500, new { message = "Internal server error" });
        }
    }
}

// DTOs for email requests
public record SendSimpleEmailRequest(
    string To,
    string ToName,
    string Subject,
    string Body
);

public record SendTemplatedEmailRequest(
    string To,
    string? ToName,
    string TemplateName,
    Dictionary<string, object>? TemplateData
);

public record SendWelcomeEmailRequest(
    string Email,
    string FullName
);

public record Send2FACodeEmailRequest(
    string Email,
    string Code
);
