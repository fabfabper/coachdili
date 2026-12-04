using CoachDili.Api.Infrastructure;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Application.Abstractions.Settings;
using CoachDili.Application.Settings.GetPracticeSettings;
using CoachDili.Application.Settings.GetPublicSettings;
using CoachDili.Application.Settings.UpdatePracticeSettings;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CoachDili.Api.Endpoints;

internal sealed class SettingsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var trainer = app.MapGroup("/api/trainer/settings")
            .WithTags("Settings")
            .RequireAuthorization(Policies.Trainer);

        trainer.MapGet("/", async Task<Results<Ok<PracticeSettingsDetailsDto>, ProblemHttpResult>> (
                IQueryHandler<GetPracticeSettingsQuery, PracticeSettingsDetailsDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetPracticeSettingsQuery(), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .WithName("GetPracticeSettings");

        // Returns the saved settings with their new version, so the editor can keep saving.
        trainer.MapPut("/", async Task<Results<Ok<PracticeSettingsDetailsDto>, ProblemHttpResult>> (
                UpdatePracticeSettingsRequest request,
                ICommandHandler<UpdatePracticeSettingsCommand> handler,
                IQueryHandler<GetPracticeSettingsQuery, PracticeSettingsDetailsDto> query,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(request.ToCommand(), cancellationToken);
                if (result.IsFailure)
                {
                    return result.ToProblem();
                }

                var saved = await query.Handle(new GetPracticeSettingsQuery(), cancellationToken);
                return saved.IsSuccess ? TypedResults.Ok(saved.Value) : saved.ToProblem();
            })
            .WithName("UpdatePracticeSettings");

        app.MapGet("/api/public/settings", async Task<Results<Ok<PublicSettingsDto>, ProblemHttpResult>> (
                IQueryHandler<GetPublicSettingsQuery, PublicSettingsDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetPublicSettingsQuery(), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .WithName("GetPublicSettings")
            .WithTags("Settings")
            .AllowAnonymous();
    }
}

/// <param name="Version">The <c>version</c> from <c>GET /api/trainer/settings</c>.</param>
public sealed record UpdatePracticeSettingsRequest(
    uint Version,
    PracticeInfoDto Practice,
    SchedulingSettingsDto Scheduling,
    PaymentSettingsDto Payments,
    NotificationSettingsDto Notifications)
{
    public UpdatePracticeSettingsCommand ToCommand() => new(Version, Practice, Scheduling, Payments, Notifications);
}
