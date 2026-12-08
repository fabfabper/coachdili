using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Identity;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Orders;
using CoachDili.Domain.Packages;
using CoachDili.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Scheduling.GetMySlots;

internal sealed class GetMySlotsQueryHandler(
    IAppDbContext db,
    ICurrentUser currentUser,
    ISettingsProvider settingsProvider,
    TimeProvider clock)
    : IQueryHandler<GetMySlotsQuery, IReadOnlyList<SlotDto>>
{
    public async Task<Result<IReadOnlyList<SlotDto>>> Handle(GetMySlotsQuery query, CancellationToken cancellationToken)
    {
        if (currentUser.ClientId is not { } rawClientId)
        {
            return ClientErrors.NotFound(Guid.Empty);
        }

        var settings = await settingsProvider.GetAsync(cancellationToken);
        if (!settings.Scheduling.ClientSelfBookingEnabled)
        {
            return AppointmentErrors.SelfBookingDisabled;
        }

        var clientId = ClientId.From(rawClientId);
        var client = await db.Clients.AsNoTracking().SingleOrDefaultAsync(c => c.Id == clientId, cancellationToken);
        if (client is null)
        {
            return ClientErrors.NotFound(rawClientId);
        }

        if (client.IsArchived)
        {
            return ClientErrors.Archived;
        }

        var product = query.ClientPackageId is { } clientPackageId
            ? await FromClientPackageAsync(clientId, clientPackageId, cancellationToken)
            : await FromSingleSessionAsync(query.PackageId!.Value, settings, cancellationToken);
        if (product.IsFailure)
        {
            return product.Error;
        }

        var now = clock.GetUtcNow();
        var (durationMinutes, isDateAllowed) = product.Value;
        var request = new SlotRequest(
            query.From!.Value,
            query.To!.Value,
            durationMinutes,
            settings.Scheduling.SlotGranularityMinutes,
            TimeSpan.FromMinutes(settings.Scheduling.BufferMinutes),
            EarliestStart: now.AddHours(settings.Scheduling.MinBookingLeadTimeHours),
            LatestStart: now.AddDays(settings.Scheduling.MaxBookingHorizonDays),
            isDateAllowed);

        var slots = await db.CalculateSlotsAsync(settings, request, now, cancellationToken);
        return Result.Success(slots);
    }

    /// <summary>Book with credit: the package's duration, on the days it is valid.</summary>
    private async Task<Result<(int DurationMinutes, Func<DateOnly, bool>? IsDateAllowed)>> FromClientPackageAsync(
        ClientId clientId,
        Guid rawId,
        CancellationToken cancellationToken)
    {
        var id = ClientPackageId.From(rawId);
        var clientPackage = await db.ClientPackages.AsNoTracking()
            .SingleOrDefaultAsync(p => p.Id == id && p.ClientId == clientId, cancellationToken);
        if (clientPackage is null)
        {
            return ClientPackageErrors.NotFound(rawId);
        }

        if (clientPackage.IsCancelled)
        {
            return ClientPackageErrors.Cancelled;
        }

        if (clientPackage.RemainingCredits < 1)
        {
            return ClientPackageErrors.NoCreditsLeft;
        }

        return (clientPackage.SessionDurationMinutes, clientPackage.IsValidOn);
    }

    /// <summary>Book &amp; pay: an active single session that is sold online.</summary>
    private async Task<Result<(int DurationMinutes, Func<DateOnly, bool>? IsDateAllowed)>> FromSingleSessionAsync(
        Guid rawId,
        PracticeSettingsDto settings,
        CancellationToken cancellationToken)
    {
        if (!settings.Payments.OnlinePaymentsEnabled)
        {
            return OrderErrors.OnlinePaymentsDisabled;
        }

        var id = PackageId.From(rawId);
        var package = await db.Packages.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (package is null)
        {
            return PackageErrors.NotFound(rawId);
        }

        if (package.Kind != PackageKind.SingleSession || !package.IsActive || !package.IsAvailableOnline)
        {
            return OrderErrors.ProductNotAvailable;
        }

        return (package.SessionDurationMinutes, null);
    }
}
