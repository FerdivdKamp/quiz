---
name: import-family-feud
description: Convert Excel (.xlsx) workbooks into Family Feud question JSON for the Christmas Gameshow. Use when asked to validate a Family Feud workbook, convert it to JSON, or refresh the game's imported rounds.
---

# Import Family Feud questions

Run from the Quiz repository root. The existing `tools/import_family_feud.py` takes the workbook and output JSON as positional arguments and uses only the Python 3 standard library.

- Use the workbook the user specifies. For a sample run, use `question_raw/Family_Feud_Quiz - KF.xlsx`. If the workbook is unspecified, check `question_raw/` for the intended source and ask if several are plausible.
- Use the requested output path. When the user asks to update the game's rounds, write to `content/games/family-feud/imported.json`, which the API copies into its build output. For validation or preview, pass a temporary output path.
- The first worksheet needs the headers `Ronde`, `Vraag`, `Antwoord`, and `Punten`. Repeat the round label and question on each answer row. Use plain values and non-negative integer points. The importer groups rows by round label and preserves answer order. Keep round labels and answer order stable when retaining IDs matters.

Example for refreshing the game's rounds from the sample workbook:

```powershell
python tools/import_family_feud.py "question_raw/Family_Feud_Quiz - KF.xlsx" "content/games/family-feud/imported.json"
```

Check the exit code. On failure, report the importer's worksheet, cell, or row diagnostic when available. On success, parse the output and report the round count, total answer count, and output path.

After updating the game's JSON, mention that the API needs a rebuild to pick up the file. A saved session with different content may require a new session. See the session recovery instructions in the repository README and preserve saved state unless the user asks to change it.
