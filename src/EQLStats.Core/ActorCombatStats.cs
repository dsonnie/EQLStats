namespace EQLStats.Core;

public sealed class ActorCombatStats
{
    public string Name { get; }

    public long DamageDealt { get; private set; }
    public long DamageTaken { get; private set; }
    public long HealingDone { get; private set; }
    public long HealingReceived { get; private set; }

    public DateTime? FirstActionAt { get; private set; }
    public DateTime? LastActionAt { get; private set; }

    public ActorCombatStats(string name) => Name = name;

    public double DurationSeconds =>
        FirstActionAt is null || LastActionAt is null
            ? 0
            : Math.Max(0, (LastActionAt.Value - FirstActionAt.Value).TotalSeconds);

    public double Dps => DurationSeconds > 0 ? DamageDealt / DurationSeconds : 0;
    public double Hps => DurationSeconds > 0 ? HealingDone / DurationSeconds : 0;

    internal void RecordDamageDealt(int amount, DateTime timestamp)
    {
        DamageDealt += amount;
        Touch(timestamp);
    }

    internal void RecordDamageTaken(int amount, DateTime timestamp)
    {
        DamageTaken += amount;
        Touch(timestamp);
    }

    internal void RecordHealingDone(int amount, DateTime timestamp)
    {
        HealingDone += amount;
        Touch(timestamp);
    }

    internal void RecordHealingReceived(int amount, DateTime timestamp)
    {
        HealingReceived += amount;
        Touch(timestamp);
    }

    internal void Touch(DateTime timestamp)
    {
        FirstActionAt ??= timestamp;
        LastActionAt = timestamp;
    }
}
