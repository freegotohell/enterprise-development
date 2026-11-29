using AutoService.Contracts.Messaging;
using AutoService.Domain.Shared.Mapping;
using AutoService.Infrastructure.EfCore.Data;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace AutoService.Api.Messaging;

/// <summary>
/// Returns car ownership and qualified mechanic assignments to the generator.
/// </summary>
internal sealed class RepairOrderReferencesConsumer(AutoServiceDbContext db) : IConsumer<GetRepairOrderReferences>
{
    /// <inheritdoc />
    public async Task Consume(ConsumeContext<GetRepairOrderReferences> context)
    {
        CancellationToken token = context.CancellationToken;
        var cars = await db.Cars.Select(car => new OrderCar(car.Id, car.ClientId)).ToArrayAsync(token);
        var mechanics = await db.Mechanics.Select(m => new { m.Id, m.Specialization }).ToListAsync(token);
        var works = await db.WorkTypes.Select(w => new { w.Id, w.Category }).ToListAsync(token);

        var assignments = from work in works
                          from mechanic in mechanics
                          where MechanicSpecializationMapping.Matches(mechanic.Specialization, work.Category)
                          select new OrderAssignment(work.Id, mechanic.Id);

        await context.RespondAsync(new RepairOrderReferences(cars, [.. assignments]));
    }
}
