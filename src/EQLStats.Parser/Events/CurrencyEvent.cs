namespace EQLStats.Parser;

public sealed record CurrencyEvent : LogEvent
{
    public required int Amount { get; init; }
    public required string CurrencyType { get; init; }
}
