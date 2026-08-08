namespace EQLStats.Parser;

/// <summary>
/// Covers DoT ticks, procs, and other "non-melee damage" lines. Source is only populated when
/// it could be confidently resolved to an actor - e.g. "orc apprentice's flames" resolves to
/// "orc apprentice", "YOUR flames" resolves to Self - otherwise it's left null and only
/// SourceDescription (the raw text) is available.
/// </summary>
public sealed record NonMeleeDamageEvent : LogEvent
{
    public required EntityRef Target { get; init; }
    public required EntityRef? Source { get; init; }
    public required string SourceDescription { get; init; }
    public required int Amount { get; init; }
}
