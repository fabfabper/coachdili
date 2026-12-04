using CoachDili.Application.Abstractions.Messaging;

namespace CoachDili.Application.Clients.GetClientById;

public sealed record GetClientByIdQuery(Guid ClientId) : IQuery<ClientDetailsDto>;
