# Audio Design Document (draft)

Version 0.1 · Last reviewed 2026-12-09

Draft level for M1; it is built out in M4. Audio is **event-driven**: `Hadaf.Audio` subscribes to simulation events and never affects the match. Unity's built-in audio is the engine (ADR-001); middleware is considered only if it is free and eligible.

## 1. Event-to-sound table

| Event | Sound layers | Parameters |
|---|---|---|
| `BallTouched` | Foot or head contact + ball shell | Body part, ball speed, surface |
| `ShotTaken` | Strike + crowd intake | Speed, distance to goal |
| `WoodworkHit` | Post or bar clang + crowd "ooh" | Contact speed, part |
| `GoalScored` | Net + crowd roar (home or away bias) + whistle off | Scorer team, score state |
| `FoulCommitted` | Whistle + crowd reaction | Card colour |
| `BallOutOfPlay` | Whistle (restart type) | Restart |
| `OffsideCalled`, `AdvantagePlayed` | Whistle patterns | — |
| `SubstitutionMade`, `InjuryOccurred` | Crowd applause or concern | — |

## 2. Crowd

A state machine drives the crowd bed: calm → building (attack in final third) → chance → eruption or groan → settle. Its intensity is driven by match tension: score difference, time and ball zone. All chants are original.

## 3. Commentary

- Lines are short, original, and recorded or synthesised. They are chosen from events with context tags.
- A line never repeats within a set window (default 10 minutes of match time).
- The system is language-independent: banks are per language, and the language is decided later (GDD §2).
- Foundation level is on-screen captions.

## 4. Mix and loudness targets

| Context | Target | Note |
|---|---|---|
| Integrated loudness (PC/console home) | −24 LUFS ±2 | Common game-industry home-listening target; to be confirmed against the source standard when audio starts (M4) |
| True peak | ≤ −1 dBTP | |
| Buses | Master → Crowd, Ball and body, Whistle, Commentary, UI, Music | Commentary ducks the crowd by 6 dB |

Menu music is original or absent. No licensed music.
