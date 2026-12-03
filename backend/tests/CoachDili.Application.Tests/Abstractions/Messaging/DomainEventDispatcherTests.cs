using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Tests.TestUtilities;
using CoachDili.Domain.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;

namespace CoachDili.Application.Tests.Abstractions.Messaging;

public sealed class DomainEventDispatcherTests
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task DispatchAsync_EventsWithHandlers_InvokesEveryHandlerForMatchingEventsInOrder()
    {
        var first = Substitute.For<IDomainEventHandler<TestEvent>>();
        var second = Substitute.For<IDomainEventHandler<TestEvent>>();
        var other = Substitute.For<IDomainEventHandler<OtherTestEvent>>();
        var dispatcher = CreateDispatcher(services => services
            .AddSingleton(first)
            .AddSingleton(second)
            .AddSingleton(other));

        await dispatcher.DispatchAsync([new TestEvent(1), new TestEvent(2)], _ct);

        Received.InOrder(() =>
        {
            first.Handle(new TestEvent(1), _ct);
            second.Handle(new TestEvent(1), _ct);
            first.Handle(new TestEvent(2), _ct);
            second.Handle(new TestEvent(2), _ct);
        });
        await other.DidNotReceiveWithAnyArgs().Handle(default!, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DispatchAsync_EventWithoutHandlers_DoesNothing()
    {
        var dispatcher = CreateDispatcher(_ => { });

        await Should.NotThrowAsync(() => dispatcher.DispatchAsync([new OtherTestEvent()], _ct));
    }

    private static IDomainEventDispatcher CreateDispatcher(Action<IServiceCollection> configure)
    {
        var services = new ServiceCollection();
        configure(services);
        services.AddApplication();
        return services.BuildServiceProvider().GetRequiredService<IDomainEventDispatcher>();
    }
}
