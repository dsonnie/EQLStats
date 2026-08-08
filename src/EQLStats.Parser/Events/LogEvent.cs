namespace EQLStats.Parser;

public abstract record LogEvent
{
    public required DateTime Timestamp { get; init; }
    public required string RawLine { get; init; }
}

/// <summary>
/// Fallback for any line that doesn't match a known pattern - either genuinely uninteresting
/// (chat, zone messages, etc) or a combat text variant (e.g. an abbreviated verb) not yet
/// catalogued. Keeping the raw line here means nothing is silently dropped.
/// </summary>
public sealed record UnparsedEvent : LogEvent;
