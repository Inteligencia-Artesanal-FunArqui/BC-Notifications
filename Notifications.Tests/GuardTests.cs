using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using OsitoPolar.Notifications.Service.Interfaces.REST.Controllers;
using OsitoPolar.Notifications.Service.Shared.Domain.Model;
using OsitoPolar.Notifications.Service.Shared.Infrastructure.Pipeline.Middleware;
using Xunit;

namespace Notifications.Tests;

public class GuardTests
{
    private static string[] RolesOf(MemberInfo m) =>
        m.GetCustomAttributes<RequireRolesAttribute>().SelectMany(a => RolesField(a)).ToArray();

    private static IEnumerable<string> RolesField(RequireRolesAttribute a) =>
        (string[])typeof(RequireRolesAttribute).GetField("_roles", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(a)!;

    [Fact]
    public void TestController_IsAdminOnly() =>
        Assert.Equal(new[] { "admin" }, RolesOf(typeof(NotificationsTestController)));

    [Fact]
    public void EmailsController_IsServiceOrAdminOnly() =>
        Assert.Equal(new[] { "service", "admin" }.OrderBy(x => x), RolesOf(typeof(EmailsController)).OrderBy(x => x));

    [Fact]
    public void CreateInApp_IsServiceOrAdminOnly()
    {
        var m = typeof(InAppNotificationsController).GetMethod("CreateNotification")!;
        Assert.Contains("service", RolesOf(m));
        Assert.DoesNotContain("owner", RolesOf(m));
    }

    private static InAppNotificationsController Controller(int callerId, string role)
    {
        var c = new InAppNotificationsController(null!, null!, NullLogger<InAppNotificationsController>.Instance);
        var http = new DefaultHttpContext();
        http.Items["User"] = new User(callerId, "", "") { Role = role };
        c.ControllerContext = new ControllerContext { HttpContext = http };
        return c;
    }

    [Fact]
    public async Task GetUserNotifications_ForOtherUser_Returns403()
    {
        var r = await Controller(5, "owner").GetUserNotifications(6);
        Assert.Equal(403, Assert.IsType<ObjectResult>(r).StatusCode);
    }

    [Fact]
    public async Task UnreadCount_ForOtherUser_Returns403()
    {
        var r = await Controller(5, "owner").GetUnreadNotificationCount(6);
        Assert.Equal(403, Assert.IsType<ObjectResult>(r).StatusCode);
    }

    [Fact]
    public async Task MarkAllAsRead_ForOtherUser_Returns403()
    {
        var r = await Controller(5, "owner").MarkAllAsRead(6);
        Assert.Equal(403, Assert.IsType<ObjectResult>(r).StatusCode);
    }

    [Fact]
    public async Task MarkAsRead_WithOtherUserId_Returns403()
    {
        var r = await Controller(5, "owner").MarkAsRead(1, 6);
        Assert.Equal(403, Assert.IsType<ObjectResult>(r).StatusCode);
    }
}
