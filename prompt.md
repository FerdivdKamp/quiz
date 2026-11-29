# Christmas Gameshow – Web Application

## Project objective

Build a modular, interactive gameshow web application for a family Christmas quiz. The application should recreate the atmosphere of a television gameshow through attractive visuals, animations, sound effects and interactive game boards.

The first game format will be inspired by Family Feud. Additional game formats will be introduced later, including potentially:

- Jeopardy
- Who Wants to Be a Millionaire
- Wheel of Fortune
- Other television-inspired gameshows

Focus on the gameshow mechanics, presentation, host controls and technical foundation. Creating actual quiz content is not part of the current scope.

## Physical setup

There are two competing teams:

- Team Online: four participants joining through a video call.
- Team Local: participants physically present at the Christmas gathering.

The application will be operated using two separate devices:

- An Android tablet or laptop for the host.
- A laptop connected to a large television through HDMI for the contestants.

The online participants will see the contestant screen through screen sharing in an external video conferencing application.

Contestants provide their answers verbally. They do not need individual devices, accounts or dedicated input interfaces.

The host controls the entire game.

## Technology stack

Use the following technology stack:

- ASP.NET Core with .NET 10 for the backend.
- SignalR for real-time communication.
- React and TypeScript for the frontend.
- Vite for frontend development and bundling.
- CSS and SVG for styling and animations.
- HTML Audio or Web Audio API for sound effects.

Keep dependencies and infrastructure requirements minimal.

The application should run locally on a Windows laptop and be accessible from other devices on the same local network.

No external cloud services, database, authentication system or internet connection should be required for the gameshow application itself.

For production, serve the compiled frontend from the ASP.NET Core application so that the entire application can run as a single service.

## Application interfaces

Create two separate browser interfaces.

### `/host` – Host interface

The host interface is the control panel for the entire gameshow.

Requirements:

- Optimized for touchscreen interaction on an Android tablet.
- Responsive layout supporting landscape and portrait orientations.
- Large, easily accessible controls.
- Show information that must remain hidden from contestants.
- Display the current game state.
- Provide controls specific to the active game format.
- Allow manual score adjustments.
- Allow the host to undo game actions.
- Allow the host to navigate between questions, rounds and game formats.
- Display the connection status.
- Prevent accidental destructive actions.

Prioritize ease of use. The host should be able to focus on entertaining the participants rather than operating complicated software.

### `/contestant` – Contestant interface

The contestant interface is the public gameshow display.

Requirements:

- Designed primarily for a fullscreen 16:9 television.
- Large, readable typography.
- Attractive gameshow-inspired visuals.
- Smooth transitions and animations.
- Clearly visible scores and team names.
- No visible host controls.
- No hidden answers or other confidential game information delivered to the contestant client.
- Support multiple simultaneously connected contestant displays.
- Automatically synchronize with the current game state when opened or reconnected.
- Provide a fullscreen option and an initial interaction to enable browser audio.

Treat this interface as the television broadcast of the gameshow rather than a conventional website.

## Modular architecture

Design the application so that new gameshow formats can be added without modifying the existing game implementations.

Separate the application into three main areas:

1. Shared gameshow engine.
2. Game-specific modules.
3. Host and contestant presentation layers.

A conceptual directory structure could be:

```text
src/
  backend/
    Gameshow.Api/
    Gameshow.Core/
    Gameshow.Games/
      FamilyFeud/
    Gameshow.Tests/

  frontend/
    src/
      core/
      components/
      hooks/
      games/
        family-feud/
          components/
          HostView.tsx
          ContestantView.tsx
          types.ts
      pages/
        HostPage.tsx
        ContestantPage.tsx
      audio/
      themes/

content/
  shows/
  games/
    family-feud/

docs/
```

Adjust this structure where appropriate. Avoid unnecessary abstraction and overengineering.

### Shared gameshow engine

The shared engine should be responsible for:

- Gameshow sessions.
- Team configuration.
- Overall scores.
- Active game format.
- Active round.
- Game lifecycle.
- Game navigation.
- Real-time state synchronization.
- Connection and reconnection handling.
- Host actions.
- Undo functionality.
- State persistence and recovery.
- Shared timers.
- Shared presentation events.

### Game modules

Each game format should define its own:

- Game configuration.
- Game-specific state.
- Rules.
- Available host actions.
- State transitions.
- Round completion conditions.
- Scoring logic.
- Public contestant state.
- Private host state.
- Host interface.
- Contestant interface.
- Visual theme.
- Animation and sound cues.

Use a game module registry or similar mechanism to resolve the correct backend implementation and frontend views for the active game format.

Do not put Family Feud-specific rules into the shared gameshow engine.

The shared engine should not assume that all games have questions, answers, strikes, buzzers, categories or identical scoring systems.

