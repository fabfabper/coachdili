using CoachDili.Application.Abstractions.Data;
using CoachDili.Application.Abstractions.Messaging;
using CoachDili.Domain.Abstractions;
using CoachDili.Domain.Appointments;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Application.Appointments.GetAppointmentById;

internal sealed class GetAppointmentByIdQueryHandler(IAppDbContext db) : IQueryHandler<GetAppointmentByIdQuery, AppointmentDto>
{
    public async Task<Result<AppointmentDto>> Handle(GetAppointmentByIdQuery query, CancellationToken cancellationToken)
    {
        var id = AppointmentId.From(query.AppointmentId);
        var appointment = await db.Appointments.AsNoTracking()
            .Where(a => a.Id == id)
            .ToDtos(db)
            .SingleOrDefaultAsync(cancellationToken);
        return appointment is null ? AppointmentErrors.NotFound(query.AppointmentId) : appointment;
    }
}
