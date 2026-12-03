using CoachDili.Api.Infrastructure;
using CoachDili.Application;
using CoachDili.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddCoachDiliProblemDetails()
    .AddEndpointGroups();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrateDatabaseAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapEndpointGroups();

await app.RunAsync();
