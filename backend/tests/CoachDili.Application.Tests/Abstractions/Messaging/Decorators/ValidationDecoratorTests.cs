using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Messaging.Decorators;
using CoachDili.Application.Tests.TestUtilities;
using CoachDili.Domain.Abstractions;
using FluentValidation;
using NSubstitute;
using Shouldly;

namespace CoachDili.Application.Tests.Abstractions.Messaging.Decorators;

public sealed class ValidationDecoratorTests
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Handle_InvalidCommand_ReturnsValidationErrorWithoutCallingHandler()
    {
        var inner = Substitute.For<ICommandHandler<TestCommand>>();
        var decorator = new ValidationDecorator.CommandHandler<TestCommand>(inner, [new TestCommandValidator()]);

        var result = await decorator.Handle(new TestCommand(""), _ct);

        var error = result.Error.ShouldBeOfType<ValidationError>();
        error.Type.ShouldBe(ErrorType.Validation);
        error.Errors["name"].ShouldBe(["Test.NameRequired"]);
        await inner.DidNotReceiveWithAnyArgs().Handle(default!, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ValidCommand_ReturnsHandlerResult()
    {
        var inner = Substitute.For<ICommandHandler<TestCommand>>();
        inner.Handle(Arg.Any<TestCommand>(), _ct).Returns(Result.Failure(TestErrors.Failed));
        var decorator = new ValidationDecorator.CommandHandler<TestCommand>(inner, [new TestCommandValidator()]);

        var result = await decorator.Handle(new TestCommand("Anna"), _ct);

        result.Error.ShouldBe(TestErrors.Failed);
    }

    [Fact]
    public async Task Handle_NoValidators_CallsHandler()
    {
        var inner = Substitute.For<ICommandHandler<TestCommand>>();
        inner.Handle(Arg.Any<TestCommand>(), _ct).Returns(Result.Success());
        var decorator = new ValidationDecorator.CommandHandler<TestCommand>(inner, []);

        var result = await decorator.Handle(new TestCommand(""), _ct);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Handle_FailuresFromSeveralValidators_GroupsCodesByCamelCasePropertyPath()
    {
        var inner = Substitute.For<ICommandHandler<TestCommand>>();
        IValidator<TestCommand>[] validators = [new TestCommandValidator(), new TestCommandValidator()];
        var decorator = new ValidationDecorator.CommandHandler<TestCommand>(inner, validators);

        var result = await decorator.Handle(new TestCommand("TooLongName", new TestAddress("")), _ct);

        var error = result.Error.ShouldBeOfType<ValidationError>();
        error.Errors.Keys.ShouldBe(["name", "address.streetName"], ignoreOrder: true);
        error.Errors["name"].ShouldBe(["Test.NameTooLong"]);
        error.Errors["address.streetName"].ShouldBe(["Test.StreetRequired"]);
    }

    [Fact]
    public async Task Handle_InvalidCommandWithResponse_ReturnsValidationError()
    {
        var inner = Substitute.For<ICommandHandler<TestCommandWithResponse, int>>();
        var decorator = new ValidationDecorator.CommandHandler<TestCommandWithResponse, int>(
            inner, [new TestCommandWithResponseValidator()]);

        var result = await decorator.Handle(new TestCommandWithResponse(""), _ct);

        result.Error.ShouldBeOfType<ValidationError>();
        await inner.DidNotReceiveWithAnyArgs().Handle(default!, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_InvalidQuery_ReturnsValidationError()
    {
        var inner = Substitute.For<IQueryHandler<TestQuery, string>>();
        var decorator = new ValidationDecorator.QueryHandler<TestQuery, string>(inner, [new TestQueryValidator()]);

        var result = await decorator.Handle(new TestQuery(""), _ct);

        result.Error.ShouldBeOfType<ValidationError>();
        await inner.DidNotReceiveWithAnyArgs().Handle(default!, Arg.Any<CancellationToken>());
    }
}