## State management and communication

Use the backend as the authoritative source of truth.

The host submits commands to the backend. The backend validates these commands, updates the game state and broadcasts the appropriate state changes using SignalR.

The contestant interface must never independently determine scores or game outcomes.

Support separate state projections:

- Private host state.
- Public contestant state.

Never send unrevealed answers to the contestant interface, even if they would only be hidden visually.

Use state snapshots to synchronize clients after connection or reconnection.

Distinguish between persistent game state and transient presentation events, such as:

- Correct-answer sound.
- Incorrect-answer sound.
- Answer reveal animation.
- Round introduction.
- Score animation.
- Confetti.

Reconnecting clients should receive the correct current state without replaying all previous sound effects and animations.

Persist the current session locally so that an application restart does not necessarily mean losing all progress.

## Gameshow lifecycle

Support the following shared presentation stages:

- Welcome screen.
- Team introduction.
- Gameshow introduction.
- Round introduction.
- Active game.
- Round results.
- Overall scoreboard.
- Intermission.
- Final results.
- Winner celebration.

The host determines when the application transitions between these stages.

## First game module: Family Feud

Implement a fully playable game inspired by Family Feud, adapted for two teams and a manually operated host interface.

### Round configuration

Each round contains:

- A question.
- A configurable number of ranked answers.
- A point value for each answer.
- An optional point multiplier.
- A configurable maximum number of incorrect answers, defaulting to three.

Load the game content from JSON configuration files.

Provide a small amount of placeholder content for development and testing only.

### Round flow

Support the following phases:

1. Round introduction.
2. Question reveal.
3. Face-off.
4. Active team selection.
5. Answer guessing.
6. Steal opportunity.
7. Round result.
8. Remaining answer reveal.
9. Transition to the next round.

The host manually determines which team wins the initial face-off.

Do not implement competitive network-based buzzers at this stage because one team participates remotely through a video call.

The active team attempts to guess the hidden answers.

Correct answers are revealed on the game board and their associated points are added to the round's point pool.

Incorrect answers result in a strike.

After three strikes, the opposing team receives an opportunity to steal the accumulated round points.

If the steal is successful, the opposing team receives the accumulated points, including the newly revealed answer.

If the steal is unsuccessful, the original team receives the accumulated points.

If the active team reveals every answer before reaching the maximum number of strikes, it wins the round.

Apply the round multiplier when awarding the round points.

The host should retain the ability to override these outcomes when necessary.

### Family Feud contestant interface

Create a visually polished television-style game board.

The display should include:

- Current question.
- Both team names.
- Both overall team scores.
- Active team indicator.
- Round number.
- Round point multiplier.
- Accumulated round points.
- Numbered hidden answer slots.
- Revealed answers and their point values.
- Strike indicators.

The board should dynamically adapt to the configured number of answers.

Use an original visual identity inspired by classic Family Feud television aesthetics:

- Deep blue backgrounds.
- Gold or illuminated borders.
- Large illuminated answer panels.
- Strong contrast.
- Subtle stage lighting.
- Large score displays.
- Optional Christmas-themed decorative elements.

Avoid copying official logos or relying on copyrighted television assets.

Prioritize a coherent gameshow appearance over a conventional dashboard appearance.

### Animations and visual effects

Implement the following presentation effects:

- Animated question introduction.
- Answer tiles flipping or opening when revealed.
- Correct-answer highlight.
- Large red X overlay for incorrect answers.
- Persistent strike indicators.
- Animated increases in the round point pool.
- Animated transfer of round points to the winning team.
- Active team highlight.
- Steal opportunity announcement.
- Round victory celebration.
- Final winner celebration with confetti.

Animations should feel responsive and purposeful.

The host should be able to skip or interrupt longer animations without corrupting game state.

### Family Feud host interface

Display:

- Current question.
- All available answers and their point values.
- Which answers have already been revealed.
- Active team.
- Current round phase.
- Current strikes.
- Round point pool.
- Overall team scores.

Provide clearly identifiable controls for:

- Reveal question.
- Select face-off winner.
- Select active team.
- Reveal individual answer.
- Register incorrect answer.
- Remove strike.
- Start steal opportunity.
- Register successful steal.
- Register unsuccessful steal.
- Reveal remaining answers without awarding additional points.
- Award round points.
- Manually correct scores.
- Undo last action.
- Skip animation.
- Advance to next round.

Disable actions that are invalid for the current phase where appropriate.

Prevent duplicate answer reveals and duplicate point awards.

Provide an explicit manual override mechanism for exceptional situations.

### Sound effects

Create a reusable sound management system supporting:

- Gameshow introduction.
- Question reveal.
- Correct answer.
- Incorrect answer.
- Answer reveal.
- Steal opportunity.
- Round victory.
- Final victory.
- Background music.
- Countdown sounds.

