namespace EQLStats.Parser;

public sealed record ExperienceGainEvent : LogEvent
{
    public required double Percent { get; init; }
}
