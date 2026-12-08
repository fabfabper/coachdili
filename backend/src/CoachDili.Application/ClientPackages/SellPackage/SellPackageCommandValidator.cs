using FluentValidation;

namespace CoachDili.Application.ClientPackages.SellPackage;

// Business rules (active product and client, price range) are checked by ClientPackage.SellByTrainer.
internal sealed class SellPackageCommandValidator : AbstractValidator<SellPackageCommand>
{
    public const string PackageRequired = "ClientPackages.PackageRequired";

    public SellPackageCommandValidator()
    {
        RuleFor(c => c.PackageId).NotEmpty().WithErrorCode(PackageRequired);
    }
}
