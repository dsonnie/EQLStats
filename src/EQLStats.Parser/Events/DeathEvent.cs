namespace EQLStats.Parser;

public sealed record DeathEvent : LogEvent
{
    public required EntityRef Victim { get; init; }
    public required EntityRef? Killer { get; init; }
}
