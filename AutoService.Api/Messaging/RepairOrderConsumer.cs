using System.ComponentModel.DataAnnotations;
using AutoService.Contracts.Dto;
using AutoService.Contracts.Interfaces;
using AutoService.Infrastructure.EfCore.Data;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;

namespace AutoService.Api.Messaging;

/// <summary>
/// Saves a generated order and its delivery receipt in one transaction.
/// </summary>
internal sealed class RepairOrderConsumer(IRepairOrderService orders, AutoServiceDbContext db) : IConsumer<UpsertRepairOrderDto>
{
    /// <inheritdoc />
    public async Task Consume(ConsumeContext<UpsertRepairOrderDto> context)
    {
        UpsertRepairOrderDto order = context.Message;
        Validator.ValidateObject(order, new ValidationContext(order), validateAllProperties: true);
        Guid messageId = context.MessageId ?? throw new ValidationException("A generated order requires a message ID");
        CancellationToken token = context.CancellationToken;

        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var receipt = new ReceivedRepairOrder { MessageId = messageId };
        db.Add(receipt);
        try
        {
            await db.SaveChangesAsync(token);
        }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlException { Number: 1062 })
        {
            db.Entry(receipt).State = EntityState.Detached;
            return;
        }

        if (await orders.CreateAsync(order) is null)
        {
            throw new ValidationException("Repair order references are no longer valid");
        }
        await transaction.CommitAsync(token);
    }
}
