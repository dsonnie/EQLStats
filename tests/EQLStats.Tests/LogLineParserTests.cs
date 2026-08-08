using EQLStats.Parser;

namespace EQLStats.Tests;

public class LogLineParserTests
{
    [Fact]
    public void ParsesTimestamp()
    {
        var evt = LogLineParser.Parse("[Fri Aug 07 20:55:36 2026] You are not currently assigned to an adventure.");

        Assert.Equal(new DateTime(2026, 8, 7, 20, 55, 36), evt.Timestamp);
    }

    [Fact]
    public void UnrecognizedTimestampFallsBackToUnparsed()
    {
        var evt = LogLineParser.Parse("this line has no timestamp bracket at all");

        Assert.IsType<UnparsedEvent>(evt);
    }

    [Fact]
    public void UnrecognizedMessageFallsBackToUnparsedButKeepsTimestamp()
    {
        var evt = LogLineParser.Parse("[Fri Aug 07 20:55:39 2026] You are not on any channels");

        var unparsed = Assert.IsType<UnparsedEvent>(evt);
        Assert.Equal(new DateTime(2026, 8, 7, 20, 55, 39), unparsed.Timestamp);
    }

    [Theory]
    [InlineData(
        "[Fri Aug 07 20:56:52 2026] You pierce a fragile pet for 1 point of damage.",
        true, "You", false, "fragile pet", "pierce", HitType.Pierce, 1, false)]
    [InlineData(
        "[Fri Aug 07 20:57:22 2026] You pierce a fragile pet for 1 point of damage. (Critical)",
        true, "You", false, "fragile pet", "pierce", HitType.Pierce, 1, true)]
    [InlineData(
        "[Fri Aug 07 21:39:06 2026] Rawul slashes orc centurion for 18 points of damage. (Critical)",
        false, "Rawul", false, "orc centurion", "slashes", HitType.Slash, 18, true)]
    [InlineData(
        "[Fri Aug 07 21:09:18 2026] A darkwater piranha bites YOU for 5 points of damage.",
        false, "darkwater piranha", true, "You", "bites", HitType.Bite, 5, false)]
    [InlineData(
        "[Fri Aug 07 21:17:05 2026] Rawul frenzies on a kobold sentry for 3 points of damage. (Critical)",
        false, "Rawul", false, "kobold sentry", "frenzies on", HitType.Frenzy, 3, true)]
    public void ParsesMeleeHit(
        string line,
        bool attackerIsSelf, string attackerName,
        bool targetIsSelf, string targetName,
        string verb, HitType hitType, int amount, bool isCritical)
    {
        var evt = Assert.IsType<MeleeHitEvent>(LogLineParser.Parse(line));

        Assert.Equal(attackerIsSelf, evt.Attacker.IsSelf);
        Assert.Equal(attackerName, evt.Attacker.Name);
        Assert.Equal(targetIsSelf, evt.Target.IsSelf);
        Assert.Equal(targetName, evt.Target.Name);
        Assert.Equal(verb, evt.Verb);
        Assert.Equal(hitType, evt.HitType);
        Assert.Equal(amount, evt.Amount);
        Assert.Equal(isCritical, evt.IsCritical);
    }

    [Fact]
    public void RiposteAnnotationParsesAsNonCriticalHit()
    {
        var evt = Assert.IsType<MeleeHitEvent>(LogLineParser.Parse(
            "[Fri Aug 07 21:43:26 2026] Orc centurion hits Rawul for 1 point of damage. (Riposte)"));

        Assert.Equal(1, evt.Amount);
        Assert.False(evt.IsCritical);
    }

    [Fact]
    public void UnknownMeleeVerbClassifiesAsUnknownButStillParses()
    {
        var evt = Assert.IsType<MeleeHitEvent>(
            LogLineParser.Parse("[Fri Aug 07 20:56:52 2026] You wallop a fragile pet for 4 points of damage."));

        Assert.Equal(HitType.Unknown, evt.HitType);
        Assert.Equal("wallop", evt.Verb);
        Assert.Equal(4, evt.Amount);
    }

