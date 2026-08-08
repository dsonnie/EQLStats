namespace EQLStats.Parser;

public sealed record CastEvent : LogEvent
{
    public required EntityRef Caster { get; init; }
    public required string SpellName { get; init; }
}
