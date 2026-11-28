using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OsitoPolar.Notifications.Service.Domain.Services;
using OsitoPolar.Notifications.Service.Infrastructure.External.MailerSend;
using Xunit;

namespace Notifications.Tests;

/// <summary>There is no SMTP service: without credentials sending an e-mail is a logged no-op, never an exception or a failure that blocks a consumer.</summary>
public class EmailWithoutSmtpTests
{
    private static MailerSendEmailProvider Provider(MailerSendConfiguration c) =>
        new(Options.Create(c), NullLogger<MailerSendEmailProvider>.Instance);

    private static readonly EmailRequest Mail = new() { To = "ana@x.com", Subject = "Hi", HtmlBody = "<p>hi</p>" };

    [Theory]
    [InlineData("", "", "")]
    [InlineData("smtp.mailersend.net", "YOUR_MAILERSEND_USERNAME_HERE", "")]
    [InlineData("smtp.mailersend.net", "user", "")]
    [InlineData("smtp.mailersend.net", "", "pw")]
    [InlineData("", "user", "pw")]
    [InlineData("smtp.mailersend.net", "YOUR_MAILERSEND_USERNAME_HERE", "pw")]
    public async Task Missing_or_placeholder_credentials_skip_sending_quietly(string host, string user, string pw)
    {
        var result = await Provider(new MailerSendConfiguration { SmtpHost = host, SmtpPort = 587, SmtpUsername = user, SmtpPassword = pw, FromEmail = "noreply@x.com", FromName = "X" }).SendEmailAsync(Mail);

        Assert.True(result.Success);
        Assert.StartsWith("skipped", result.MessageId);
    }
}
