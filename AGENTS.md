# Development conventions

- Preserve the host/private and contestant/public state boundary on the server. Never send hidden content to contestant clients.
- Keep format-specific rules, scoring and projections in game modules, not the shared engine.
- Keep content in validated local configuration and avoid network dependencies at runtime.
- Keep the application runnable incrementally and add tests with game logic.
- Ask for explicit approval before deleting existing project files; generated temporary files and build artifacts are excluded.
