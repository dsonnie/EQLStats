namespace EQLStats.Parser;

public sealed record MeleeHitEvent : LogEvent
{
    public required EntityRef Attacker { get; init; }
    public required EntityRef Target { get; init; }
    public required string Verb { get; init; }
    public required HitType HitType { get; init; }
    public required int Amount { get; init; }
    public required bool IsCritical { get; init; }
}
