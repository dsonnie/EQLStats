namespace EQLStats.Parser;

public sealed record MeleeMissEvent : LogEvent
{
    public required EntityRef Attacker { get; init; }
    public required EntityRef Target { get; init; }
    public required string Verb { get; init; }
    public required HitType HitType { get; init; }
    public required string AvoidText { get; init; }
    public required AvoidType AvoidType { get; init; }
}
