using FluentValidation;

namespace CoachDili.Application.Settings.UpdatePracticeSettings;

// Shape only; value ranges are business rules checked by the PracticeSettings value objects.
internal sealed class UpdatePracticeSettingsCommandValidator : AbstractValidator<UpdatePracticeSettingsCommand>
{
    public UpdatePracticeSettingsCommandValidator()
    {
        RuleFor(c => c.Practice).NotNull().WithErrorCode(SettingsValidationCodes.Required);
        RuleFor(c => c.Scheduling).NotNull().WithErrorCode(SettingsValidationCodes.Required);
        RuleFor(c => c.Payments).NotNull().WithErrorCode(SettingsValidationCodes.Required);
        RuleFor(c => c.Notifications).NotNull().WithErrorCode(SettingsValidationCodes.Required);
    }
}
