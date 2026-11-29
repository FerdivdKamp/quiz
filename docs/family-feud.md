# Family Feud rehearsal

Open `/host` and `/contestant` on separate devices. Reveal the question, select the face-off winner, and reveal answers or register strikes as the team guesses. At the strike limit the other team can steal: select an unrevealed answer for a successful steal or use the unsuccessful button. If all answers are revealed first, the active team wins.

The host may remove a strike, override the winner before awarding, reveal remaining answers without adding points, and undo actions. Awarding applies the round multiplier exactly once. Proceed to the next round after awarding. Scores can also be adjusted manually.

The round state and undo history currently live in memory: refreshing a browser resynchronizes, but restarting the server resets the game. The game reads the rehearsal round file; the example show configuration and score weighting are not yet wired up. Audio, persistence, final celebrations and the remaining presentation stages are future work.
