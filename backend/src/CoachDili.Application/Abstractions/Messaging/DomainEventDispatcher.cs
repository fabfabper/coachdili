using System.Collections.Concurrent;
using System.Reflection;
using CoachDili.Domain.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace CoachDili.Application.Abstractions.Messaging;

internal sealed class DomainEventDispatcher(IServiceProvider serviceProvider) : IDomainEventDispatcher
{
    private delegate Task DispatchFunc(IServiceProvider serviceProvider, IDomainEvent domainEvent, CancellationToken cancellationToken);

    private static readonly MethodInfo _dispatchTypedMethod =
        typeof(DomainEventDispatcher).GetMethod(nameof(DispatchTypedAsync), BindingFlags.NonPublic | BindingFlags.Static)!;

    private static readonly ConcurrentDictionary<Type, DispatchFunc> _dispatchers = new();

    public async Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken)
    {
        foreach (var domainEvent in domainEvents)
        {
            var dispatch = _dispatchers.GetOrAdd(
                domainEvent.GetType(),
                static eventType => _dispatchTypedMethod.MakeGenericMethod(eventType).CreateDelegate<DispatchFunc>());

            await dispatch(serviceProvider, domainEvent, cancellationToken);
        }
    }

    private static async Task DispatchTypedAsync<TEvent>(
        IServiceProvider serviceProvider,
        IDomainEvent domainEvent,
        CancellationToken cancellationToken)
        where TEvent : IDomainEvent
    {
        foreach (var handler in serviceProvider.GetServices<IDomainEventHandler<TEvent>>())
        {
            await handler.Handle((TEvent)domainEvent, cancellationToken);
        }
    }
}
