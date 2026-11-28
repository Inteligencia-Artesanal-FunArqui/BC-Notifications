using MassTransit;
using MassTransit.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OsitoPolar.Notifications.Service.Application.EventHandlers;
using OsitoPolar.Notifications.Service.Domain.Model.Aggregates;
using OsitoPolar.Notifications.Service.Domain.Model.Commands;
using OsitoPolar.Notifications.Service.Domain.Services;
using OsitoPolar.Notifications.Service.Infrastructure.External.Http;
using OsitoPolar.Notifications.Service.Infrastructure.Persistence.EFC.Configuration;
using OsitoPolar.Notifications.Service.Shared.Infrastructure.Inbox;
using OsitoPolar.Shared.Events.Events;
using Xunit;

namespace Notifications.Tests;

public class InboxDedupeTests : IAsyncLifetime
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    private ServiceProvider _sp = null!;
    private ITestHarness _harness = null!;
    private readonly CountingNotifications _notes = new();

    public async Task InitializeAsync()
    {
        _conn.Open();
        var s = new ServiceCollection();
        s.AddLogging();
        s.AddDbContext<NotificationsDbContext>(o => o.UseSqlite(_conn));
        s.AddScoped<DbContext>(p => p.GetRequiredService<NotificationsDbContext>());
        s.AddScoped<IInbox, EfInbox>();
        s.AddSingleton<IInAppNotificationCommandService>(_notes);
        s.AddSingleton<IEquipmentHttpFacade, FakeEquipment>();
        s.AddSingleton<IServiceRequestsHttpFacade, FakeServiceRequests>();
        s.AddSingleton<IProfilesHttpFacade, FakeProfiles>();
        s.AddMassTransitTestHarness(x =>
        {
            x.AddConsumer<WorkOrderCompletedEventConsumer>();
            x.AddConsumer<PaymentProcessedEventConsumer>();
            x.AddConsumer<EquipmentRentalCompletedEventConsumer>();
            x.AddConsumer<UserRegisteredEventConsumer>();
        });
        _sp = s.BuildServiceProvider(true);
        using (var scope = _sp.CreateScope())
            await scope.ServiceProvider.GetRequiredService<NotificationsDbContext>().Database.EnsureCreatedAsync();
        _harness = _sp.GetRequiredService<ITestHarness>();
        await _harness.Start();
    }

    public async Task DisposeAsync()
    {
        await _harness.Stop();
        await _sp.DisposeAsync();
        _conn.Dispose();
    }

    private sealed class CountingNotifications : IInAppNotificationCommandService
    {
        public int Created;
        public System.Collections.Concurrent.ConcurrentBag<int> UserIds = new();
        public Task<InAppNotification> Handle(CreateInAppNotificationCommand command)
        {
            Interlocked.Increment(ref Created);
            UserIds.Add(command.UserId);
            return Task.FromResult<InAppNotification>(null!);
        }
        public Task<InAppNotification?> Handle(MarkNotificationAsReadCommand command) => Task.FromResult<InAppNotification?>(null);
        public Task Handle(MarkAllNotificationsAsReadCommand command) => Task.CompletedTask;
    }

    private sealed class FakeEquipment : IEquipmentHttpFacade
    {
        public Task<string?> GetEquipmentNameById(int equipmentId) => Task.FromResult<string?>("Freezer");
    }
    private sealed class FakeServiceRequests : IServiceRequestsHttpFacade
    {
        public Task<int?> GetOwnerIdByServiceRequestId(int serviceRequestId) => Task.FromResult<int?>(4);
    }
    private sealed class FakeProfiles : IProfilesHttpFacade
    {
        public Task<int> GetProviderUserIdByProviderId(int providerId) => Task.FromResult(55);
        public Task<int> GetOwnerUserIdByOwnerId(int ownerId) => Task.FromResult(ownerId + 100);
    }

    private async Task WaitConsumed<T>(int count) where T : class
    {
        for (var i = 0; i < 50; i++)
        {
            var n = 0;
            await foreach (var _ in _harness.Consumed.SelectAsync<T>()) n++;
            if (n >= count) { await Task.Delay(200); return; }
            await Task.Delay(100);
        }
    }

    [Fact]
    public async Task WorkOrderCompleted_Twice_OneNotification()
    {
        var ev = new WorkOrderCompletedEvent { WorkOrderId = 1, ServiceRequestId = 2, EquipmentId = 3, FinalStatus = "Resolved" };
        await _harness.Bus.Publish(ev);
        await _harness.Bus.Publish(ev);
        await WaitConsumed<WorkOrderCompletedEvent>(2);
        Assert.Equal(1, _notes.Created);
    }

    [Fact]
    public async Task PaymentProcessed_Twice_OneNotification()
    {
        var ev = new PaymentProcessedEvent { PaymentId = 9, UserId = 4, Amount = 10, Status = "Succeeded" };
        await _harness.Bus.Publish(ev);
        await _harness.Bus.Publish(ev);
        await WaitConsumed<PaymentProcessedEvent>(2);
        Assert.Equal(1, _notes.Created);
    }

    [Fact]
    public async Task RentalCompleted_Twice_TwoNotificationsTotal_OwnerAndProviderOnce()
    {
        var ev = new EquipmentRentalCompletedEvent { EquipmentId = 5, EquipmentName = "F", OwnerId = 4, ProviderId = 1, RentalDurationMonths = 2, StripeSessionId = "cs_x" };
        await _harness.Bus.Publish(ev);
        await _harness.Bus.Publish(ev);
        await WaitConsumed<EquipmentRentalCompletedEvent>(2);
        Assert.Equal(2, _notes.Created);
    }

    [Fact]
    public async Task RentalCompleted_AddressesOwnerNoticeToTheOwnersUserId_NotTheProfileId()
    {
        // OwnerId on the event is the owner PROFILE id (4); FakeProfiles maps it to user 104, provider 1 to user 55.
        await _harness.Bus.Publish(new EquipmentRentalCompletedEvent { EquipmentId = 5, EquipmentName = "F", OwnerId = 4, ProviderId = 1, StripeSessionId = "cs_user" });
        await WaitConsumed<EquipmentRentalCompletedEvent>(1);
        Assert.Equal(new[] { 55, 104 }, _notes.UserIds.OrderBy(x => x).ToArray());
    }

    [Fact]
    public async Task UserRegistered_Twice_OneWelcomeNotificationForThatUser()
    {
        var ev = new UserRegisteredEvent { UserId = 321, Username = "ana@x.com", Email = "ana@x.com", Role = "Provider" };
        await _harness.Bus.Publish(ev);
        await _harness.Bus.Publish(ev);
        await WaitConsumed<UserRegisteredEvent>(2);
        Assert.Equal(1, _notes.Created);
        Assert.Equal(new[] { 321 }, _notes.UserIds.ToArray());
    }

    [Fact]
    public async Task UserRegistered_DifferentUsers_EachGetOneWelcome()
    {
        await _harness.Bus.Publish(new UserRegisteredEvent { UserId = 1, Username = "a", Role = "Owner" });
        await _harness.Bus.Publish(new UserRegisteredEvent { UserId = 2, Username = "b", Role = "Provider" });
        await WaitConsumed<UserRegisteredEvent>(2);
        Assert.Equal(new[] { 1, 2 }, _notes.UserIds.OrderBy(x => x).ToArray());
    }
}
