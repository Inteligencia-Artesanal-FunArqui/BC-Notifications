using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.Logging.Abstractions;
using OsitoPolar.Notifications.Service.Domain.Model.Aggregates;
using OsitoPolar.Notifications.Service.Domain.Model.Commands;
using OsitoPolar.Notifications.Service.Domain.Model.Queries;
using OsitoPolar.Notifications.Service.Domain.Services;
using OsitoPolar.Notifications.Service.Interfaces.REST.Controllers;
using OsitoPolar.Notifications.Service.Shared.Domain.Model;
using Xunit;

namespace Notifications.Tests;

public class NotificationsContractTests
{
    private class Store : IInAppNotificationCommandService, IInAppNotificationQueryService
    {
        public List<InAppNotification> Items = new();
        public Task<InAppNotification> Handle(CreateInAppNotificationCommand c) => throw new NotImplementedException();
        public Task<InAppNotification?> Handle(MarkNotificationAsReadCommand c)
        {
            var n = Items.FirstOrDefault(x => x.Id == c.NotificationId && x.UserId == c.UserId);
            n?.MarkAsRead();
            return Task.FromResult(n);
        }
        public Task Handle(MarkAllNotificationsAsReadCommand c) { Items.Where(x => x.UserId == c.UserId).ToList().ForEach(x => x.MarkAsRead()); return Task.CompletedTask; }
        public Task<IEnumerable<InAppNotification>> Handle(GetNotificationsByUserIdQuery q) => Task.FromResult<IEnumerable<InAppNotification>>(Items.Where(x => x.UserId == q.UserId).ToList());
        public Task<int> Handle(GetUnreadNotificationCountQuery q) => Task.FromResult(Items.Count(x => x.UserId == q.UserId && !x.IsRead));
        public Task<InAppNotification?> Handle(GetNotificationByIdQuery q) => Task.FromResult(Items.FirstOrDefault(x => x.Id == q.NotificationId));
    }

    private static InAppNotification Make(Store s, int id, int user, string title, int? equipment = null)
    {
        var n = new InAppNotification(user, title, "msg " + title, "service_request", "info", equipment);
        typeof(InAppNotification).GetProperty("Id")!.SetValue(n, id);
        s.Items.Add(n);
        return n;
    }

    private static NotificationsController Controller(Store s, int userId, string role = "owner")
    {
        var c = new NotificationsController(s, s, NullLogger<NotificationsController>.Instance);
        var http = new DefaultHttpContext();
        http.Items["User"] = new User(userId, "", "") { Role = role };
        c.ControllerContext = new ControllerContext { HttpContext = http };
        return c;
    }

    private static string Json(object o) => System.Text.Json.JsonSerializer.Serialize(o, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));

    [Fact]
    public async Task Get_ReturnsOnlyCallersNotifications_NewestFirst_WithFrontendFields()
    {
        var s = new Store();
        var a = Make(s, 1, 5, "older", equipment: 9);
        await Task.Delay(5);
        Make(s, 2, 5, "newer");
        Make(s, 3, 6, "someone else");
        var c = Controller(s, 5);
        var ok = Assert.IsType<OkObjectResult>(await c.GetMyNotifications(null, null));
        var json = Json(ok.Value!);
        Assert.Contains("\"title\":\"newer\"", json);
        Assert.True(json.IndexOf("newer") < json.IndexOf("older"));
        Assert.DoesNotContain("someone else", json);
        Assert.Contains("\"status\":\"unread\"", json);
        Assert.Contains("\"description\":\"msg older\"", json);
        Assert.Contains("\"equipmentId\":9", json);
        Assert.Equal("2", c.Response.Headers["X-Total-Count"].ToString());
    }

    [Fact]
    public async Task Patch_StatusRead_MarksReadAndReturnsFrontendShape()
    {
        var s = new Store();
        Make(s, 1, 5, "t");
        var ok = Assert.IsType<OkObjectResult>(await Controller(s, 5).PatchNotification(1, new PatchNotificationRequest { Status = "read" }));
        var json = Json(ok.Value!);
        Assert.Contains("\"status\":\"read\"", json);
        Assert.True(s.Items[0].IsRead);
    }

    [Fact]
    public async Task Patch_OtherUsersNotification_Returns404()
    {
        var s = new Store();
        Make(s, 1, 6, "t");
        var r = await Controller(s, 5).PatchNotification(1, new PatchNotificationRequest { Status = "read" });
        Assert.Equal(404, Assert.IsType<ObjectResult>(r).StatusCode);
        Assert.False(s.Items[0].IsRead);
    }

    [Fact]
    public async Task Patch_InvalidStatus_Returns400()
    {
        var s = new Store();
        Make(s, 1, 5, "t");
        var r = await Controller(s, 5).PatchNotification(1, new PatchNotificationRequest { Status = "banana" });
        Assert.Equal(400, Assert.IsType<ObjectResult>(r).StatusCode);
    }

    [Fact]
    public void Patch_RouteExists()
    {
        var m = typeof(NotificationsController).GetMethod("PatchNotification")!;
        Assert.Contains("{notificationId:int}", m.GetCustomAttributes<HttpPatchAttribute>().Select(a => a.Template));
    }
}
