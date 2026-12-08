using CoachDili.Application.Abstractions.Data;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Abstractions.Messaging.Decorators;

/// <summary>Persists changes of successful commands. Failed commands are never saved.</summary>
internal static class TransactionDecorator
{
    internal sealed class CommandHandler<TCommand>(ICommandHandler<TCommand> inner, IAppDbContext dbContext)
        : ICommandHandler<TCommand>
        where TCommand : ICommand
    {
        public async Task<Result> Handle(TCommand command, CancellationToken cancellationToken)
        {
            var result = await inner.Handle(command, cancellationToken);
            if (result.IsFailure)
            {
                return result;
            }

            var saveError = await SaveAsync(dbContext, cancellationToken);
            return saveError is null ? result : saveError;
        }
    }

    internal sealed class CommandHandler<TCommand, TResponse>(
        ICommandHandler<TCommand, TResponse> inner,
        IAppDbContext dbContext)
        : ICommandHandler<TCommand, TResponse>
        where TCommand : ICommand<TResponse>
    {
        public async Task<Result<TResponse>> Handle(TCommand command, CancellationToken cancellationToken)
        {
            var result = await inner.Handle(command, cancellationToken);
            if (result.IsFailure)
            {
                return result;
            }

            var saveError = await SaveAsync(dbContext, cancellationToken);
            return saveError is null ? result : saveError;
        }
    }

    private static async Task<Error?> SaveAsync(IAppDbContext dbContext, CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            return CommonErrors.ConcurrencyConflict;
        }
        catch (ConstraintViolationException exception) when (exception.ConstraintName == AppointmentErrors.NoOverlapConstraint)
        {
            return AppointmentErrors.Overlap;
        }
    }
}
