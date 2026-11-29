using AutoService.Contracts.Dto;
using AutoService.Contracts.Messaging;
using Bogus;
using MassTransit;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AutoService.Generator;

/// <summary>
/// Generates repair orders from current reference data and sends them to RabbitMQ.
/// </summary>
internal sealed class RepairOrderGenerator(IBus bus, ILogger<RepairOrderGenerator> logger) : BackgroundService
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var faker = new Faker();
        var destination = new Uri($"queue:{RepairOrderQueue.Name}");
        var client = bus.CreateRequestClient<GetRepairOrderReferences>(destination);
        UpsertRepairOrderDto? pending = null;
        Guid messageId = default;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (pending is null)
                {
                    var response = await client.GetResponse<RepairOrderReferences>(new GetRepairOrderReferences(), stoppingToken);
                    pending = GenerateOrder(faker, response.Message);
                    messageId = Guid.NewGuid();
                }

                ISendEndpoint endpoint = await bus.GetSendEndpoint(destination);
                await endpoint.Send(pending, ctx => ctx.MessageId = messageId, stoppingToken);
                logger.LogInformation("Sent repair order {MessageId} for car {CarId}", messageId, pending.CarId);
                pending = null;
                await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Could not generate or send repair order, retrying in five seconds");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    /// <summary>
    /// Creates an order for an existing car and a qualified mechanic.
    /// </summary>
    private static UpsertRepairOrderDto GenerateOrder(Faker faker, RepairOrderReferences references)
    {
        if (references.Cars.Length == 0 || references.Assignments.Length == 0)
        {
            throw new InvalidOperationException("An order requires a car and a mechanic qualified for an available work type");
        }

        OrderCar car = faker.PickRandom(references.Cars);
        OrderAssignment assignment = faker.PickRandom(references.Assignments);
        DateTime admission = faker.Date.Recent(14);
        return new UpsertRepairOrderDto
        {
            ClientId = car.ClientId,
            CarId = car.CarId,
            MechanicIds = [assignment.MechanicId],
            WorkTypeIds = [assignment.WorkTypeId],
            AdmissionDate = admission,
            ReleaseDate = faker.Random.Bool() ? faker.Date.Between(admission, DateTime.Now) : null
        };
    }
}
