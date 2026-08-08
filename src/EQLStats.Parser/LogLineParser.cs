using System.Globalization;
using System.Text.RegularExpressions;

namespace EQLStats.Parser;

/// <summary>
/// Turns a raw EverQuest Legends log line into a typed LogEvent. Stateless and side-effect
/// free by design - no cross-line tracking here (see EQLStats.Core for aggregation).
/// </summary>
public static class LogLineParser
{
    private const string TimestampFormat = "ddd MMM dd HH:mm:ss yyyy";

    private static readonly Regex TimestampRegex = new(
        @"^\[(?<ts>[A-Za-z]{3} [A-Za-z]{3} \d{2} \d{2}:\d{2}:\d{2} \d{4})\] (?<msg>.*)$",
        RegexOptions.Compiled);

    private static readonly Regex MeleeHitSuffix = new(
        @"^(?<head>.+) for (?<amount>\d+) points? of damage\.(?: \((?<annotation>[^)]+)\))?$",
        RegexOptions.Compiled);

    private static readonly Regex MeleeHeadSplit = new(
        $@"^(?<attacker>.+?)\b(?<verb>{CombatVerbs.Alternation})\b(?<target>.+)$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex NonMeleeRegex = new(
        @"^(?<target>.+?) (?:is|are) (?<verb>[A-Za-z]+) by (?<source>.+) for (?<amount>\d+) points? of non-melee damage[.!]$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex NonMeleeSourceOwner = new(@"^(?<owner>.+)'s .+$", RegexOptions.Compiled);

    private static readonly Regex MissRegex = new(
        $@"^(?<attacker>.+?) (?:tries|try) to (?<verb>{CombatVerbs.Alternation}) (?<target>.+?), but (?<avoid>.+)!$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>
    /// Used when MissRegex's known-verb dictionary doesn't match. "tries to"/", but" are
    /// distinctive literal anchors, so a single-word verb assumption is safe here even for
    /// verbs we've never seen - unlike the melee-hit case, there's no risk of misreading part
    /// of a multi-word attacker/target name as the verb.
    /// </summary>
    private static readonly Regex MissFallback = new(
        @"^(?<attacker>.+?) (?:tries|try) to (?<verb>\S+) (?<target>.+?), but (?<avoid>.+)!$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Amount is sometimes "6 (16)" - actual healing applied, followed by the pre-overheal
    // potential in parentheses. Only the first number (what actually landed) is kept.
    private static readonly Regex HealRegex = new(
        @"^(?<healer>.+?) healed (?<target>himself|herself|itself|.+?) for (?<amount>\d+)(?: \(\d+\))? hit points?(?: by (?<spell>.+))?\.$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex SelfMendRegex = new(
        @"^You mend your wounds and heal some damage\.$",
        RegexOptions.Compiled);

    private static readonly Regex SelfKillRegex = new(@"^You have slain (?<victim>.+)!$", RegexOptions.Compiled);

    private static readonly Regex OtherKillRegex = new(
        @"^(?<victim>.+) (?:has|have) been slain by (?<killer>.+)!$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex SpellDamageHitRegex = new(
        @"^(?<attacker>.+?) hit (?<target>.+?) for (?<amount>\d+) points? of (?<damageType>\w+) damage by (?<spell>.+)\.$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex SpellDamageTakenRegex = new(
        @"^(?<target>.+?) (?:has|have) taken (?<amount>\d+) damage from (?<spell>.+?) by (?<attacker>.+)\.$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // "Orc taskmaster has taken 8 damage from your Blood Siphon Strike." - the attacker is
    // implied by "your" rather than a trailing "by <attacker>" clause.
    private static readonly Regex SpellDamageTakenFromYouRegex = new(
        @"^(?<target>.+?) (?:has|have) taken (?<amount>\d+) damage from your (?<spell>.+)\.$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex ExperienceRegex = new(
        @"^You gain experience! \((?<pct>[\d.]+)%\)$",
        RegexOptions.Compiled);

    private static readonly Regex LootRegex = new(
        @"^--You have looted (?<item>.+) from (?<source>.+)\.--$",
        RegexOptions.Compiled);

    private static readonly Regex CurrencyRegex = new(
        @"^You receive (?<amount>\d+) (?<currency>\w+) from the corpse\.$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex CastRegex = new(
        @"^(?<caster>.+?) begins? casting (?<spell>.+)\.$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex RosterRegex = new(
        @"^\[(?<level>\d+) (?<classes>[A-Z/]+)\] (?<name>\S+) \((?<race>[^)]+)\)\s+ZONE: (?<zone>.+)\s*$",
        RegexOptions.Compiled);

    private delegate bool TryParseLine(DateTime timestamp, string message, string rawLine, out LogEvent? logEvent);

    private static readonly TryParseLine[] LineParsers =
    {
        TryParseMeleeHit,
        TryParseNonMeleeDamage,
        TryParseSpellDamage,
        TryParseMeleeMiss,
        TryParseHeal,
        TryParseSelfMend,
        TryParseDeath,
        TryParseExperienceGain,
        TryParseLoot,
        TryParseCurrency,
        TryParseCast,
        TryParseRoster,
    };

    public static LogEvent Parse(string rawLine)
    {
        var tsMatch = TimestampRegex.Match(rawLine);
        if (!tsMatch.Success)
            return new UnparsedEvent { Timestamp = DateTime.MinValue, RawLine = rawLine };

        if (!DateTime.TryParseExact(
                tsMatch.Groups["ts"].Value, TimestampFormat, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var timestamp))
            return new UnparsedEvent { Timestamp = DateTime.MinValue, RawLine = rawLine };

        var message = tsMatch.Groups["msg"].Value;

        foreach (var tryParse in LineParsers)
        {
            if (tryParse(timestamp, message, rawLine, out var logEvent) && logEvent is not null)
                return logEvent;
        }

        return new UnparsedEvent { Timestamp = timestamp, RawLine = rawLine };
    }

    private static bool TryParseMeleeHit(DateTime timestamp, string message, string rawLine, out LogEvent? logEvent)
    {
        logEvent = null;

        var suffixMatch = MeleeHitSuffix.Match(message);
        if (!suffixMatch.Success) return false;

        var head = suffixMatch.Groups["head"].Value;
        var headMatch = MeleeHeadSplit.Match(head);

        string attackerText, verbText, targetText;
        if (headMatch.Success)
        {
            attackerText = headMatch.Groups["attacker"].Value.Trim();
            verbText = headMatch.Groups["verb"].Value.Trim();
            targetText = headMatch.Groups["target"].Value.Trim();
        }
        else if (!TrySplitHeadBySelfAnchor(head, out attackerText!, out verbText!, out targetText!))
        {
            return false;
        }

        if (attackerText.Length == 0 || targetText.Length == 0) return false;

        logEvent = new MeleeHitEvent
        {
            Timestamp = timestamp,
            RawLine = rawLine,
            Attacker = EntityRef.Parse(attackerText),
            Target = EntityRef.Parse(targetText),
            Verb = verbText,
            HitType = CombatVerbs.Classify(verbText),
            Amount = int.Parse(suffixMatch.Groups["amount"].Value, CultureInfo.InvariantCulture),
            IsCritical = suffixMatch.Groups["annotation"].Value.Contains("Critical", StringComparison.OrdinalIgnoreCase),
        };
        return true;
    }

    /// <summary>
    /// Fallback for melee-hit lines whose verb isn't in the known dictionary. Splitting
    /// "attacker verb target" generically is ambiguous (either side can be multiple words), but
    /// when one side is the fixed single token "You"/"YOU" that side is pinned down, which
    /// makes the split unambiguous. Genuinely unresolvable cases (neither side is self) still
    /// fall through to UnparsedEvent rather than guessing wrong.
    /// </summary>
    private static bool TrySplitHeadBySelfAnchor(string head, out string attacker, out string verb, out string target)
    {
        attacker = verb = target = "";

        var tokens = head.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length < 3) return false;

        if (string.Equals(tokens[0], "You", StringComparison.Ordinal))
        {
            attacker = "You";
            verb = tokens[1];
            target = string.Join(' ', tokens[2..]);
            return true;
        }

        if (string.Equals(tokens[^1], "YOU", StringComparison.Ordinal))
        {
            target = "YOU";
            verb = tokens[^2];
            attacker = string.Join(' ', tokens[..^2]);
            return true;
        }

        return false;
    }

    private static bool TryParseNonMeleeDamage(DateTime timestamp, string message, string rawLine, out LogEvent? logEvent)
    {
        logEvent = null;

        var match = NonMeleeRegex.Match(message);
        if (!match.Success) return false;

        var sourceRaw = match.Groups["source"].Value.Trim();
        EntityRef? source = null;
        if (sourceRaw.StartsWith("YOUR ", StringComparison.Ordinal))
        {
            source = new EntityRef { RawText = sourceRaw, Name = "You", IsSelf = true };
        }
        else
        {
            var ownerMatch = NonMeleeSourceOwner.Match(sourceRaw);
            if (ownerMatch.Success)
                source = EntityRef.Parse(ownerMatch.Groups["owner"].Value);
        }

        logEvent = new NonMeleeDamageEvent
        {
            Timestamp = timestamp,
            RawLine = rawLine,
            Target = EntityRef.Parse(match.Groups["target"].Value),
            Source = source,
            SourceDescription = sourceRaw,
            Amount = int.Parse(match.Groups["amount"].Value, CultureInfo.InvariantCulture),
        };
        return true;
    }

    private static bool TryParseSpellDamage(DateTime timestamp, string message, string rawLine, out LogEvent? logEvent)
    {
        logEvent = null;

        var hitMatch = SpellDamageHitRegex.Match(message);
        if (hitMatch.Success)
        {
            logEvent = new SpellDamageEvent
            {
                Timestamp = timestamp,
                RawLine = rawLine,
                Attacker = EntityRef.Parse(hitMatch.Groups["attacker"].Value),
                Target = EntityRef.Parse(hitMatch.Groups["target"].Value),
                Amount = int.Parse(hitMatch.Groups["amount"].Value, CultureInfo.InvariantCulture),
                SpellName = hitMatch.Groups["spell"].Value.Trim(),
                DamageType = hitMatch.Groups["damageType"].Value.Trim(),
            };
            return true;
        }

        var takenMatch = SpellDamageTakenRegex.Match(message);
        if (takenMatch.Success)
        {
            logEvent = new SpellDamageEvent
            {
                Timestamp = timestamp,
                RawLine = rawLine,
                Attacker = EntityRef.Parse(takenMatch.Groups["attacker"].Value),
                Target = EntityRef.Parse(takenMatch.Groups["target"].Value),
                Amount = int.Parse(takenMatch.Groups["amount"].Value, CultureInfo.InvariantCulture),
                SpellName = takenMatch.Groups["spell"].Value.Trim(),
                DamageType = null,
            };
            return true;
        }

        var takenFromYouMatch = SpellDamageTakenFromYouRegex.Match(message);
        if (takenFromYouMatch.Success)
        {
            logEvent = new SpellDamageEvent
            {
                Timestamp = timestamp,
                RawLine = rawLine,
                Attacker = EntityRef.Parse("You"),
                Target = EntityRef.Parse(takenFromYouMatch.Groups["target"].Value),
                Amount = int.Parse(takenFromYouMatch.Groups["amount"].Value, CultureInfo.InvariantCulture),
                SpellName = takenFromYouMatch.Groups["spell"].Value.Trim(),
                DamageType = null,
            };
            return true;
        }

        return false;
    }

    private static bool TryParseMeleeMiss(DateTime timestamp, string message, string rawLine, out LogEvent? logEvent)
    {
        logEvent = null;

        var match = MissRegex.Match(message);
        if (!match.Success) match = MissFallback.Match(message);
        if (!match.Success) return false;

        var verbText = match.Groups["verb"].Value.Trim();
        var avoidText = match.Groups["avoid"].Value.Trim();

        logEvent = new MeleeMissEvent
        {
            Timestamp = timestamp,
            RawLine = rawLine,
            Attacker = EntityRef.Parse(match.Groups["attacker"].Value),
            Target = EntityRef.Parse(match.Groups["target"].Value),
            Verb = verbText,
            HitType = CombatVerbs.Classify(verbText),
            AvoidText = avoidText,
            AvoidType = ClassifyAvoid(avoidText),
        };
        return true;
    }

    private static AvoidType ClassifyAvoid(string avoidText)
    {
        var t = avoidText.ToLowerInvariant();
        if (t.Contains("dodge")) return AvoidType.Dodge;
        if (t.Contains("parr")) return AvoidType.Parry;
        if (t.Contains("block")) return AvoidType.Block;
        if (t.Contains("riposte")) return AvoidType.Riposte;
        if (t.Contains("immune")) return AvoidType.Immune;
        if (t.Contains("miss")) return AvoidType.Miss;
        return AvoidType.Unknown;
    }

    private static bool TryParseHeal(DateTime timestamp, string message, string rawLine, out LogEvent? logEvent)
    {
        logEvent = null;

        var match = HealRegex.Match(message);
        if (!match.Success) return false;

        var healer = EntityRef.Parse(match.Groups["healer"].Value);
        var targetText = match.Groups["target"].Value.Trim();

        var target = targetText.ToLowerInvariant() is "himself" or "herself" or "itself"
            ? healer
            : EntityRef.Parse(targetText);

        var spellGroup = match.Groups["spell"];

        logEvent = new HealEvent
        {
            Timestamp = timestamp,
            RawLine = rawLine,
            Healer = healer,
            Target = target,
            Amount = int.Parse(match.Groups["amount"].Value, CultureInfo.InvariantCulture),
            SpellName = spellGroup.Success ? spellGroup.Value.Trim() : null,
        };
        return true;
    }

    private static bool TryParseSelfMend(DateTime timestamp, string message, string rawLine, out LogEvent? logEvent)
    {
        logEvent = null;
        if (!SelfMendRegex.IsMatch(message)) return false;

        var self = EntityRef.Parse("You");
        logEvent = new HealEvent
        {
            Timestamp = timestamp,
            RawLine = rawLine,
            Healer = self,
            Target = self,
            Amount = null,
            SpellName = null,
        };
        return true;
    }

    private static bool TryParseDeath(DateTime timestamp, string message, string rawLine, out LogEvent? logEvent)
    {
        logEvent = null;

        var selfKill = SelfKillRegex.Match(message);
        if (selfKill.Success)
        {
            logEvent = new DeathEvent
            {
                Timestamp = timestamp,
                RawLine = rawLine,
                Victim = EntityRef.Parse(selfKill.Groups["victim"].Value),
                Killer = EntityRef.Parse("You"),
            };
            return true;
        }

        var otherKill = OtherKillRegex.Match(message);
        if (otherKill.Success)
        {
            logEvent = new DeathEvent
            {
                Timestamp = timestamp,
                RawLine = rawLine,
                Victim = EntityRef.Parse(otherKill.Groups["victim"].Value),
                Killer = EntityRef.Parse(otherKill.Groups["killer"].Value),
            };
            return true;
        }

        return false;
    }

    private static bool TryParseExperienceGain(DateTime timestamp, string message, string rawLine, out LogEvent? logEvent)
    {
        logEvent = null;

        var match = ExperienceRegex.Match(message);
        if (!match.Success) return false;

        logEvent = new ExperienceGainEvent
        {
            Timestamp = timestamp,
            RawLine = rawLine,
            Percent = double.Parse(match.Groups["pct"].Value, CultureInfo.InvariantCulture),
        };
        return true;
    }

    private static bool TryParseLoot(DateTime timestamp, string message, string rawLine, out LogEvent? logEvent)
    {
        logEvent = null;

        var match = LootRegex.Match(message);
        if (!match.Success) return false;

        var source = match.Groups["source"].Value.Trim();
        source = Regex.Replace(source, @"'s corpse$", "", RegexOptions.IgnoreCase).Trim();

        logEvent = new LootEvent
        {
            Timestamp = timestamp,
            RawLine = rawLine,
            ItemName = match.Groups["item"].Value.Trim(),
            SourceMob = source,
        };
        return true;
    }

    private static bool TryParseCurrency(DateTime timestamp, string message, string rawLine, out LogEvent? logEvent)
    {
        logEvent = null;

        var match = CurrencyRegex.Match(message);
        if (!match.Success) return false;

        logEvent = new CurrencyEvent
        {
            Timestamp = timestamp,
            RawLine = rawLine,
            Amount = int.Parse(match.Groups["amount"].Value, CultureInfo.InvariantCulture),
            CurrencyType = match.Groups["currency"].Value.Trim(),
        };
        return true;
    }

    private static bool TryParseCast(DateTime timestamp, string message, string rawLine, out LogEvent? logEvent)
    {
        logEvent = null;

        var match = CastRegex.Match(message);
        if (!match.Success) return false;

        logEvent = new CastEvent
        {
            Timestamp = timestamp,
            RawLine = rawLine,
            Caster = EntityRef.Parse(match.Groups["caster"].Value),
            SpellName = match.Groups["spell"].Value.Trim(),
        };
        return true;
    }

    private static bool TryParseRoster(DateTime timestamp, string message, string rawLine, out LogEvent? logEvent)
    {
        logEvent = null;

        var match = RosterRegex.Match(message);
        if (!match.Success) return false;

        logEvent = new RosterEntryEvent
        {
            Timestamp = timestamp,
            RawLine = rawLine,
            Level = int.Parse(match.Groups["level"].Value, CultureInfo.InvariantCulture),
            Classes = match.Groups["classes"].Value.Split('/', StringSplitOptions.RemoveEmptyEntries),
            Name = match.Groups["name"].Value.Trim(),
            Race = match.Groups["race"].Value.Trim(),
            Zone = match.Groups["zone"].Value.Trim(),
        };
        return true;
    }
}
