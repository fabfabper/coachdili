using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Api.IntegrationTests.TestUtilities.Persistence;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Infrastructure.Persistence;
using CoachDili.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using NSubstitute;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Persistence;

/// <summary>Save pipeline of <see cref="AppDbContext"/> against a dedicated database with a test aggregate.</summary>
public sealed class SaveChangesBehaviorTests(ApiFactory factory) : IAsyncLifetime
{
    private static readonly DateTimeOffset _start = new(2026, 3, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly string _connectionString =
        new NpgsqlConnectionStringBuilder(factory.ConnectionString) { Database = "coachdili_save_changes_tests" }.ConnectionString;

    private readonly FakeTimeProvider _clock = new(_start);
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly CallbackDomainEventDispatcher _dispatcher = new();
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = CreateContext();
        await db.Database.EnsureDeletedAsync(_ct);
        await db.Database.EnsureCreatedAsync(_ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task SaveChanges_StronglyTypedIds_AreStoredAsUuidAndRoundTrip()
    {
        var parent = TestAggregate.CreateWithoutEvents("Parent");
        var child = TestAggregate.Create("Child", parent.Id);
        await using (var db = CreateContext())
        {
            db.TestAggregates.AddRange(parent, child);
            await db.SaveChangesAsync(_ct);
        }

        await using var verify = CreateContext();
        var loaded = await verify.TestAggregates.SingleAsync(a => a.Id == child.Id, _ct);
        loaded.ParentId.ShouldBe(parent.Id);
        var columnTypes = await verify.Database
            .SqlQueryRaw<string>("SELECT data_type AS \"Value\" FROM information_schema.columns WHERE table_name = 'test_aggregates' AND column_name IN ('id', 'parent_id')")
            .ToListAsync(_ct);
        columnTypes.ShouldBe(["uuid", "uuid"]);
    }

    [Fact]
    public async Task SaveChanges_AddedAuditableEntity_SetsCreatedFields()
    {
        var userId = Guid.CreateVersion7();
        _currentUser.UserId.Returns(userId);
        var aggregate = TestAggregate.CreateWithoutEvents("Anna");

        await using (var db = CreateContext())
        {
            db.TestAggregates.Add(aggregate);
            await db.SaveChangesAsync(_ct);
        }

        var loaded = await LoadAsync(aggregate.Id);
        loaded.CreatedAt.ShouldBe(_start);
        loaded.CreatedBy.ShouldBe(userId);
        loaded.ModifiedAt.ShouldBeNull();
        loaded.ModifiedBy.ShouldBeNull();
    }

    [Fact]
    public async Task SaveChanges_ModifiedAuditableEntity_SetsModifiedFieldsAndKeepsCreatedFields()
    {
        var creator = Guid.CreateVersion7();
        var editor = Guid.CreateVersion7();
        var aggregate = TestAggregate.CreateWithoutEvents("Anna");
        _currentUser.UserId.Returns(creator);
        await using (var db = CreateContext())
        {
            db.TestAggregates.Add(aggregate);
            await db.SaveChangesAsync(_ct);
        }

        _clock.Advance(TimeSpan.FromHours(2));
        _currentUser.UserId.Returns(editor);
        await using (var db = CreateContext())
        {
            var tracked = await db.TestAggregates.SingleAsync(a => a.Id == aggregate.Id, _ct);
            tracked.Rename("Anna Muster");
            await db.SaveChangesAsync(_ct);
        }

        var loaded = await LoadAsync(aggregate.Id);
        loaded.CreatedAt.ShouldBe(_start);
        loaded.CreatedBy.ShouldBe(creator);
        loaded.ModifiedAt.ShouldBe(_start.AddHours(2));
        loaded.ModifiedBy.ShouldBe(editor);
    }

    [Fact]
    public async Task SaveChanges_AggregateWithDomainEvent_DispatchesAfterSavingAndClearsEvents()
    {
        var aggregate = TestAggregate.Create("Anna");
        await using var db = CreateContext();
        EntityState? stateWhenDispatched = null;
        _dispatcher.OnDispatch = _ =>
        {
            stateWhenDispatched = db.Entry(aggregate).State;
            return Task.CompletedTask;
        };

        db.TestAggregates.Add(aggregate);
        await db.SaveChangesAsync(_ct);

        _dispatcher.Dispatched.ShouldBe([new TestAggregateCreated(aggregate.Id)]);
        stateWhenDispatched.ShouldBe(EntityState.Unchanged);
        aggregate.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public async Task SaveChanges_HandlerAddsEntities_PersistsThemInTheSameSave()
    {
        await using (var db = CreateContext())
        {
            _dispatcher.OnDispatch = _ =>
            {
                db.TestAggregates.Add(TestAggregate.CreateWithoutEvents("Added by handler"));
                return Task.CompletedTask;
            };
            db.TestAggregates.Add(TestAggregate.Create("Anna"));

            await db.SaveChangesAsync(_ct);
        }

        await using var verify = CreateContext();
        (await verify.TestAggregates.Select(a => a.Name).ToListAsync(_ct)).ShouldBe(["Anna", "Added by handler"], ignoreOrder: true);
    }

    [Fact]
    public async Task SaveChanges_HandlerThrows_RollsBackEverything()
    {
        await using (var db = CreateContext())
        {
            _dispatcher.OnDispatch = _ => throw new InvalidOperationException("Handler failed.");
            db.TestAggregates.Add(TestAggregate.Create("Anna"));

            await Should.ThrowAsync<InvalidOperationException>(() => db.SaveChangesAsync(_ct));
        }

        await using var verify = CreateContext();
        (await verify.TestAggregates.CountAsync(_ct)).ShouldBe(0);
    }

    [Fact]
    public async Task SaveChanges_HandlersKeepRaisingEvents_ThrowsAndRollsBack()
    {
        await using (var db = CreateContext())
        {
            _dispatcher.OnDispatch = _ =>
            {
                db.TestAggregates.Add(TestAggregate.Create("Again"));
                return Task.CompletedTask;
            };
            db.TestAggregates.Add(TestAggregate.Create("Anna"));

            var exception = await Should.ThrowAsync<InvalidOperationException>(() => db.SaveChangesAsync(_ct));
            exception.Message.ShouldContain("rounds");
        }

        await using var verify = CreateContext();
        (await verify.TestAggregates.CountAsync(_ct)).ShouldBe(0);
    }

    private async Task<TestAggregate> LoadAsync(TestAggregateId id)
    {
        await using var db = CreateContext();
        return await db.TestAggregates.AsNoTracking().SingleAsync(a => a.Id == id, _ct);
    }

    private TestAppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<TestAppDbContext>();
        options.UseCoachDiliNpgsql(_connectionString).AddInterceptors(new AuditingInterceptor(_clock, _currentUser));

        return new TestAppDbContext(options.Options, _dispatcher);
    }
}
