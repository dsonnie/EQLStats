# CLAUDE.md

Guidance for agentic coding sessions on this repo.

## Project

EQLStats is a real-time stats tracker/overlay for EverQuest Legends. It tails the game's text log file and turns raw lines into combat/loot/XP stats, displayed in a WPF overlay.

## Architecture

Strict one-way dependency flow, kept for testability:

```
EQLStats.Parser  (raw log line -> typed event, no aggregation, no UI)
      -> EQLStats.Core   (typed events -> aggregated stats: encounters, DPS/HPS, sessions)
            -> EQLStats.Overlay  (WPF: file tailing + rendering, thin as possible)
```

`Parser` and `Core` must stay UI-free and testable without Windows/WPF. Put log-format quirks and parsing edge cases in `Parser`; keep `Core` ignorant of log line formats entirely — it only knows about typed events.

## Testing conventions

- `EQLStats.Tests` covers `Parser` and `Core`.
- Prefer real captured log lines as test fixtures over hand-invented ones — the EQ log format has quirks that are easy to get subtly wrong.
- When adding a new event type to the parser, add the raw sample line(s) that produced it as a comment or fixture, so future changes can be checked against real data.

## Conventions

- Target framework: net8.0 for `Parser`/`Core`/`Tests`, net8.0-windows for `Overlay`.
- Nullable reference types enabled (default from templates) — keep it on, don't suppress warnings with `!` unless truly unavoidable.
