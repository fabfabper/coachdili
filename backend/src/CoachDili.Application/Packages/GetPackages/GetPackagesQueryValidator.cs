using CoachDili.Domain.Packages;
using FluentValidation;

namespace CoachDili.Application.Packages.GetPackages;

internal sealed class GetPackagesQueryValidator : AbstractValidator<GetPackagesQuery>
{
    public GetPackagesQueryValidator()
    {
        RuleFor(q => q.Status).IsInEnum().WithErrorCode(PackageErrors.StatusInvalid);
    }
}
