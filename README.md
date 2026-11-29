# Christmas Gameshow

A local, host-operated gameshow for two teams. The Family Feud rehearsal game supports host-operated rounds and synchronized contestant displays.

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

Open `/host` and `/contestant` in separate browser windows or devices. Change the presentation stage or adjust a score on the host; connected contestant screens update immediately. Refresh a screen to receive the current session again. Use the host controls to reveal the question, select the face-off winner, reveal answers, register strikes and award the round. Session state is currently in memory and resets when the service restarts. Both hub endpoints are unauthenticated, so anyone on the trusted network who can reach the service can access host controls.

## Rehearsal questions

Three placeholder rounds and a show configuration are in `content/`. See [the content format](docs/content-format.md). The Family Feud round file is loaded by the application; rebuild the API after editing it. The show configuration is an example and is not loaded yet.