    [Theory]
    [InlineData(
        "[Fri Aug 07 20:56:52 2026] A fragile pet tries to punch YOU, but misses!",
        false, "fragile pet", true, "You", "punch", AvoidType.Miss)]
    [InlineData(
        "[Fri Aug 07 20:56:57 2026] You try to pierce a fragile pet, but miss!",
        true, "You", false, "fragile pet", "pierce", AvoidType.Miss)]
    [InlineData(
        "[Fri Aug 07 20:57:35 2026] You try to pierce a rambunctious pet, but a rambunctious pet dodges!",
        true, "You", false, "rambunctious pet", "pierce", AvoidType.Dodge)]
    [InlineData(
        "[Fri Aug 07 21:09:53 2026] You try to pierce a darkwater piranha, but a darkwater piranha parries!",
        true, "You", false, "darkwater piranha", "pierce", AvoidType.Parry)]
    [InlineData(
        "[Fri Aug 07 21:10:21 2026] A darkwater piranha tries to bite YOU, but YOU dodge!",
        false, "darkwater piranha", true, "You", "bite", AvoidType.Dodge)]
    public void ParsesMeleeMiss(
        string line,
        bool attackerIsSelf, string attackerName,
        bool targetIsSelf, string targetName,
        string verb, AvoidType avoidType)
    {
        var evt = Assert.IsType<MeleeMissEvent>(LogLineParser.Parse(line));

        Assert.Equal(attackerIsSelf, evt.Attacker.IsSelf);
        Assert.Equal(attackerName, evt.Attacker.Name);
        Assert.Equal(targetIsSelf, evt.Target.IsSelf);
        Assert.Equal(targetName, evt.Target.Name);
        Assert.Equal(verb, evt.Verb);
        Assert.Equal(avoidType, evt.AvoidType);
    }

    [Fact]
    public void ParsesNonMeleeDamageWithSelfAsSource()
    {
        var evt = Assert.IsType<NonMeleeDamageEvent>(LogLineParser.Parse(
            "[Fri Aug 07 22:35:45 2026] Orc trainer is burned by YOUR flames for 2 points of non-melee damage."));

        Assert.Equal("Orc trainer", evt.Target.Name);
        Assert.False(evt.Target.IsSelf);
        Assert.NotNull(evt.Source);
        Assert.True(evt.Source!.IsSelf);
        Assert.Equal(2, evt.Amount);
    }

    [Fact]
    public void ParsesNonMeleeDamageWithSelfAsTarget()
    {
        var evt = Assert.IsType<NonMeleeDamageEvent>(LogLineParser.Parse(
            "[Fri Aug 07 22:41:56 2026] YOU are burned by orc apprentice's flames for 5 points of non-melee damage!"));

        Assert.True(evt.Target.IsSelf);
        Assert.NotNull(evt.Source);
        Assert.Equal("orc apprentice", evt.Source!.Name);
        Assert.Equal(5, evt.Amount);
    }

    [Fact]
    public void ParsesHealWithReflexiveTargetAndSpellName()
    {
        var evt = Assert.IsType<HealEvent>(LogLineParser.Parse(
            "[Fri Aug 07 21:09:58 2026] Rawul healed himself for 12 hit points by Minor Healing."));

        Assert.Equal("Rawul", evt.Healer.Name);
        Assert.Equal("Rawul", evt.Target.Name);
        Assert.Equal(12, evt.Amount);
        Assert.Equal("Minor Healing", evt.SpellName);
    }

    [Fact]
    public void ParsesHealWithOtherTargetAndNoSpellName()
    {
        var evt = Assert.IsType<HealEvent>(LogLineParser.Parse(
            "[Fri Aug 07 21:42:00 2026] Rawul healed himself for 10 hit points."));

        Assert.Equal(10, evt.Amount);
        Assert.Null(evt.SpellName);
    }

