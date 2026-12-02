using System.Text.Json;
using Materials.Contracts;
using Materials.Infrastructure.Outbox;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Materials.IntegrationTests.Catalog;

[Collection("app")]
public class OutboxTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static ContentWithdrawn SampleEvent() => new(Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid(), "sen", Guid.NewGuid(), "pl");

    [Fact]
    public async Task AddOutbox_stores_type_name_and_web_json_payload_with_the_data_change()
    {
        var message = SampleEvent();

        await fixture.WithWriteModelAsync(async db =>
        {
            db.AddOutbox(message);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        var row = await fixture.WithWriteModelAsync(db => db.Set<OutboxMessage>().SingleAsync(TestContext.Current.CancellationToken));
        row.Type.Should().Be("ContentWithdrawn");
        row.CreatedAt.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
        row.CreatedAt.Offset.Should().Be(TimeSpan.Zero);
        row.SentAt.Should().BeNull();
        using var json = JsonDocument.Parse(row.Payload);
        json.RootElement.GetProperty("slug").GetString().Should().Be("sen");
        json.RootElement.GetProperty("eventId").GetGuid().Should().Be(message.EventId);
        JsonSerializer.Deserialize<ContentWithdrawn>(row.Payload, JsonSerializerOptions.Web).Should().Be(message);
    }

    [Fact]
    public async Task AddOutbox_takes_the_type_name_from_the_runtime_type()
    {
        object message = SampleEvent();

        await fixture.WithWriteModelAsync(async db =>
        {
            db.AddOutbox(message);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        var row = await fixture.WithWriteModelAsync(db => db.Set<OutboxMessage>().SingleAsync(TestContext.Current.CancellationToken));
        row.Type.Should().Be("ContentWithdrawn");
        EventTypeRegistry.Resolve(row.Type).Should().Be<ContentWithdrawn>();
        JsonSerializer.Deserialize(row.Payload, EventTypeRegistry.Resolve(row.Type), JsonSerializerOptions.Web).Should().Be(message);
    }

    [Fact]
    public async Task AddOutbox_does_not_save_by_itself()
    {
        await fixture.WithWriteModelAsync(db =>
        {
            db.AddOutbox(SampleEvent());
            return Task.CompletedTask;
        });

        var count = await fixture.WithWriteModelAsync(db => db.Set<OutboxMessage>().CountAsync(TestContext.Current.CancellationToken));
        count.Should().Be(0);
    }

    [Fact]
    public void Registry_resolves_every_contract_by_name()
    {
        EventTypeRegistry.Resolve("ContentPublished").Should().Be<ContentPublished>();
        EventTypeRegistry.Resolve("ContentWithdrawn").Should().Be<ContentWithdrawn>();
        EventTypeRegistry.Resolve("CoursePublished").Should().Be<CoursePublished>();
        EventTypeRegistry.Resolve("CourseWithdrawn").Should().Be<CourseWithdrawn>();
        EventTypeRegistry.Resolve("ContentOpened").Should().Be<ContentOpened>();
        EventTypeRegistry.Resolve("ContentCompleted").Should().Be<ContentCompleted>();
        EventTypeRegistry.Resolve("FavoriteAdded").Should().Be<FavoriteAdded>();
        EventTypeRegistry.Resolve("ContentRated").Should().Be<ContentRated>();
        EventTypeRegistry.Resolve("CourseEnrolled").Should().Be<CourseEnrolled>();
        EventTypeRegistry.Resolve("CourseCompleted").Should().Be<CourseCompleted>();
    }

    [Fact]
    public void Registry_rejects_unknown_names_with_a_clear_message()
    {
        var act = () => EventTypeRegistry.Resolve("NoSuchEvent");

        act.Should().Throw<InvalidOperationException>().WithMessage("*NoSuchEvent*");
    }
}
