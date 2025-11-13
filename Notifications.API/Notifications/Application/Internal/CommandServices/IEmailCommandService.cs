using OsitoPolar.Notifications.Service.Domain.Model.Commands;

namespace OsitoPolar.Notifications.Service.Application.Internal.CommandServices;

/// <summary>
/// Email command service interface
/// </summary>
public interface IEmailCommandService
{
    /// <summary>
    /// Send an email using a template
    /// </summary>
    Task<bool> SendTemplatedEmailAsync(SendEmailCommand command);

    /// <summary>
    /// Send a raw HTML email
    /// </summary>
    Task<bool> SendRawEmailAsync(string to, string toName, string subject, string htmlBody);
}
