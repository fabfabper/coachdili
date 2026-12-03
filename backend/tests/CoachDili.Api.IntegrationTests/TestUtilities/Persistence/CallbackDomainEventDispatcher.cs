using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;

namespace CoachDili.Api.IntegrationTests.TestUtilities.Persistence;

internal sealed class CallbackDomainEventDispatcher : IDomainEventDispatcher
{
    public List<IDomainEvent> Dispatched { get; } = [];

    public Func<IReadOnlyList<IDomainEvent>, Task> OnDispatch { get; set; } = _ => Task.CompletedTask;

    public async Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken)
    {
        var events = domainEvents.ToList();
        Dispatched.AddRange(events);
        await OnDispatch(events);
    }
}
