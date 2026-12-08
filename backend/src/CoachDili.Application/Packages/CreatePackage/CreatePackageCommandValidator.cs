using CoachDili.Domain.Packages;
using FluentValidation;

namespace CoachDili.Application.Packages.CreatePackage;

// Field rules (required, lengths, ranges) are checked by Package.Create.
internal sealed class CreatePackageCommandValidator : AbstractValidator<CreatePackageCommand>
{
    public CreatePackageCommandValidator()
    {
        RuleFor(c => c.Kind).IsInEnum().WithErrorCode(PackageErrors.KindInvalid);
    }
}
