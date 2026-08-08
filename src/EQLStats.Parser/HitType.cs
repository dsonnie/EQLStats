namespace EQLStats.Parser;

public enum HitType
{
    Unknown,
    Hit,
    Strike,
    Kick,
    Pierce,
    Backstab,
    Bash,
    Slash,
    Punch,
    Crush,
    Claw,
    Bite,
    Sting,
    Maul,
    Gore,
    Smash,
    Rend,
    Slice,
    Cleave,
    Frenzy,
}

/// <summary>
/// Maps the raw verb text captured from a log line to a HitType. EverQuest Legends' combat
/// text has known inconsistencies (mixed abbreviated/full text depending on client settings),
/// so this table is deliberately easy to extend - any verb not listed here still parses fine,
/// it just comes through as HitType.Unknown with the raw verb preserved on the event.
/// </summary>
public static class CombatVerbs
{
    private static readonly Dictionary<string, HitType> VerbToHitType = new(StringComparer.OrdinalIgnoreCase)
    {
        ["hit"] = HitType.Hit,
        ["hits"] = HitType.Hit,
        ["strike"] = HitType.Strike,
        ["strikes"] = HitType.Strike,
        ["kick"] = HitType.Kick,
        ["kicks"] = HitType.Kick,
        ["pierce"] = HitType.Pierce,
        ["pierces"] = HitType.Pierce,
        ["backstab"] = HitType.Backstab,
        ["backstabs"] = HitType.Backstab,
        ["bash"] = HitType.Bash,
        ["bashes"] = HitType.Bash,
        ["slash"] = HitType.Slash,
        ["slashes"] = HitType.Slash,
        ["punch"] = HitType.Punch,
        ["punches"] = HitType.Punch,
        ["crush"] = HitType.Crush,
        ["crushes"] = HitType.Crush,
        ["claw"] = HitType.Claw,
        ["claws"] = HitType.Claw,
        ["bite"] = HitType.Bite,
        ["bites"] = HitType.Bite,
        ["sting"] = HitType.Sting,
        ["stings"] = HitType.Sting,
        ["maul"] = HitType.Maul,
        ["mauls"] = HitType.Maul,
        ["gore"] = HitType.Gore,
        ["gores"] = HitType.Gore,
        ["smash"] = HitType.Smash,
        ["smashes"] = HitType.Smash,
        ["rend"] = HitType.Rend,
        ["rends"] = HitType.Rend,
        ["slice"] = HitType.Slice,
        ["slices"] = HitType.Slice,
        ["cleave"] = HitType.Cleave,
        ["cleaves"] = HitType.Cleave,
        ["frenzy on"] = HitType.Frenzy,
        ["frenzies on"] = HitType.Frenzy,
    };

    /// <summary>
    /// Regex alternation of every known verb, longest first so multi-word entries like
    /// "frenzies on" are preferred over any shorter overlapping match.
    /// </summary>
    public static readonly string Alternation = string.Join(
        '|',
        VerbToHitType.Keys
            .OrderByDescending(v => v.Length)
            .Select(System.Text.RegularExpressions.Regex.Escape));

    public static HitType Classify(string verb) =>
        VerbToHitType.GetValueOrDefault(verb.Trim(), HitType.Unknown);
}
