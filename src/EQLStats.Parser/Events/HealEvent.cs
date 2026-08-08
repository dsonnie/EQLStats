namespace EQLStats.Parser;

/// <summary>
/// Amount is nullable because some heal lines ("You mend your wounds and heal some damage.")
/// never log a numeric value at all.
/// </summary>
public sealed record HealEvent : LogEvent
{
    public required EntityRef Healer { get; init; }
    public required EntityRef Target { get; init; }
    public required int? Amount { get; init; }
    public required string? SpellName { get; init; }
}
