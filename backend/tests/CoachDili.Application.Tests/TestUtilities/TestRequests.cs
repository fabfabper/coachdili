using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using FluentValidation;

namespace CoachDili.Application.Tests.TestUtilities;

public sealed record TestCommand(string Name, TestAddress? Address = null) : ICommand;

public sealed record TestCommandWithResponse(string Name) : ICommand<int>;

public sealed record TestQuery(string Name) : IQuery<string>;

public sealed record TestAddress(string StreetName);

public sealed record TestEvent(int Number) : IDomainEvent;

public sealed record OtherTestEvent : IDomainEvent;

public static class TestErrors
{
    public static readonly Error Failed = Error.Problem("Test.Failed", "Handler failed.");
}

public sealed class TestCommandValidator : AbstractValidator<TestCommand>
{
    public TestCommandValidator()
    {
        RuleFor(c => c.Name).NotEmpty().WithErrorCode("Test.NameRequired");
        RuleFor(c => c.Name).MaximumLength(5).WithErrorCode("Test.NameTooLong");
        RuleFor(c => c.Address!.StreetName).NotEmpty().WithErrorCode("Test.StreetRequired").When(c => c.Address is not null);
    }
}

public sealed class TestCommandWithResponseValidator : AbstractValidator<TestCommandWithResponse>
{
    public TestCommandWithResponseValidator()
    {
        RuleFor(c => c.Name).NotEmpty().WithErrorCode("Test.NameRequired");
    }
}

public sealed class TestQueryValidator : AbstractValidator<TestQuery>
{
    public TestQueryValidator()
    {
        RuleFor(q => q.Name).NotEmpty().WithErrorCode("Test.NameRequired");
    }
}
