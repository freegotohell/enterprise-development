namespace AutoService.Contracts.Messaging;

/// <summary>
/// Requests the current references available for the order
/// </summary>
public sealed record GetRepairOrderReferences;

/// <summary>
/// Car and the client who owns it
/// </summary>
/// <param name="CarId">Registered vehicle identifier.</param>
/// <param name="ClientId">Identifier of the vehicle owner.</param>
public sealed record OrderCar(int CarId, int ClientId);

/// <summary>
/// Work type and a mechanic qualified to perform it
/// </summary>
/// <param name="WorkTypeId">Identifier of the work to perform.</param>
/// <param name="MechanicId">Identifier of a qualified mechanic.</param>
public sealed record OrderAssignment(int WorkTypeId, int MechanicId);

/// <summary>
/// References the generator can use when composing orders
/// </summary>
/// <param name="Cars">Available vehicles paired with their owners.</param>
/// <param name="Assignments">Available work types paired with qualified mechanics.</param>
public sealed record RepairOrderReferences(OrderCar[] Cars, OrderAssignment[] Assignments);

/// <summary>
/// Destination for repair orders and their reference requests
/// </summary>
public static class RepairOrderQueue
{
    /// <summary>
    /// Queue consumed by the API
    /// </summary>
    public const string Name = "generated-repair-orders";
}
