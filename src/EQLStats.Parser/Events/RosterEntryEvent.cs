namespace EQLStats.Parser;

/// <summary>
/// One line from a "Players in EverQuest Legends:" (/who-style) listing. Useful as ground
/// truth for which names are actual players versus NPCs, since combat text alone can't
/// reliably tell the two apart (e.g. "Orc centurion" reads just like a player name).
/// </summary>
public sealed record RosterEntryEvent : LogEvent
{
    public required int Level { get; init; }
    public required IReadOnlyList<string> Classes { get; init; }
    public required string Name { get; init; }
    public required string Race { get; init; }
    public required string Zone { get; init; }
}
