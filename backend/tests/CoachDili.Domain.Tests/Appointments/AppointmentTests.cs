using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;
using CoachDili.Domain.Clients;
using CoachDili.Domain.Packages;
using CoachDili.Domain.Tests.TestUtilities;
using Shouldly;

namespace CoachDili.Domain.Tests.Appointments;

public sealed class AppointmentTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 4, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _start = _now.AddDays(3);
    private static readonly DateOnly _startDate = DateOnly.FromDateTime(_start.UtcDateTime);
    private static readonly TimeSpan _deadline = TimeSpan.FromHours(24);

    private readonly Client _client = new ClientBuilder().Build();

    [Fact]
    public void Schedule_WithPackage_ReservesACreditAndLinksThePackage()
    {
        var package = PackageOf(_client);

        var appointment = Schedule(package, AppointmentParty.Client).Value;

        appointment.Status.ShouldBe(AppointmentStatus.Scheduled);
        appointment.ClientId.ShouldBe(_client.Id);
        appointment.ClientPackageId.ShouldBe(package.Id);
        appointment.Start.ShouldBe(_start);
        appointment.End.ShouldBe(_start.AddMinutes(60));
        appointment.BookedBy.ShouldBe(AppointmentParty.Client);
        appointment.HoldExpiresAt.ShouldBeNull();
        package.UsedCredits.ShouldBe(1);
    }

    [Fact]
    public void Schedule_StoresUtcAndTrimmedLocation()
    {
        var local = new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.FromHours(1));

        var appointment = Appointment.Schedule(_client, local, 60, null, _startDate, AppointmentParty.Trainer, "  Studio ", _now).Value;

        appointment.Start.Offset.ShouldBe(TimeSpan.Zero);
        appointment.Start.ShouldBe(local);
        appointment.Location.ShouldBe("Studio");
    }

    [Fact]
    public void Schedule_ByTrainerWithoutPackage_IsNotCovered()
    {
        var appointment = Schedule(null, AppointmentParty.Trainer).Value;

        appointment.ClientPackageId.ShouldBeNull();
        appointment.Status.ShouldBe(AppointmentStatus.Scheduled);
    }

    [Fact]
    public void Schedule_ByClientWithoutPackage_Fails()
    {
        Schedule(null, AppointmentParty.Client).Error.ShouldBe(AppointmentErrors.PackageRequired);
    }

    [Fact]
    public void Schedule_ByTrainerInThePast_IsAllowedForBookkeeping()
    {
        var appointment = Appointment.Schedule(_client, _now.AddDays(-2), 60, null, _startDate, AppointmentParty.Trainer, null, _now);

        appointment.IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-60)]
    public void Schedule_ByClientNotInTheFuture_Fails(int minutesFromNow)
    {
        var result = Appointment.Schedule(
            _client, _now.AddMinutes(minutesFromNow), 60, PackageOf(_client), _startDate, AppointmentParty.Client, null, _now);

        result.Error.ShouldBe(AppointmentErrors.InPast);
    }

    [Fact]
    public void Schedule_ArchivedClient_Fails()
    {
        var archived = new ClientBuilder().Archived().Build();

        Appointment.Schedule(archived, _start, 60, null, _startDate, AppointmentParty.Trainer, null, _now)
            .Error.ShouldBe(ClientErrors.Archived);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(50)]
    [InlineData(255)]
    public void Schedule_InvalidDuration_Fails(int minutes)
    {
        var result = Appointment.Schedule(_client, _start, minutes, null, _startDate, AppointmentParty.Trainer, null, _now);

        Errors(result)["durationMinutes"].ShouldBe([AppointmentErrors.DurationInvalid]);
    }

    [Fact]
    public void Schedule_LocationTooLong_Fails()
    {
        var result = Appointment.Schedule(
            _client, _start, 60, null, _startDate, AppointmentParty.Trainer, new string('x', Appointment.LocationMaxLength + 1), _now);

        Errors(result)["location"].ShouldBe([AppointmentErrors.LocationTooLong]);
    }

    [Fact]
    public void Schedule_PackageOfAnotherClient_FailsWithoutUsingACredit()
    {
        var package = PackageOf(new ClientBuilder().WithEmail("other@example.com").Build());

        var result = Schedule(package, AppointmentParty.Trainer);

        result.Error.Code.ShouldBe("ClientPackages.NotFound");
        package.UsedCredits.ShouldBe(0);
    }

    [Fact]
    public void Schedule_PackageThatCannotCover_FailsWithThePackageReason()
    {
        var package = PackageOf(_client, durationMinutes: 90);

        Schedule(package, AppointmentParty.Trainer).Error.ShouldBe(ClientPackageErrors.DurationMismatch);
        package.UsedCredits.ShouldBe(0);
    }

    [Fact]
    public void HoldForPayment_HoldsTheSlotWithoutAPackage()
    {
        var appointment = Appointment.HoldForPayment(_client, _start, 60, _now, TimeSpan.FromMinutes(30)).Value;

        appointment.Status.ShouldBe(AppointmentStatus.PendingPayment);
        appointment.HoldExpiresAt.ShouldBe(_now.AddMinutes(30));
        appointment.ClientPackageId.ShouldBeNull();
        appointment.BookedBy.ShouldBe(AppointmentParty.Client);
    }

    [Fact]
    public void HoldForPayment_InThePast_Fails()
    {
        Appointment.HoldForPayment(_client, _now.AddMinutes(-1), 60, _now, TimeSpan.FromMinutes(30)).Error.ShouldBe(AppointmentErrors.InPast);
    }

    [Theory]
    [InlineData(29, true)]
    [InlineData(30, false)]
    [InlineData(31, false)]
    public void IsBlocking_HoldBlocksOnlyUntilItExpires(int minutesLater, bool expected)
    {
        var appointment = Appointment.HoldForPayment(_client, _start, 60, _now, TimeSpan.FromMinutes(30)).Value;

        appointment.IsBlocking(_now.AddMinutes(minutesLater)).ShouldBe(expected);
    }

    [Theory]
    [InlineData(AppointmentStatus.Scheduled, true)]
    [InlineData(AppointmentStatus.Cancelled, false)]
    [InlineData(AppointmentStatus.LateCancelled, false)]
    [InlineData(AppointmentStatus.Completed, false)]
    [InlineData(AppointmentStatus.NoShow, false)]
    [InlineData(AppointmentStatus.HoldExpired, false)]
    public void IsBlocking_OnlyScheduledAndActiveHolds(AppointmentStatus status, bool expected)
    {
        InStatus(status).IsBlocking(_now).ShouldBe(expected);
    }

    [Theory]
    [InlineData(AppointmentStatus.PendingPayment)]
    [InlineData(AppointmentStatus.HoldExpired)]
    public void ConfirmPayment_PendingOrLatePayment_SchedulesWithTheNewCredit(AppointmentStatus status)
    {
        var appointment = InStatus(status);
        var package = PackageOf(_client, sessions: 1);

        appointment.ConfirmPayment(package, _startDate).IsSuccess.ShouldBeTrue();

        appointment.Status.ShouldBe(AppointmentStatus.Scheduled);
        appointment.ClientPackageId.ShouldBe(package.Id);
        appointment.HoldExpiresAt.ShouldBeNull();
        package.RemainingCredits.ShouldBe(0);
    }

    [Theory]
    [InlineData(AppointmentStatus.Scheduled)]
    [InlineData(AppointmentStatus.Cancelled)]
    [InlineData(AppointmentStatus.Completed)]
    public void ConfirmPayment_OtherStatus_Fails(AppointmentStatus status)
    {
        var package = PackageOf(_client, sessions: 1);

        InStatus(status).ConfirmPayment(package, _startDate).Error.Code.ShouldBe("Appointments.InvalidStatusTransition");
        package.UsedCredits.ShouldBe(0);
    }

    [Fact]
    public void ExpireHold_Pending_FreesTheSlot()
    {
        var appointment = InStatus(AppointmentStatus.PendingPayment);

        appointment.ExpireHold().IsSuccess.ShouldBeTrue();

        appointment.Status.ShouldBe(AppointmentStatus.HoldExpired);
        appointment.IsBlocking(_now).ShouldBeFalse();
    }

    [Theory]
    [InlineData(AppointmentStatus.Scheduled)]
    [InlineData(AppointmentStatus.HoldExpired)]
    public void ExpireHold_NotPending_Fails(AppointmentStatus status)
    {
        InStatus(status).ExpireHold().Error.Code.ShouldBe("Appointments.InvalidStatusTransition");
    }

    [Fact]
    public void Cancel_ByClientBeforeTheDeadline_ReleasesTheCredit()
    {
        var package = PackageOf(_client);
        var appointment = Schedule(package, AppointmentParty.Client).Value;
        var justInTime = _start - _deadline;

        appointment.Cancel(AppointmentParty.Client, " Sick ", justInTime, _deadline, package).IsSuccess.ShouldBeTrue();

        appointment.Status.ShouldBe(AppointmentStatus.Cancelled);
        appointment.CancelledBy.ShouldBe(AppointmentParty.Client);
        appointment.CancelledAt.ShouldBe(justInTime);
        appointment.CancellationReason.ShouldBe("Sick");
        package.UsedCredits.ShouldBe(0);
    }

    [Fact]
    public void Cancel_ByClientAfterTheDeadline_SetsLateCancelledAndKeepsTheCreditUsed()
    {
        var package = PackageOf(_client);
        var appointment = Schedule(package, AppointmentParty.Client).Value;

        appointment.Cancel(AppointmentParty.Client, null, _start - _deadline + TimeSpan.FromMinutes(1), _deadline, package)
            .IsSuccess.ShouldBeTrue();

        appointment.Status.ShouldBe(AppointmentStatus.LateCancelled);
        package.UsedCredits.ShouldBe(1);
    }

    [Fact]
    public void Cancel_ByClientAfterTheStart_Fails()
    {
        var package = PackageOf(_client);
        var appointment = Schedule(package, AppointmentParty.Client).Value;

        appointment.Cancel(AppointmentParty.Client, null, _start, _deadline, package).Error.ShouldBe(AppointmentErrors.AlreadyStarted);
        appointment.Status.ShouldBe(AppointmentStatus.Scheduled);
    }

    [Fact]
    public void Cancel_ByTrainerAnyTime_ReleasesTheCredit()
    {
        var package = PackageOf(_client);
        var appointment = Schedule(package, AppointmentParty.Client).Value;

        appointment.Cancel(AppointmentParty.Trainer, null, _start.AddHours(2), _deadline, package).IsSuccess.ShouldBeTrue();

        appointment.Status.ShouldBe(AppointmentStatus.Cancelled);
        appointment.CancelledBy.ShouldBe(AppointmentParty.Trainer);
        package.UsedCredits.ShouldBe(0);
    }

    [Fact]
    public void Cancel_NotCovered_NeedsNoPackage()
    {
        var appointment = Schedule(null, AppointmentParty.Trainer).Value;

        appointment.Cancel(AppointmentParty.Trainer, null, _now, _deadline, null).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Cancel_ReasonTooLong_FailsWithoutReleasingTheCredit()
    {
        var package = PackageOf(_client);
        var appointment = Schedule(package, AppointmentParty.Client).Value;

        var result = appointment.Cancel(AppointmentParty.Trainer, new string('x', Appointment.ReasonMaxLength + 1), _now, _deadline, package);

        Errors(result)["reason"].ShouldBe([AppointmentErrors.ReasonTooLong]);
        (appointment.Status, package.UsedCredits).ShouldBe((AppointmentStatus.Scheduled, 1));
    }

    [Fact]
    public void Cancel_WithoutTheLinkedPackage_Throws()
    {
        var package = PackageOf(_client);
        var appointment = Schedule(package, AppointmentParty.Client).Value;

        Should.Throw<ArgumentException>(() => appointment.Cancel(AppointmentParty.Trainer, null, _now, _deadline, null));
    }

    [Theory]
    [InlineData(AppointmentStatus.PendingPayment)]
    [InlineData(AppointmentStatus.Cancelled)]
    [InlineData(AppointmentStatus.LateCancelled)]
    [InlineData(AppointmentStatus.Completed)]
    [InlineData(AppointmentStatus.NoShow)]
    [InlineData(AppointmentStatus.HoldExpired)]
    public void CancelAndCancelLate_NotScheduled_Fail(AppointmentStatus status)
    {
        var appointment = InStatus(status);

        appointment.Cancel(AppointmentParty.Trainer, null, _now, _deadline, null).Error.Code.ShouldBe("Appointments.InvalidStatusTransition");
        appointment.CancelLate(null, _now).Error.Code.ShouldBe("Appointments.InvalidStatusTransition");
    }

    [Fact]
    public void CancelLate_ByTrainer_KeepsTheCreditUsed()
    {
        var package = PackageOf(_client);
        var appointment = Schedule(package, AppointmentParty.Client).Value;

        appointment.CancelLate("Called 1 h before", _now).IsSuccess.ShouldBeTrue();

        appointment.Status.ShouldBe(AppointmentStatus.LateCancelled);
        appointment.CancelledBy.ShouldBe(AppointmentParty.Trainer);
        package.UsedCredits.ShouldBe(1);
    }

    [Fact]
    public void Reschedule_Scheduled_MovesTheAppointmentKeepingItsDuration()
    {
        var package = PackageOf(_client);
        var appointment = Schedule(package, AppointmentParty.Client).Value;
        var newStart = _start.AddDays(2).AddHours(3);

        appointment.Reschedule(newStart, _startDate.AddDays(2), package).IsSuccess.ShouldBeTrue();

        (appointment.Start, appointment.End).ShouldBe((newStart, newStart.AddMinutes(60)));
        package.UsedCredits.ShouldBe(1);
    }

    [Fact]
    public void Reschedule_PackageNotValidOnTheNewDate_Fails()
    {
        var package = PackageOf(_client);
        var appointment = Schedule(package, AppointmentParty.Client).Value;

        appointment.Reschedule(_start.AddYears(1), _startDate.AddYears(1), package).Error.ShouldBe(ClientPackageErrors.NotValidOnDate);
        appointment.Start.ShouldBe(_start);
    }

    [Theory]
    [InlineData(AppointmentStatus.PendingPayment)]
    [InlineData(AppointmentStatus.Cancelled)]
    [InlineData(AppointmentStatus.Completed)]
    public void Reschedule_NotScheduled_Fails(AppointmentStatus status)
    {
        InStatus(status).Reschedule(_start.AddDays(1), _startDate.AddDays(1), null).Error.ShouldBe(AppointmentErrors.NotScheduled);
    }

    [Fact]
    public void CompleteAndNoShow_AfterTheStart_SetTheStatusAndCanBeCorrected()
    {
        var appointment = Schedule(null, AppointmentParty.Trainer).Value;

        appointment.Complete(_start).IsSuccess.ShouldBeTrue();
        appointment.Status.ShouldBe(AppointmentStatus.Completed);

        appointment.MarkNoShow(_start.AddHours(1)).IsSuccess.ShouldBeTrue();
        appointment.Status.ShouldBe(AppointmentStatus.NoShow);

        appointment.Complete(_start.AddHours(2)).IsSuccess.ShouldBeTrue();
        appointment.Status.ShouldBe(AppointmentStatus.Completed);
    }

    [Fact]
    public void CompleteAndNoShow_BeforeTheStart_Fail()
    {
        var appointment = Schedule(null, AppointmentParty.Trainer).Value;

        appointment.Complete(_start.AddTicks(-1)).Error.ShouldBe(AppointmentErrors.NotStartedYet);
        appointment.MarkNoShow(_now).Error.ShouldBe(AppointmentErrors.NotStartedYet);
    }

    [Theory]
    [InlineData(AppointmentStatus.PendingPayment)]
    [InlineData(AppointmentStatus.Cancelled)]
    [InlineData(AppointmentStatus.LateCancelled)]
    [InlineData(AppointmentStatus.HoldExpired)]
    public void CompleteAndNoShow_FromOtherStatus_Fail(AppointmentStatus status)
    {
        var appointment = InStatus(status);

        appointment.Complete(_start.AddDays(1)).Error.Code.ShouldBe("Appointments.InvalidStatusTransition");
        appointment.MarkNoShow(_start.AddDays(1)).Error.Code.ShouldBe("Appointments.InvalidStatusTransition");
    }

    private Result<Appointment> Schedule(ClientPackage? package, AppointmentParty bookedBy) =>
        Appointment.Schedule(_client, _start, 60, package, _startDate, bookedBy, null, _now);

    private static ClientPackage PackageOf(Client client, int sessions = 10, int durationMinutes = 60)
    {
        var product = sessions == 1
            ? new PackageBuilder().SingleSession().WithDuration(durationMinutes).Build()
            : new PackageBuilder().WithSessions(sessions).WithDuration(durationMinutes).Build();

        return ClientPackage.SellByTrainer(client, product, null, ClientBuilder.Today, _now, ClientBuilder.Today).Value;
    }

    private Appointment InStatus(AppointmentStatus status)
    {
        if (status is AppointmentStatus.PendingPayment or AppointmentStatus.HoldExpired)
        {
            var hold = Appointment.HoldForPayment(_client, _start, 60, _now, TimeSpan.FromMinutes(30)).Value;
            if (status == AppointmentStatus.HoldExpired)
            {
                hold.ExpireHold().IsSuccess.ShouldBeTrue();
            }

            return hold;
        }

        var appointment = Schedule(null, AppointmentParty.Trainer).Value;
        var transition = status switch
        {
            AppointmentStatus.Scheduled => Result.Success(),
            AppointmentStatus.Cancelled => appointment.Cancel(AppointmentParty.Trainer, null, _now, _deadline, null),
            AppointmentStatus.LateCancelled => appointment.CancelLate(null, _now),
            AppointmentStatus.Completed => appointment.Complete(_start),
            AppointmentStatus.NoShow => appointment.MarkNoShow(_start),
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };
        transition.IsSuccess.ShouldBeTrue();
        return appointment;
    }

    private static IReadOnlyDictionary<string, string[]> Errors(Result result) =>
        result.Error.ShouldBeOfType<ValidationError>().Errors;
}
