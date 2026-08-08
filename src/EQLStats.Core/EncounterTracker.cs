using EQLStats.Parser;

namespace EQLStats.Core;

/// <summary>
/// Groups a stream of LogEvents into Encounters, splitting whenever there's a gap longer
/// than the inactivity timeout between combat events. This keeps DPS/HPS from being diluted
/// by downtime (running between fights, AFK, etc).
/// </summary>
public sealed class EncounterTracker
{
    private readonly TimeSpan _inactivityTimeout;
    private readonly List<Encounter> _completed = new();
    private Encounter? _current;

    public EncounterTracker(TimeSpan? inactivityTimeout = null)
        => _inactivityTimeout = inactivityTimeout ?? TimeSpan.FromSeconds(15);

    public IReadOnlyList<Encounter> CompletedEncounters => _completed;
    public Encounter? CurrentEncounter => _current;

    public void Ingest(LogEvent logEvent)
    {
        if (!IsCombatEvent(logEvent)) return;

        if (_current is not null && logEvent.Timestamp - _current.LastActivityAt > _inactivityTimeout)
            EndCurrentEncounter();

        _current ??= new Encounter(logEvent.Timestamp);
        _current.Apply(logEvent);
    }

    public void EndCurrentEncounter()
    {
        if (_current is null) return;
        _completed.Add(_current);
        _current = null;
    }

    private static bool IsCombatEvent(LogEvent logEvent) =>
        logEvent is MeleeHitEvent or MeleeMissEvent or NonMeleeDamageEvent or SpellDamageEvent or HealEvent;
}
