using System.Text.Json;
using CoachDili.Api.IntegrationTests.TestUtilities;
using CoachDili.Api.IntegrationTests.TestUtilities.Email;
using CoachDili.Infrastructure.Email;
using CoachDili.Infrastructure.Outbox;
using CoachDili.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Shouldly;

namespace CoachDili.Api.IntegrationTests.Email;

public sealed class OutboxProcessorTests(ApiFactory factory) : IntegrationTestBase(factory)
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
    private readonly FakeEmailTransport _transport = new();
    private readonly OutboxOptions _options = new() { RetryBaseDelay = TimeSpan.FromSeconds(30), MaxAttempts = 3, BatchSize = 20 };

    [Fact]
    public async Task ProcessOnce_DueEmail_SendsItOnceAndMarksItProcessed()
    {
        var id = await AddEmailAsync("anna@test.local");

        var first = await ProcessOnceAsync();
        var second = await ProcessOnceAsync();

        first.ShouldBe(1);
        second.ShouldBe(0);
        _transport.Sent.Single().To.ShouldBe("anna@test.local");
        var message = await GetAsync(id);
        message.ProcessedAt.ShouldBe(_clock.GetUtcNow());
        message.Attempts.ShouldBe(1);
    }

    [Fact]
    public async Task ProcessOnce_TransportFails_RetriesAfterTheBackoffDelay()
    {
        var id = await AddEmailAsync("anna@test.local");
        _transport.OnSend = _ => throw new InvalidOperationException("SMTP down");

        await ProcessOnceAsync();
        var failed = await GetAsync(id);
        _transport.OnSend = null;
        _clock.Advance(TimeSpan.FromSeconds(29));
        var beforeDue = await ProcessOnceAsync();
        _clock.Advance(TimeSpan.FromSeconds(1));
        var whenDue = await ProcessOnceAsync();

        failed.ProcessedAt.ShouldBeNull();
        failed.LastError.ShouldBe("InvalidOperationException: SMTP down");
        failed.NextAttemptAt.ShouldBe(_clock.Start + TimeSpan.FromSeconds(30));
        beforeDue.ShouldBe(0);
        whenDue.ShouldBe(1);
        var sent = await GetAsync(id);
        sent.ProcessedAt.ShouldNotBeNull();
        sent.Attempts.ShouldBe(2);
        sent.LastError.ShouldBeNull();
    }

    [Fact]
    public async Task ProcessOnce_MaxAttemptsReached_GivesUpAndKeepsTheMessage()
    {
        var id = await AddEmailAsync("anna@test.local");
        _transport.OnSend = _ => throw new InvalidOperationException("SMTP down");

        for (var attempt = 0; attempt < _options.MaxAttempts; attempt++)
        {
            (await ProcessOnceAsync()).ShouldBe(1);
            _clock.Advance(TimeSpan.FromDays(1));
        }

        (await ProcessOnceAsync()).ShouldBe(0);
        var message = await GetAsync(id);
        message.Attempts.ShouldBe(_options.MaxAttempts);
        message.ProcessedAt.ShouldBeNull();
    }

    [Fact]
    public async Task ProcessOnce_MessageBeingProcessed_IsNotClaimedByAnotherProcessor()
    {
        await AddEmailAsync("anna@test.local");
        var claimedConcurrently = -1;
        _transport.OnSend = async _ => claimedConcurrently = await ProcessOnceAsync(new FakeEmailTransport());

        await ProcessOnceAsync();

        claimedConcurrently.ShouldBe(0);
        _transport.Sent.Count.ShouldBe(1);
    }

    [Fact]
    public async Task ProcessOnce_MoreDueMessagesThanBatchSize_ClaimsOneBatchOldestFirst()
    {
        _options.BatchSize = 2;
        await AddEmailAsync("first@test.local");
        _clock.Advance(TimeSpan.FromSeconds(1));
        await AddEmailAsync("second@test.local");
        _clock.Advance(TimeSpan.FromSeconds(1));
        await AddEmailAsync("third@test.local");

        var claimed = await ProcessOnceAsync();

        claimed.ShouldBe(2);
        _transport.Sent.Select(e => e.To).ShouldBe(["first@test.local", "second@test.local"]);
    }

    [Theory]
    [InlineData(1, 30)]
    [InlineData(2, 60)]
    [InlineData(4, 240)]
    [InlineData(8, 3600)]
    [InlineData(50, 3600)]
    public void RetryDelay_DoublesPerAttemptUpToTheMaximum(int attempts, int expectedSeconds)
    {
        var options = new OutboxOptions { RetryBaseDelay = TimeSpan.FromSeconds(30), MaxRetryDelay = TimeSpan.FromHours(1) };

        OutboxProcessor.RetryDelay(attempts, options).ShouldBe(TimeSpan.FromSeconds(expectedSeconds));
    }

    private async Task<Guid> AddEmailAsync(string to)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var payload = new EmailPayload(to, "Subject", "<p>Html</p>", "Text");
        var message = OutboxMessage.Create(OutboxMessageTypes.Email, JsonSerializer.Serialize(payload), _clock.GetUtcNow());
        db.OutboxMessages.Add(message);
        await db.SaveChangesAsync(CancellationToken);
        return message.Id;
    }

    private async Task<int> ProcessOnceAsync(FakeEmailTransport? transport = null)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var processor = new OutboxProcessor(
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            transport ?? _transport,
            _clock,
            Options.Create(_options),
            NullLogger<OutboxProcessor>.Instance);
        return await processor.ProcessOnceAsync(CancellationToken);
    }

    private async Task<OutboxMessage> GetAsync(Guid id)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().OutboxMessages
            .AsNoTracking()
            .SingleAsync(m => m.Id == id, CancellationToken);
    }
}
