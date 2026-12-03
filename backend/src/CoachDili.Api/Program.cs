using CoachDili.Api.Endpoints;
using CoachDili.Application;
using CoachDili.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddApplication()
    .AddInfrastructure();

var app = builder.Build();

app.MapEndpointGroups();

app.Run();
