using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Messaging.Decorators;
using CoachDili.Application.Tests.TestUtilities;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;

namespace CoachDili.Application.Tests.Abstractions.Messaging.Decorators;

public sealed class TransactionDecoratorTests
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;
    private readonly IAppDbContext _dbContext = Substitute.For<IAppDbContext>();

    [Fact]
    public async Task Handle_HandlerSucceeds_SavesChangesOnce()
    {
        var decorator = CreateDecorator(Result.Success());

        var result = await decorator.Handle(new TestCommand("Anna"), _ct);

        result.IsSuccess.ShouldBeTrue();
        await _dbContext.Received(1).SaveChangesAsync(_ct);
    }

    [Fact]
    public async Task Handle_HandlerFails_DoesNotSaveChanges()
    {
        var decorator = CreateDecorator(Result.Failure(TestErrors.Failed));

        var result = await decorator.Handle(new TestCommand("Anna"), _ct);

        result.Error.ShouldBe(TestErrors.Failed);
        await _dbContext.DidNotReceiveWithAnyArgs().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SaveThrowsConcurrencyException_ReturnsConcurrencyConflict()
    {
        _dbContext.SaveChangesAsync(_ct).ThrowsAsync(new DbUpdateConcurrencyException("Row version mismatch."));
        var decorator = CreateDecorator(Result.Success());

        var result = await decorator.Handle(new TestCommand("Anna"), _ct);

        result.Error.ShouldBe(CommonErrors.ConcurrencyConflict);
    }

    [Fact]
    public async Task Handle_SaveViolatesTheAppointmentOverlapConstraint_ReturnsOverlap()
    {
        _dbContext.SaveChangesAsync(_ct).ThrowsAsync(
            new ConstraintViolationException(AppointmentErrors.NoOverlapConstraint, new InvalidOperationException()));
        var decorator = CreateDecorator(Result.Success());

        var result = await decorator.Handle(new TestCommand("Anna"), _ct);

        result.Error.ShouldBe(AppointmentErrors.Overlap);
    }

    [Fact]
    public async Task Handle_SaveViolatesAnotherConstraint_Throws()
    {
        _dbContext.SaveChangesAsync(_ct).ThrowsAsync(new ConstraintViolationException("ex_other", new InvalidOperationException()));
        var decorator = CreateDecorator(Result.Success());

        await Should.ThrowAsync<ConstraintViolationException>(decorator.Handle(new TestCommand("Anna"), _ct));
    }

    [Fact]
    public async Task Handle_CommandWithResponseSucceeds_SavesAndReturnsValue()
    {
        var inner = Substitute.For<ICommandHandler<TestCommandWithResponse, int>>();
        inner.Handle(Arg.Any<TestCommandWithResponse>(), _ct).Returns(Result.Success(42));
        var decorator = new TransactionDecorator.CommandHandler<TestCommandWithResponse, int>(inner, _dbContext);

        var result = await decorator.Handle(new TestCommandWithResponse("Anna"), _ct);

        result.Value.ShouldBe(42);
        await _dbContext.Received(1).SaveChangesAsync(_ct);
    }

    [Fact]
    public async Task Handle_CommandWithResponseSaveConflict_ReturnsConcurrencyConflict()
    {
        _dbContext.SaveChangesAsync(_ct).ThrowsAsync(new DbUpdateConcurrencyException("Row version mismatch."));
        var inner = Substitute.For<ICommandHandler<TestCommandWithResponse, int>>();
        inner.Handle(Arg.Any<TestCommandWithResponse>(), _ct).Returns(Result.Success(42));
        var decorator = new TransactionDecorator.CommandHandler<TestCommandWithResponse, int>(inner, _dbContext);

        var result = await decorator.Handle(new TestCommandWithResponse("Anna"), _ct);

        result.Error.ShouldBe(CommonErrors.ConcurrencyConflict);
    }

    private TransactionDecorator.CommandHandler<TestCommand> CreateDecorator(Result handlerResult)
    {
        var inner = Substitute.For<ICommandHandler<TestCommand>>();
        inner.Handle(Arg.Any<TestCommand>(), _ct).Returns(handlerResult);
        return new TransactionDecorator.CommandHandler<TestCommand>(inner, _dbContext);
    }
}
