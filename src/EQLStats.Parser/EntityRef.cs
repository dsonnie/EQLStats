namespace EQLStats.Parser;

/// <summary>
/// A resolved reference to an attacker/target/actor mentioned in a log line.
/// "Name" has any leading article ("a "/"an ") stripped; self-references ("You"/"YOU") are
/// normalized to IsSelf=true rather than trying to guess the owning character's name here -
/// the log line alone never tells us that (it's only known from the log file name).
/// </summary>
public sealed record EntityRef
{
    public required string RawText { get; init; }
    public required string Name { get; init; }
    public required bool IsSelf { get; init; }

    public static EntityRef Parse(string text)
    {
        var trimmed = text.Trim();

        if (trimmed.Equals("you", StringComparison.OrdinalIgnoreCase))
            return new EntityRef { RawText = trimmed, Name = "You", IsSelf = true };

        var name = trimmed;
        if (name.StartsWith("an ", StringComparison.OrdinalIgnoreCase))
            name = name[3..];
        else if (name.StartsWith("a ", StringComparison.OrdinalIgnoreCase))
            name = name[2..];

        return new EntityRef { RawText = trimmed, Name = name.Trim(), IsSelf = false };
    }
}
