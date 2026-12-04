using System.Text.Json.Serialization;
using CoachDili.Api.Infrastructure;
using CoachDili.Application;
using CoachDili.Infrastructure;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddCoachDiliProblemDetails()
    .AddCoachDiliAuthentication()
    .AddCoachDiliAntiforgery()
    .AddCoachDiliRateLimiting()
    .AddEndpointGroups()
    .AddOpenApi()
    .ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrateDatabaseAsync();
}

await app.Services.SeedDatabaseAsync();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSpaAssets();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
}

app.MapEndpointGroups();
app.MapSpaFallback();

await app.RunAsync();
