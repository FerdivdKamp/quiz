# Rehearsal content format

The examples in `content/shows/rehearsal.json` and `content/games/family-feud/rehearsal.json` propose the content format for the upcoming game implementation. They are placeholder questions with invented point values, not survey results. The application does not load or validate these files yet; the team names currently shown by the app are configured in code.

## Show file

- `id` is a stable identifier; `title` is the display name.
- `teams` lists each team's unique `id`, display `name`, and CSS hex `color`.
- `games` lists games in play order. Each has a unique `id`, a `format` identifying its module, a `contentFile` path relative to the show file, and a `scoreWeight` applied when converting game points into overall show points. The example uses a weight of 1.

## Family Feud file

- `rounds` lists rounds in play order. Each round has a unique `id`, `question`, positive `multiplier`, positive `maxStrikes`, and an `answers` array.
- Answers are listed in rank order. Each has an `id` unique within its round, display `text`, and a non-negative integer `points` value. The answer count can vary between rounds.
- The round multiplier applies to the accumulated answer points when the round is awarded; the show score weight then converts the awarded game points to overall points.

Keep IDs stable when editing a show in progress. Use valid JSON: strings require double quotes, and trailing commas are not allowed. The rules and loader, including defaults and detailed validation, will be implemented with the Family Feud module.