    [Fact]
    public void ParsesHealWithOverhealAmountUsingActualHealingApplied()
    {
        var evt = Assert.IsType<HealEvent>(LogLineParser.Parse(
            "[Fri Aug 07 21:42:06 2026] Rawul healed himself for 6 (16) hit points by Minor Healing."));

        Assert.Equal(6, evt.Amount);
    }

    [Fact]
    public void ParsesHealBetweenTwoDifferentActors()
    {
        var evt = Assert.IsType<HealEvent>(LogLineParser.Parse(
            "[Fri Aug 07 21:11:32 2026] Rawul healed Tinlya for 12 hit points by Minor Healing."));

        Assert.Equal("Rawul", evt.Healer.Name);
        Assert.Equal("Tinlya", evt.Target.Name);
    }

    [Fact]
    public void ParsesSelfMendWithNoAmount()
    {
        var evt = Assert.IsType<HealEvent>(LogLineParser.Parse(
            "[Fri Aug 07 21:09:24 2026] You mend your wounds and heal some damage."));

        Assert.True(evt.Healer.IsSelf);
        Assert.True(evt.Target.IsSelf);
        Assert.Null(evt.Amount);
    }

    [Fact]
    public void ParsesSelfKillDeathEvent()
    {
        var evt = Assert.IsType<DeathEvent>(LogLineParser.Parse(
            "[Fri Aug 07 20:57:10 2026] You have slain a fragile pet!"));

        Assert.Equal("fragile pet", evt.Victim.Name);
        Assert.NotNull(evt.Killer);
        Assert.True(evt.Killer!.IsSelf);
    }

    [Fact]
    public void ParsesOtherKillDeathEvent()
    {
        var evt = Assert.IsType<DeathEvent>(LogLineParser.Parse(
            "[Fri Aug 07 21:12:43 2026] A kobold watcher has been slain by Tinlya!"));

        Assert.Equal("kobold watcher", evt.Victim.Name);
        Assert.Equal("Tinlya", evt.Killer!.Name);
    }

    [Fact]
    public void ParsesPlayerDeathByMob()
    {
        var evt = Assert.IsType<DeathEvent>(LogLineParser.Parse(
            "[Fri Aug 07 21:10:03 2026] Rawul has been slain by a darkwater piranha!"));

        Assert.Equal("Rawul", evt.Victim.Name);
        Assert.Equal("darkwater piranha", evt.Killer!.Name);
    }

    [Fact]
    public void ParsesSpellDamageHitFormWithDamageType()
    {
        var evt = Assert.IsType<SpellDamageEvent>(LogLineParser.Parse(
            "[Fri Aug 07 21:10:11 2026] Tinlya hit a darkwater piranha for 3 points of fire damage by Burst of Flame."));

        Assert.Equal("Tinlya", evt.Attacker.Name);
        Assert.Equal("darkwater piranha", evt.Target.Name);
        Assert.Equal(3, evt.Amount);
        Assert.Equal("fire", evt.DamageType);
        Assert.Equal("Burst of Flame", evt.SpellName);
    }

    [Fact]
    public void ParsesSpellDamageTakenFormWithExplicitAttacker()
    {
        var evt = Assert.IsType<SpellDamageEvent>(LogLineParser.Parse(
            "[Fri Aug 07 21:15:35 2026] A kobold runt has taken 2 damage from Flame Lick by Tinlya."));

        Assert.Equal("Tinlya", evt.Attacker.Name);
        Assert.Equal("kobold runt", evt.Target.Name);
        Assert.Equal(2, evt.Amount);
        Assert.Equal("Flame Lick", evt.SpellName);
        Assert.Null(evt.DamageType);
    }

