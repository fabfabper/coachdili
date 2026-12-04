using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Domain.Settings;

namespace CoachDili.Application.Settings;

internal sealed class PracticeSettingsChangedHandler(ISettingsProvider settingsProvider)
    : IDomainEventHandler<PracticeSettingsChanged>
{
    public Task Handle(PracticeSettingsChanged domainEvent, CancellationToken cancellationToken) =>
        settingsProvider.InvalidateAsync(cancellationToken);
}
