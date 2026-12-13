# outils/reference_checks: reference values for the emote format

This script computes the values of section 6 ("Reference checks") of `docs/FORMAT.md`. For `pouce`, `saluer` and
`groove`, it gives the angle of each segment (the JSON value, before summing along the chain and before the facing
of the character) and the offsets, at a few chosen times. For the Groove, the time first goes through the loop rule.
For `tope` (High five), it gives `poids`, `avance` and `recul` of the `trajet`, for the offerer and for the partner
(section 6.4).

The computation is not rewritten. The script loads the compiled validator (`CUEmotes.Validate.exe`, which contains
the same `EmoteDefinition` class as the mod) and calls its `Temps`, `Angle`, `Deplacement` and `Trajet` functions. It changes
nothing and installs nothing.

## Requirements

- Windows, with Windows PowerShell 5.1 (included in Windows).
- The .NET SDK (to compile the validator once). The validator targets .NET Framework 4.8.

## 1. Compile the validator (Release)

From the root of the repository:

```
dotnet build mod\CUEmotes.Validate -c Release
```

- This compiles only the validator. It does not build the mod and copies nothing into the game.
- The result goes to `mod\CUEmotes.Validate\bin\Release\net48\` (`CUEmotes.Validate.exe` and `Newtonsoft.Json.dll`).
- Compile again whenever `mod\CUEmotes\EmoteDefinition.cs` changes, otherwise the script reads the old code.

## 2. Run the script

From any folder (PowerShell):

```
powershell -NoProfile -ExecutionPolicy Bypass -File outils\reference_checks\reference_checks.ps1
```

- By default, it uses the validator in `mod\CUEmotes.Validate\bin\Release\net48` and the emotes in
  `mod\CUEmotes\emotes`, found relative to the script.
- Other folders: `-Bin <folder of the compiled validator> -Emotes <folder of the JSON files>`.
- The times to compute are in the `$jeux` list at the top of the script, and for `tope` in the list of the last
  part of the script.
- The `elapsed` column uses the decimal separator of your Windows language (for example `0,1` in French). The other
  values always use a dot.

## When to run it again

After any change to the interpolation (`EmoteDefinition.cs`) or to `pouce.json`, `saluer.json`, `groove.json` or `tope.json` (its `trajet`).
If the output changes, update section 6 of `docs/FORMAT.md`.
