using EQLStats.Core;
using EQLStats.Parser;

namespace EQLStats.Tests;

public class EncounterTrackerTests
{
    private static readonly DateTime BaseTime = new(2026, 8, 7, 21, 0, 0);

    private static MeleeHitEvent Hit(EntityRef attacker, EntityRef target, int amount, DateTime timestamp) => new()
    {
        Timestamp = timestamp,
        RawLine = "",
        Attacker = attacker,
        Target = target,
        Verb = "hit",
        HitType = HitType.Hit,
        Amount = amount,
        IsCritical = false,
    };

    private static HealEvent Heal(EntityRef healer, EntityRef target, int amount, DateTime timestamp) => new()
    {
        Timestamp = timestamp,
        RawLine = "",
        Healer = healer,
        Target = target,
        Amount = amount,
        SpellName = null,
    };

    private static SpellDamageEvent SpellHit(EntityRef attacker, EntityRef target, int amount, DateTime timestamp) => new()
    {
        Timestamp = timestamp,
        RawLine = "",
        Attacker = attacker,
        Target = target,
        Amount = amount,
        SpellName = "Test Spell",
        DamageType = null,
    };

    private static MeleeMissEvent Miss(EntityRef attacker, EntityRef target, DateTime timestamp) => new()
    {
        Timestamp = timestamp,
        RawLine = "",
        Attacker = attacker,
        Target = target,
        Verb = "hit",
        HitType = HitType.Hit,
        AvoidText = "misses!",
        AvoidType = AvoidType.Miss,
    };

    [Fact]
    public void SingleEncounterAggregatesDamagePerActor()
    {
        var you = EntityRef.Parse("You");
        var mob = EntityRef.Parse("a rusty golem");
        var tracker = new EncounterTracker();

        tracker.Ingest(Hit(you, mob, 10, BaseTime));
        tracker.Ingest(Hit(you, mob, 15, BaseTime.AddSeconds(2)));
        tracker.Ingest(Hit(mob, you, 5, BaseTime.AddSeconds(3)));

        var current = tracker.CurrentEncounter;
        Assert.NotNull(current);

        var yourStats = current!.GetActor("You");
        Assert.Equal(25, yourStats.DamageDealt);
        Assert.Equal(5, yourStats.DamageTaken);

        var mobStats = current.GetActor("rusty golem");
        Assert.Equal(5, mobStats.DamageDealt);
        Assert.Equal(25, mobStats.DamageTaken);
    }

    [Fact]
    public void DpsIsDamageOverElapsedActiveDuration()
    {
        var you = EntityRef.Parse("You");
        var mob = EntityRef.Parse("a rusty golem");
        var tracker = new EncounterTracker();

        tracker.Ingest(Hit(you, mob, 10, BaseTime));
        tracker.Ingest(Hit(you, mob, 20, BaseTime.AddSeconds(10)));

        var stats = tracker.CurrentEncounter!.GetActor("You");

        Assert.Equal(10, stats.DurationSeconds);
        Assert.Equal(3.0, stats.Dps, precision: 5);
    }

    [Fact]
    public void GapLongerThanTimeoutStartsNewEncounter()
    {
        var you = EntityRef.Parse("You");
        var mob = EntityRef.Parse("a rusty golem");
        var tracker = new EncounterTracker(TimeSpan.FromSeconds(15));

        tracker.Ingest(Hit(you, mob, 10, BaseTime));
        tracker.Ingest(Hit(you, mob, 10, BaseTime.AddSeconds(5)));
        tracker.Ingest(Hit(you, mob, 10, BaseTime.AddSeconds(30)));

        Assert.Single(tracker.CompletedEncounters);
        Assert.NotNull(tracker.CurrentEncounter);
        Assert.Equal(20, tracker.CompletedEncounters[0].GetActor("You").DamageDealt);
        Assert.Equal(10, tracker.CurrentEncounter!.GetActor("You").DamageDealt);
    }

    [Fact]
    public void GapWithinTimeoutStaysInSameEncounter()
    {
        var you = EntityRef.Parse("You");
        var mob = EntityRef.Parse("a rusty golem");
        var tracker = new EncounterTracker(TimeSpan.FromSeconds(15));

        tracker.Ingest(Hit(you, mob, 10, BaseTime));
        tracker.Ingest(Hit(you, mob, 10, BaseTime.AddSeconds(14)));

        Assert.Empty(tracker.CompletedEncounters);
        Assert.Equal(20, tracker.CurrentEncounter!.GetActor("You").DamageDealt);
    }

    [Fact]
    public void SpellDamageCountsTowardDpsAlongsideMeleeDamage()
    {
        var you = EntityRef.Parse("You");
        var mob = EntityRef.Parse("a rusty golem");
        var tracker = new EncounterTracker();

        tracker.Ingest(Hit(you, mob, 10, BaseTime));
        tracker.Ingest(SpellHit(you, mob, 15, BaseTime.AddSeconds(2)));

        var stats = tracker.CurrentEncounter!.GetActor("You");
        Assert.Equal(25, stats.DamageDealt);
    }

    [Fact]
    public void HealingAggregatesSeparatelyFromDamageForHps()
    {
        var healer = EntityRef.Parse("Rawul");
        var ally = EntityRef.Parse("Tinlya");
        var tracker = new EncounterTracker();

        tracker.Ingest(Heal(healer, ally, 12, BaseTime));
        tracker.Ingest(Heal(healer, ally, 12, BaseTime.AddSeconds(6)));

        var healerStats = tracker.CurrentEncounter!.GetActor("Rawul");
        Assert.Equal(24, healerStats.HealingDone);
        Assert.Equal(0, healerStats.DamageDealt);

        var allyStats = tracker.CurrentEncounter!.GetActor("Tinlya");
        Assert.Equal(24, allyStats.HealingReceived);
    }

    [Fact]
    public void HealWithNoAmountDoesNotCrashOrCountTowardHealing()
    {
        var self = EntityRef.Parse("You");
        var tracker = new EncounterTracker();

        var mendEvent = new HealEvent
        {
            Timestamp = BaseTime,
            RawLine = "",
            Healer = self,
            Target = self,
            Amount = null,
            SpellName = null,
        };

        tracker.Ingest(mendEvent);

        Assert.NotNull(tracker.CurrentEncounter);
        Assert.Empty(tracker.CurrentEncounter!.Actors);
    }

    [Fact]
    public void MissKeepsEncounterActiveWithoutAddingDamage()
    {
        var you = EntityRef.Parse("You");
        var mob = EntityRef.Parse("a rusty golem");
        var tracker = new EncounterTracker();

        tracker.Ingest(Hit(you, mob, 10, BaseTime));
        tracker.Ingest(Miss(you, mob, BaseTime.AddSeconds(2)));

        var stats = tracker.CurrentEncounter!.GetActor("You");
        Assert.Equal(10, stats.DamageDealt);
        Assert.Equal(BaseTime.AddSeconds(2), stats.LastActionAt);
    }

    [Fact]
    public void EndCurrentEncounterMovesItToCompleted()
    {
        var you = EntityRef.Parse("You");
        var mob = EntityRef.Parse("a rusty golem");
        var tracker = new EncounterTracker();

        tracker.Ingest(Hit(you, mob, 10, BaseTime));
        tracker.EndCurrentEncounter();

        Assert.Null(tracker.CurrentEncounter);
        Assert.Single(tracker.CompletedEncounters);
    }
}
