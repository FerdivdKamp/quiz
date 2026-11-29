# Architecture decisions

## Scope of this increment

The repository contains a runnable ASP.NET Core static host and a React/TypeScript Vite shell with separate host and contestant routes. The shell is deliberately a starting point: it does not yet implement a session, SignalR, persistence, or game rules.

## Boundaries

- **Shared engine** owns session lifecycle, teams, overall scores, navigation, undo, persistence and synchronization. Its contracts must not assume questions or answers.
- **Game modules** own format-specific configuration, validation, transitions, scoring and separate public and private projections. A registry will resolve modules by format ID. The Family Feud module will be the first implementation.
- **Presentation** selects the appropriate host and contestant views by format ID. The backend is authoritative; clients submit commands and render snapshots.
- **Content** lives in local JSON files, validated at load time, separate from application code.

## State and delivery

SignalR will send private host snapshots and separately constructed public contestant snapshots. Hidden answers must never be included in the public projection. Reconnection receives the current snapshot; transient animation and audio events are delivered separately and are not replayed. The current session will be persisted locally and restored on restart. Commands and score awards must be validated server-side; undo will restore an earlier authoritative state.

## Deployment

Vite builds static files into the API's `wwwroot`; ASP.NET Core serves the SPA and its two routes. The service requires no cloud infrastructure at runtime. Dependencies and build tools are needed during development/build only. Local network exposure is opt-in through ASP.NET Core URL binding.

## Next increments

Implement the shared engine and format registry before SignalR and Family Feud mechanics. Add tests with those behaviors, and document operational setup and extension points as they become concrete.

## Shared engine foundation

`Gameshow.Core` contains an in-memory session with immutable shared snapshots, teams, manual score changes, host-selected presentation stages, game/round selection, and undo of shared actions. The registry rejects duplicate format IDs and resolves registered modules without knowing their rules. Stage selection is intentionally host-directed; game-specific transition validation belongs in each module. The module interface is a minimal registration seam and will grow when game behavior is implemented.

The session currently requires its caller to serialize access. Undo covers shared actions only; coordinated game-state undo, score-award deduplication, persistence, projections and client synchronization remain future work. The SignalR coordinator now connects shared state to the browser.

## SignalR foundation

Separate host and contestant hubs deliver explicitly constructed host and public snapshots. The contestant hub exposes no commands. A single coordinator serializes connection snapshots and shared commands, including their broadcasts, to prevent missed or reordered updates. The browser reconnects automatically and receives a new snapshot on every connection; it does not replay presentation events. There are no game-specific secrets or transient events yet. Hub separation is a data boundary, not authentication: the host endpoint is accessible to anyone who can reach it. The session remains in memory, and the existing undo covers shared state only.
