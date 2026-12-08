using FluentValidation;

namespace CoachDili.Application.Orders.CreateOrder;

internal sealed class CreateOrderCommandValidator : AbstractValidator<CreateOrderCommand>
{
    public const string PackageRequired = "Orders.PackageRequired";

    public CreateOrderCommandValidator()
    {
        RuleFor(c => c.PackageId).NotEmpty().WithErrorCode(PackageRequired);
    }
}
