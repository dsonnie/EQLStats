# EQLStats

A real-time stats tracker/overlay for EverQuest Legends, built by parsing the game's text log as it's written.

## Status

Early scaffolding — architecture and MVP feature set (DPS/HPS meter) in progress.

## Architecture

- `src/EQLStats.Parser` — reads raw EverQuest log lines and turns them into strongly-typed events (combat, loot, XP, deaths, etc). No UI or aggregation logic; pure parsing.
- `src/EQLStats.Core` — consumes parsed events and aggregates them into stats (encounters, DPS/HPS windows, sessions).
- `src/EQLStats.Overlay` — WPF app. Tails the live log file and renders an always-on-top overlay driven by `Core`.
- `tests/EQLStats.Tests` — xUnit tests for `Parser` and `Core`, using captured real log lines as fixtures.

## Requirements

- .NET 8 SDK
- Windows (WPF overlay is Windows-only)

## Building

```
dotnet build
```

## Testing

```
dotnet test
```
