namespace AutoService.Infrastructure.EfCore.Data;

/// <summary>
/// Receipt recorded in the same transaction as the generated order
/// </summary>
public sealed class ReceivedRepairOrder
{
    /// <summary>
    /// Broker message identifier used to recognize repeat deliveries.
    /// </summary>
    public Guid MessageId { get; init; }
}
