# Christmas Gameshow

A local, host-operated gameshow for two teams. The Family Feud and Jeopardy rehearsal games support host-operated play and synchronized contestant displays.

## Requirements

.NET 10 SDK and Node.js 22 or later are needed for development. Packages must be installed before offline operation.

## Run locally

From `src/frontend`, run `npm install` and `npm run build`. From the repository root, run `dotnet run --project src/backend/Gameshow.Api`. Open the address printed by ASP.NET Core, followed by `/host` or `/contestant`. The backend serves the built frontend as a single service. Rebuild after frontend changes.

For frontend development, run the API with `dotnet run --project src/backend/Gameshow.Api --urls http://localhost:5000` and run `npm run dev` in `src/frontend`; open the Vite address. Vite proxies SignalR to port 5000.

To reach the service from another device, bind explicitly, for example `dotnet run --project src/backend/Gameshow.Api --urls http://0.0.0.0:5000`. Find the laptop's IPv4 address with `ipconfig`, connect the tablet to the same trusted network, and open `http://<laptop-ip>:5000/host`. Allow inbound TCP traffic on that port through Windows Firewall on the private network if needed. The host interface has no authentication; use a trusted network.

See [architecture](docs/architecture.md) for decisions and planned boundaries.

## Shared engine checks

Run `dotnet run --project src/backend/Gameshow.Checks` from the repository root to exercise the current engine foundation. The checks also exercise Family Feud rules.

## Try synchronization

Open `/host` and `/contestant` in separate browser windows or devices. Change the presentation stage or adjust a score on the host; connected contestant screens update immediately. Refresh a screen to receive the current session again. Use the host controls to reveal the question, select the face-off winner, reveal answers, register strikes and award the round. The server restores the current session and undo history after a restart. Both hub endpoints are unauthenticated, so anyone on the trusted network who can reach the service can access host controls.

## Rehearsal questions

Three placeholder rounds and a show configuration are in `content/`. See [the content format](docs/content-format.md). The application loads the imported Family Feud round file described below; rebuild the API after editing it. The show configuration is an example and is not loaded yet.

## Session recovery and sound

Each accepted host action is saved in a local, versioned JSON log at `%LOCALAPPDATA%/ChristmasGameshow/session.json` on Windows. The server replays it on startup, including undo history. Set `Gameshow__SavePath` to choose another location. Keep this file private: it contains answer IDs and host actions. The save includes hashes of the game content. If the content or session version changes, the host can start a new session; the previous save is kept beside it as a backup. Invalid or unreadable logs still prevent startup rather than silently losing progress. To start a new show, stop the server and move or rename the saved session file. Keep the old file and matching content if you may want to restore it later.

On the host screen, select **Enable audio** after opening the page and adjust the sound volume. Use **Fullscreen** on the contestant display for the television. Sound plays on the host device. Short original tones accompany live actions; reconnecting or restarting does not replay old cues. Sound and effects are initial placeholders, not the complete presentation system described in the prompt.

To exercise persistence, build the frontend and API, then run `node persistence-check.mjs` from `src/frontend`. The check uses an isolated temporary save.

Getting rid of old session:
`Rename-Item "$env:LOCALAPPDATA\ChristmasGameshow\session.json" "session-oud.json"`

## Jeopardy rehearsal

Choose **Jeopardy** in the host's Quiz dropdown. The host selects a category and point value, reads the clue, then records a team's correct or incorrect response. An incorrect response deducts the clue value and allows the other team to try; a correct response adds the value and reveals the answer. Alternatively, reveal the answer without awarding points, then close the clue to return to the grid. Each team may attempt a clue once. Manual score corrections and undo remain available.

Switching quizzes preserves each game's progress and the shared scores. The Jeopardy board contains placeholder clues from `content/games/jeopardy/rehearsal.json`; it is a basic rehearsal game without Daily Doubles, wagering or timers. Unselected clues and unrevealed answers are not sent to contestant displays.

## Trivia Pursuit rehearsal

Select **Trivia Pursuit** in the host Quiz dropdown. Before rolling, choose the starting team, question limit and the two bonus amounts, then apply any changes. The defaults are 12 questions, 10 points when the winner is ahead or tied on overall score, and 30 points when the winner is behind. The host rolls the six-colour die and marks each answer correct or incorrect. Correct answers keep the turn and earn the colour if it is missing. An incorrect answer passes the turn; if the team already owned that colour, it loses the piece. All six pieces win immediately; otherwise the most pieces at the question limit wins. Equal pieces at the limit result in a tie with no bonus.

The host explicitly awards the winner's bonus; the overall scores at that moment determine which amount applies. The award and die results are saved and can be undone. Select **Start new round** to reset the pies while retaining the configured limit and bonuses. The local placeholder content is in `content/games/trivia/rehearsal.json`. It has only two example questions per category and cycles through them when a category is rolled more often.

## Family Feud-vragen importeren

Met Python 3 (standaardbibliotheek, geen extra pakketten) converteer je een Excelbestand vanaf de projectmap:

```powershell
python tools/import_family_feud.py "question_raw/Family_Feud_Quiz - KF.xlsx" content/games/family-feud/imported.json
```

Het eerste werkblad moet de kolommen `Ronde`, `Vraag`, `Antwoord` en `Punten` bevatten. Herhaal de ronde en vraag op iedere antwoordrij; antwoorden blijven in de volgorde van het werkblad. Iedere ronde krijgt multiplier 1 en maximaal 3 fouten. De importer controleert de gegevens en schrijft pas na een geslaagde controle het JSON-bestand. Rondenamen en antwoordvolgorde bepalen de IDs: wijzig die niet tijdens een lopende sessie. Herbouw de API na het importeren. De applicatie gebruikt het geÃ¯mporteerde bestand; een bestaande opgeslagen sessie met andere inhoud moet eerst worden verplaatst of hernoemd, zoals beschreven bij session recovery.

Test de importer met `python -m unittest discover -s tools -p "test_*.py"`.

