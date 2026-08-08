namespace EQLStats.Parser;

/// <summary>
/// Direct spell damage and DoT ticks - e.g. "Tinlya hit a darkwater piranha for 3 points of
/// fire damage by Burst of Flame." or "A kobold runt has taken 2 damage from Flame Lick by
/// Tinlya." DamageType is only present in the former phrasing, hence nullable.
/// </summary>
public sealed record SpellDamageEvent : LogEvent
{
    public required EntityRef Attacker { get; init; }
    public required EntityRef Target { get; init; }
    public required int Amount { get; init; }
    public required string SpellName { get; init; }
    public required string? DamageType { get; init; }
}