Use original, procedurally generated or appropriately licensed placeholder sounds.

Do not depend on external audio services.

Provide separate volume controls for music and sound effects.

Sound effects should normally play on the contestant display rather than on the host tablet.

Account for browser autoplay restrictions.

## Scoring architecture

Maintain a shared overall scoreboard across all game formats.

Individual game modules determine how points are earned within their own rules.

Support configurable conversion or weighting of game-specific scores into overall gameshow points. For example, a future Jeopardy round might use much larger internal point values than Family Feud.

Do not require every future game format to use the same internal scoring system.

For now, use a simple configurable multiplier or direct score conversion.

## Content configuration

Separate quiz content from application code.

Use JSON files for:

- Gameshow configuration.
- Team names and colors.
- Game order.
- Game-specific configuration.
- Round configuration.
- Questions and answers.
- Score weighting.

Validate content when loading it and provide clear error messages for invalid configuration.

Include an example gameshow configuration containing only Family Feud rounds.

Do not build a quiz content editor yet.

## Extensibility requirements

The architecture must accommodate future games with substantially different mechanics.

For example:

### Jeopardy

- Interactive category and points grid.
- Question selection.
- Used and unused tiles.
- Correct and incorrect answers.
- Positive and negative scoring.
- Daily Double.
- Optional final wagering round.

### Who Wants to Be a Millionaire

- Four possible answers.
- Progressive prize ladder.
- Final answer confirmation.
- Dramatic answer reveal.
- Lifelines.
- Configurable risk and reward mechanics.

Do not implement these game formats yet.

Use them as architectural reference cases to ensure the shared engine does not become dependent on the Family Feud implementation.

Document how a new game module can be added.

## Reliability and usability

The application will be used during a live family event. Reliability is more important than architectural complexity.

Requirements:

- Recover gracefully from a refreshed browser.
- Recover from temporary network disconnections.
- Preserve the current game when a client disconnects.
- Persist the active session locally.
- Allow the host to correct mistakes.
- Avoid duplicate scoring.
- Preload important game assets.
- Provide meaningful connection status indicators.
- Keep the user interface responsive during animations.
- Avoid requiring internet access for fonts, libraries or other assets.
- Provide a rehearsal mode using placeholder questions.

## Testing

Add automated tests for the shared engine and Family Feud game logic.

Cover at least:

- Correct-answer registration.
- Duplicate answer prevention.
- Incorrect-answer registration.
- Maximum strikes.
- Successful steal.
- Unsuccessful steal.
- Point multipliers.
- Score assignment.
- Duplicate score assignment prevention.
- Revealing remaining answers without awarding points.
- Undo functionality.
- Invalid state transitions.
- Public versus private state projection.
- Session persistence and restoration.

Also provide a manual end-to-end testing checklist for operating the host and contestant pages on separate devices.

## Documentation

Create and maintain:

- `README.md` – Project overview, installation and execution.
- `docs/architecture.md` – Architecture and responsibilities.
- `docs/game-modules.md` – Adding new gameshow formats.
- `docs/family-feud.md` – Family Feud rules and state transitions.
- `docs/event-setup.md` – Laptop, tablet, television and network setup.
- `docs/visual-design.md` – Visual direction, animations and presentation.
- `AGENTS.md` – Development conventions and architectural guidelines.

Include instructions for accessing the locally hosted application from an Android tablet, including local IP addresses, network binding and Windows Firewall considerations.

## Implementation approach

Work incrementally:

1. Establish the project structure and document architectural decisions.
2. Implement the shared gameshow engine.
3. Implement SignalR communication.
4. Create the host and contestant interfaces.
5. Implement Family Feud game logic.
6. Add the interactive Family Feud game board.
7. Add animations and sound effects.
8. Implement persistence, undo and reconnection handling.
9. Add automated tests.
10. Document the setup and extension mechanisms.

Keep the application runnable throughout development.

Make reasonable implementation decisions independently and document significant architectural choices.

Do not implement future game formats, contestant input devices, user accounts, integrated video conferencing or cloud infrastructure at this stage.

## Definition of done

The first version is complete when:

- The application can run locally on a Windows laptop.
- The host can control the game using an Android tablet.
- A separate browser displays the game on a television.
- Both interfaces remain synchronized in real time.
- Two teams can play multiple complete Family Feud rounds.
- Answers, strikes, scores and game phases are presented with appropriate animations and sound effects.
- The host can correct mistakes.
- Refreshing either browser does not interrupt the game.
- Restarting the application allows the previous session to be restored.
- Additional gameshow modules can be introduced without rewriting the shared gameshow engine.
- The application looks and feels like an interactive television gameshow rather than an administrative web application.
