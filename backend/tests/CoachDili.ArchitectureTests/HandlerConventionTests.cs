using CoachDili.Application;
using CoachDili.Application.Abstractions.Messaging;
using NetArchTest.Rules;
using Shouldly;

namespace CoachDili.ArchitectureTests;

public sealed class HandlerConventionTests
{
    [Fact]
    public void Handlers_AreInternalAndSealed()
    {
        var handlers = Types.InAssembly(typeof(DependencyInjection).Assembly)
            .That()
            .ImplementInterface(typeof(ICommandHandler<>))
            .Or()
            .ImplementInterface(typeof(ICommandHandler<,>))
            .Or()
            .ImplementInterface(typeof(IQueryHandler<,>))
            .Or()
            .ImplementInterface(typeof(IDomainEventHandler<>));

        handlers.GetTypes().ShouldNotBeEmpty("the rule must match at least the decorators, otherwise it checks nothing");

        var result = handlers.Should().NotBePublic().And().BeSealed().GetResult();

        result.IsSuccessful.ShouldBeTrue(
            "Handlers must be internal sealed. Offending types: " +
            string.Join(", ", result.FailingTypes?.Select(t => t.FullName) ?? []));
    }
}
