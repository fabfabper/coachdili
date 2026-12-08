using CoachDili.Domain.Scheduling;
using FluentValidation;

namespace CoachDili.Application.Scheduling.GetMySlots;

internal sealed class GetMySlotsQueryValidator : AbstractValidator<GetMySlotsQuery>
{
    public GetMySlotsQueryValidator()
    {
        this.ValidRange(q => q.From, q => q.To);
        RuleFor(q => q.ClientPackageId)
            .Must((query, clientPackageId) => clientPackageId.HasValue != query.PackageId.HasValue)
            .WithErrorCode(SlotErrors.ProductRequired);
    }
}
