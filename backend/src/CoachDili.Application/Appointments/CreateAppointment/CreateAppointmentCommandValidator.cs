using CoachDili.Domain.Appointments;
using FluentValidation;

namespace CoachDili.Application.Appointments.CreateAppointment;

// Duration and location are checked by Appointment.Schedule.
internal sealed class CreateAppointmentCommandValidator : AbstractValidator<CreateAppointmentCommand>
{
    public const string PackageChoiceInvalid = "Appointments.PackageChoiceInvalid";

    public CreateAppointmentCommandValidator()
    {
        RuleFor(c => c.ClientPackageId)
            .Null()
            .When(c => c.WithoutPackage)
            .WithErrorCode(PackageChoiceInvalid);
    }
}
