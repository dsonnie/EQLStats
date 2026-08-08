using EQLStats.Parser;

namespace EQLStats.Core;

public sealed class Encounter
{
    private readonly Dictionary<string, ActorCombatStats> _actors = new(StringComparer.OrdinalIgnoreCase);

    public DateTime StartedAt { get; }
    public DateTime LastActivityAt { get; private set; }

    public IReadOnlyCollection<ActorCombatStats> Actors => _actors.Values;

    internal Encounter(DateTime startedAt)
    {
        StartedAt = startedAt;
        LastActivityAt = startedAt;
    }

    public ActorCombatStats GetActor(string name) => GetOrAdd(name);

    private ActorCombatStats GetOrAdd(string name)
    {
        if (!_actors.TryGetValue(name, out var stats))
        {
            stats = new ActorCombatStats(name);
            _actors[name] = stats;
        }
        return stats;
    }

    internal void Apply(LogEvent logEvent)
    {
        if (logEvent.Timestamp > LastActivityAt)
            LastActivityAt = logEvent.Timestamp;

        switch (logEvent)
        {
            case MeleeHitEvent hit:
                GetOrAdd(hit.Attacker.Name).RecordDamageDealt(hit.Amount, hit.Timestamp);
                GetOrAdd(hit.Target.Name).RecordDamageTaken(hit.Amount, hit.Timestamp);
                break;

            case SpellDamageEvent spell:
                GetOrAdd(spell.Attacker.Name).RecordDamageDealt(spell.Amount, spell.Timestamp);
                GetOrAdd(spell.Target.Name).RecordDamageTaken(spell.Amount, spell.Timestamp);
                break;

            case NonMeleeDamageEvent nonMelee:
                GetOrAdd(nonMelee.Target.Name).RecordDamageTaken(nonMelee.Amount, nonMelee.Timestamp);
                if (nonMelee.Source is { } source)
                    GetOrAdd(source.Name).RecordDamageDealt(nonMelee.Amount, nonMelee.Timestamp);
                break;

            case HealEvent { Amount: { } amount } heal:
                GetOrAdd(heal.Healer.Name).RecordHealingDone(amount, heal.Timestamp);
                GetOrAdd(heal.Target.Name).RecordHealingReceived(amount, heal.Timestamp);
                break;

            case MeleeMissEvent miss:
                GetOrAdd(miss.Attacker.Name).Touch(miss.Timestamp);
                GetOrAdd(miss.Target.Name).Touch(miss.Timestamp);
                break;
        }
    }
}
