using CoachDili.Domain.Appointments;
using CoachDili.Domain.Tests.TestUtilities;
using Shouldly;

namespace CoachDili.Domain.Tests.Appointments;

public sealed class AppointmentConflictsTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 4, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _existingStart = _now.AddDays(2);
    private static readonly TimeSpan _buffer = TimeSpan.FromMinutes(15);

    // The existing appointment runs 10:00–11:00 (relative: 0–60 minutes).
    [Theory]
    [InlineData(0, 60, "Appointments.Overlap")]
    [InlineData(30, 90, "Appointments.Overlap")]
    [InlineData(-30, 30, "Appointments.Overlap")]
    [InlineData(-60, 120, "Appointments.Overlap")]
    [InlineData(60, 120, "Appointments.BufferConflict")]
    [InlineData(70, 130, "Appointments.BufferConflict")]
    [InlineData(-70, -10, "Appointments.BufferConflict")]
    [InlineData(75, 135, null)]
    [InlineData(-75, -15, null)]
    public void Check_AgainstAScheduledAppointment(int startMinutes, int endMinutes, string? expectedCode)
    {
        var existing = Scheduled();

        var result = AppointmentConflicts.Check(
            [existing], _existingStart.AddMinutes(startMinutes), _existingStart.AddMinutes(endMinutes), _buffer, _now);

        (result.IsSuccess ? null : result.Error.Code).ShouldBe(expectedCode);
    }

    [Fact]
    public void Check_ZeroBuffer_AllowsBackToBackAppointments()
    {
        var result = AppointmentConflicts.Check([Scheduled()], _existingStart.AddMinutes(60), _existingStart.AddMinutes(120), TimeSpan.Zero, _now);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Check_ActiveHold_Blocks()
    {
        var hold = Appointment.HoldForPayment(new ClientBuilder().Build(), _existingStart, 60, _now, TimeSpan.FromMinutes(30)).Value;

        AppointmentConflicts.Check([hold], _existingStart, _existingStart.AddMinutes(60), _buffer, _now)
            .Error.ShouldBe(AppointmentErrors.Overlap);
    }

    [Fact]
    public void Check_ExpiredHoldOrCancelledAppointment_DoesNotBlock()
    {
        var hold = Appointment.HoldForPayment(new ClientBuilder().Build(), _existingStart, 60, _now, TimeSpan.FromMinutes(30)).Value;
        var cancelled = Scheduled();
        cancelled.Cancel(AppointmentParty.Trainer, null, _now, TimeSpan.Zero, null);

        var result = AppointmentConflicts.Check(
            [hold, cancelled], _existingStart, _existingStart.AddMinutes(60), _buffer, _now.AddMinutes(30));

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Check_IgnoresTheAppointmentItself()
    {
        var existing = Scheduled();

        var result = AppointmentConflicts.Check(
            [existing], _existingStart.AddMinutes(30), _existingStart.AddMinutes(90), _buffer, _now, ignore: existing.Id);

        result.IsSuccess.ShouldBeTrue();
    }

    private static Appointment Scheduled() =>
        Appointment.Schedule(
            new ClientBuilder().Build(),
            _existingStart,
            60,
            null,
            DateOnly.FromDateTime(_existingStart.UtcDateTime),
            AppointmentParty.Trainer,
            null,
            _now).Value;
}
