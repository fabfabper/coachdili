using CoachDili.Api.Infrastructure;
using CoachDili.Application;
using CoachDili.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddApplication()
    .AddInfrastructure()
    .AddCoachDiliProblemDetails()
    .AddEndpointGroups();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapEndpointGroups();

app.Run();
