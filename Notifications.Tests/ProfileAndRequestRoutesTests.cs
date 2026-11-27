using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using OsitoPolar.Notifications.Service.Infrastructure.External.Http;
using Xunit;

namespace Notifications.Tests;

/// <summary>Found by the B7 integration run: both facades called routes that do not exist (404), so completion notifications were never sent.</summary>
public class ProfileAndRequestRoutesTests
{
    private sealed class Recorder(Func<string, string?> body) : HttpMessageHandler
    {
        public List<string> Paths = new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var path = request.RequestUri!.AbsolutePath;
            Paths.Add(path);
            var b = body(path);
            return Task.FromResult(b == null
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(b, System.Text.Encoding.UTF8, "application/json") });
        }
    }

    private static HttpClient Client(Recorder r) => new(r) { BaseAddress = new Uri("http://svc") };

    [Fact]
    public async Task ServiceRequests_UsesHyphenatedRoute()
    {
        var r = new Recorder(p => p == "/api/v1/service-requests/7" ? "{\"id\":7,\"clientId\":3}" : null);
        var f = new ServiceRequestsHttpFacade(Client(r), NullLogger<ServiceRequestsHttpFacade>.Instance);
        Assert.Equal(3, await f.GetOwnerIdByServiceRequestId(7));
    }

    [Fact]
    public async Task Profiles_ResolveOwnerAndProviderUserIds_FromExistingRoutes()
    {
        var r = new Recorder(p => p switch
        {
            "/api/v1/profiles/owners/3" => "{\"id\":3,\"userId\":30}",
            "/api/v1/profiles/providers/5" => "{\"id\":5,\"userId\":50}",
            _ => null
        });
        var f = new ProfilesHttpFacade(Client(r), NullLogger<ProfilesHttpFacade>.Instance);
        Assert.Equal(30, await f.GetOwnerUserIdByOwnerId(3));
        Assert.Equal(50, await f.GetProviderUserIdByProviderId(5));
    }
}
