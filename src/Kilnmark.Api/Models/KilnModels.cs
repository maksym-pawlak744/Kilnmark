namespace Kilnmark.Api.Models;

public enum KilnSize
{
    Test,
    Medium,
    Large
}

public enum KilnFuel
{
    Electric,
    Gas,
    Wood
}

public enum KilnStatus
{
    Idle,
    Queued,
    Firing,
    Cooling,
    Maintenance
}

public enum FiringStatus
{
    Queued,
    Loading,
    Firing,
    Cooling,
    Ready,
    Cancelled
}

public sealed record Kiln(
    Guid Id,
    string Code,
    string StudioRoom,
    KilnSize Size,
    KilnFuel Fuel,
    int MaxCone,
    int ShelfCapacity,
    KilnStatus Status,
    string? Notes,
    DateTimeOffset CreatedAt);

public sealed record Firing(
    Guid Id,
    Guid KilnId,
    string Title,
    string PotterName,
    int Cone,
    int ShelfCount,
    DateOnly ScheduledOn,
    FiringStatus Status,
    string? GlazeNotes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record CreateKilnRequest(
    string Code,
    string StudioRoom,
    KilnSize Size,
    KilnFuel Fuel,
    int MaxCone,
    int ShelfCapacity,
    string? Notes);

public sealed record UpdateKilnRequest(
    string? Code,
    string? StudioRoom,
    KilnSize? Size,
    KilnFuel? Fuel,
    int? MaxCone,
    int? ShelfCapacity,
    KilnStatus? Status,
    string? Notes);

public sealed record CreateFiringRequest(
    string Title,
    string PotterName,
    int Cone,
    int ShelfCount,
    DateOnly ScheduledOn,
    string? GlazeNotes);

public sealed record UpdateFiringRequest(
    string? Title,
    string? PotterName,
    int? Cone,
    int? ShelfCount,
    DateOnly? ScheduledOn,
    FiringStatus? Status,
    string? GlazeNotes);

public sealed record KilnListResponse(
    IReadOnlyList<Kiln> Items,
    int Total,
    int Limit,
    int Offset);

public sealed record FiringListResponse(
    IReadOnlyList<Firing> Items,
    int Total);