    [Fact]
    public void ParsesSpellDamageTakenFormWithYouAsTarget()
    {
        var evt = Assert.IsType<SpellDamageEvent>(LogLineParser.Parse(
            "[Fri Aug 07 21:47:46 2026] You have taken 6 damage from Flame Lick by orc taskmaster."));

        Assert.True(evt.Target.IsSelf);
        Assert.Equal("orc taskmaster", evt.Attacker.Name);
        Assert.Equal(6, evt.Amount);
    }

    [Fact]
    public void ParsesSpellDamageTakenFromYourSpellWithNoExplicitAttacker()
    {
        var evt = Assert.IsType<SpellDamageEvent>(LogLineParser.Parse(
            "[Fri Aug 07 21:47:44 2026] Orc taskmaster has taken 8 damage from your Blood Siphon Strike."));

        Assert.True(evt.Attacker.IsSelf);
        Assert.Equal("Orc taskmaster", evt.Target.Name);
        Assert.Equal(8, evt.Amount);
        Assert.Equal("Blood Siphon Strike", evt.SpellName);
    }

    [Fact]
    public void ParsesSelfDeathWithHaveInsteadOfHas()
    {
        var evt = Assert.IsType<DeathEvent>(LogLineParser.Parse(
            "[Fri Aug 07 21:10:36 2026] You have been slain by a darkwater piranha!"));

        Assert.True(evt.Victim.IsSelf);
        Assert.Equal("darkwater piranha", evt.Killer!.Name);
    }

    [Fact]
    public void ParsesExperienceGain()
    {
        var evt = Assert.IsType<ExperienceGainEvent>(LogLineParser.Parse(
            "[Fri Aug 07 20:57:10 2026] You gain experience! (11.000%)"));

        Assert.Equal(11.000, evt.Percent);
    }

    [Fact]
    public void ParsesLootAndStripsCorpseSuffix()
    {
        var evt = Assert.IsType<LootEvent>(LogLineParser.Parse(
            "[Fri Aug 07 20:57:12 2026] --You have looted a Fragile Pet's Skull from a fragile pet's corpse.--"));

        Assert.Equal("a Fragile Pet's Skull", evt.ItemName);
        Assert.Equal("a fragile pet", evt.SourceMob);
    }

    [Fact]
    public void ParsesCurrency()
    {
        var evt = Assert.IsType<CurrencyEvent>(LogLineParser.Parse(
            "[Fri Aug 07 20:57:37 2026] You receive 8 copper from the corpse."));

        Assert.Equal(8, evt.Amount);
        Assert.Equal("copper", evt.CurrencyType);
    }

    [Fact]
    public void ParsesCast()
    {
        var evt = Assert.IsType<CastEvent>(LogLineParser.Parse(
            "[Fri Aug 07 21:09:57 2026] Rawul begins casting Minor Healing."));

        Assert.Equal("Rawul", evt.Caster.Name);
        Assert.Equal("Minor Healing", evt.SpellName);
    }

    [Fact]
    public void ParsesRosterEntry()
    {
        var evt = Assert.IsType<RosterEntryEvent>(LogLineParser.Parse(
            "[Fri Aug 07 21:03:18 2026] [12 CLR/MAG/BER] Optim (Wood Elf)  ZONE: Kerra Isle 20 (kerraridge)  "));

        Assert.Equal(12, evt.Level);
        Assert.Equal(new[] { "CLR", "MAG", "BER" }, evt.Classes);
        Assert.Equal("Optim", evt.Name);
        Assert.Equal("Wood Elf", evt.Race);
        Assert.StartsWith("Kerra Isle", evt.Zone);
    }

    [Fact]
    public void ChatLineFallsBackToUnparsed()
    {
        var evt = LogLineParser.Parse(
            "[Fri Aug 07 20:58:42 2026] You say, 'Hail, Doug'");

        Assert.IsType<UnparsedEvent>(evt);
    }
}
