namespace EQLStats.Parser;

public sealed record LootEvent : LogEvent
{
    public required string ItemName { get; init; }
    public required string SourceMob { get; init; }
}
