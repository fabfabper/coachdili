using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Abstractions;

namespace CoachDili.Application.Settings.GetPublicSettings;

internal sealed class GetPublicSettingsQueryHandler(ISettingsProvider settingsProvider)
    : IQueryHandler<GetPublicSettingsQuery, PublicSettingsDto>
{
    public async Task<Result<PublicSettingsDto>> Handle(GetPublicSettingsQuery query, CancellationToken cancellationToken)
    {
        var settings = await settingsProvider.GetAsync(cancellationToken);
        return new PublicSettingsDto(
            settings.Practice.Name,
            settings.Practice.DefaultLanguage,
            settings.Practice.TimeZone,
            settings.Practice.Currency,
            settings.Payments.OnlinePaymentsEnabled,
            settings.Scheduling.ClientSelfBookingEnabled,
            settings.Scheduling.CancellationDeadlineHours,
            settings.Payments.CheckoutTimeoutMinutes);
    }
}
