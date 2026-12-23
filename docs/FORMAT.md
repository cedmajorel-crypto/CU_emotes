# CU Emotes emote format, created by heuryus

- Mod page: https://www.nexusmods.com/scavprototype/mods/971
- Format version: **1.1** (1.0 + the `Tail` segment, section 4.8, `sons`, section 10.3, and `yeuxFermes` on solo
  emotes, section 10.4; read from CU Emotes 1.4)
- This document describes the format as CU Emotes 1.3.0 reads it, plus section 4.8 (CU Emotes 1.4). Source
  references (`file:line`) point to the public CU Emotes repository at version 1.3.0, paths from its root, so anyone
  can check them; section 4.8 names the methods instead, until 1.4 is published.

## How to read this document

The document has two levels.

- **Part A, core format** (sections 1 to 6): what every implementation must read to show an emote correctly. An
  implementation written from Part A only reproduces the reference values of section 6.
- **Part B, CU Emotes extensions** (sections 7 to 12): fallbacks when a limb is missing, sprite edits, game
  routines and phrases, aimed gestures, two-player emotes. Their exact behaviour is described, but another
  implementation may choose to support them or not. Each extension section says what happens if it is not
  supported.
- **Part C** (sections 13 to 15): evolution of the format, behaviours that are not specified yet, planned changes.

Words used for rules:

- **must**: the CU Emotes validator rejects the file otherwise, or the emote breaks;
- **should**: recommended;
- **not specified**: what CU Emotes 1.3.0 does today is not part of the format and may change; do not rely on it
  (section 14).

# Part A. Core format

## 1. Overview

- One emote = one JSON file in the `emotes` folder of the mod. Adding an emote means adding a file, with no code
  change.
- Files are read in the order of their file names, compared character by character after converting to upper case
  (`StringComparer.OrdinalIgnoreCase`, `mod/CUEmotes/EmoteLibrary.cs:46-47`). This is not a dictionary order: for
  example `_` and accented letters come after `Z`. This order breaks ties in the wheel (`ordre`) and decides which
  file wins when two files have the same `id`.
- Every file goes through the same validator, `EmoteDefinition.Valider()` (`mod/CUEmotes/EmoteDefinition.cs:231-375`),
  then the image check (`EmoteLibrary.cs:55`, `:90-96`). If one of them returns an error, the file is skipped and
  the error is written to the log. The rest of the emotes still load.
- The same checks run at build time in the tool `CUEmotes.Validate` (`mod/CUEmotes.Validate/Program.cs:26-58`). A
  rejected file makes the build fail.
- The validator also checks the extension fields of Part B. Another implementation **should** reject the same files,
  even when it does not support an extension, so that a file works in both or in neither.
- Field names are in French. They are part of the format: keep them exactly as written here, with the same case.

### Vocabulary

| Word | Meaning |
|---|---|
| segment | one limb of the character (for example `UpArmF`, the upper front arm) |
| chain | a list of attached segments, from parent to child (for example arm > forearm > hand) |
| key | one array `[time, value...]`; the mod interpolates between keys |
| offerer | in a two-player emote, the player who chose the emote |
| accepter, target | in a two-player emote, the player who accepted the offer |

### Units

| Quantity | Unit |
|---|---|
| time | seconds, from the start of the emote |
| angle | degrees |
| offset | game pixels: 1 pixel of the limb sprite, converted with the `pixelsPerUnit` of that sprite (8 if the limb has no sprite, `EmoteOverlay.cs:64-67`) |
| distance between characters | game units (world units of Unity) |
| sorting order | integer, larger = drawn more in front |

## 2. Reading the JSON

**Write strict JSON, with the type given in the tables of this document, even where the current reader would
accept something else.** Another implementation may use a stricter reader.

- Numbers must be finite (no `NaN` or `Infinity`). An "integer" field must hold a whole number, written without a
  decimal point or exponent (`1`, not `1.0` or `1e3`): the current reader refuses `1.0` and `1e3` ("not a valid
  integer") and skips the whole file. Integer fields: `ordre`, `ordreCorps`, `devant`, `segmentsMin`, `passages`,
  and the entries of `ordres`, `ordresSiSeul` and `repli.ordres`.
- No comments, no trailing commas, no duplicate keys, field names with the exact case.
- Values from a list of choices are case-sensitive: `"a_deux"`, not `"A_deux"` (rejected). The same for `action`
  and `vise`, and for the language keys of `nom`, `phrases` and `phrasesCible` (`"en"` is not `"EN"`)
  (`EmoteDefinition.cs:45-46`, `:241-242`, `:252`, `:381-382`).
- Write `null` only where this document allows it (entries of `decalages`, `ordres`, `ordresSiSeul` and
  `repli.ordres`). Elsewhere, leave the field out: what an explicit `null` does is not specified (section 14).

How the current reader behaves (Newtonsoft.Json 13 with default settings, `EmoteLibrary.cs:52`,
`CUEmotes.Validate/Program.cs:33`):

- **Unknown fields are ignored.** An older CU Emotes reads a newer file and skips the fields it does not know.
  Other implementations **should** do the same.
- **Missing fields** take the default values listed in the tables. A field written as `null` is not a missing
  field: never write `null`, except in the lists `decalages`, `ordres`, `ordresSiSeul` and `repli.ordres`
  (section 14).
- **A value that cannot be converted to the field type makes the whole file fail**, and the emote is skipped. For
  example a decimal number in an integer field (`"ordre": 1.5`), text in a number field (`"duree": "abc"`), or an
  object where a number is expected.
- **Some wrong types are converted without any message.** Do not rely on this:
  - a number written as text (`"duree": "2"`) is read as a number;
  - `"true"` or `"false"` written as text is read as a boolean;
  - a number where text is expected (`"id": 5`) is read as the text `"5"`.
- **The reader is also more tolerant than JSON.** Do not rely on this either:
  - field names are matched without case (`"Duree"` is read as `duree`);
  - comments (`//`, `/* */`) and trailing commas are accepted;
  - with a duplicate key, the last value wins.

## 3. Core fields

"Required" means the validator rejects the file without it. "Default" is the value used when the field is absent.
Short file names are in `mod/CUEmotes/`, except `Program.cs` (`mod/CUEmotes.Validate/`). A reference without a file
name (`:52`) points to the last file named before it in the same cell or paragraph; in a table cell that names no
file, it points to `EmoteDefinition.cs`.

### 3.1 Emote (top level)

| Field | Type | Unit | Required | Default | Rules | Source |
|---|---|---|---|---|---|---|
| `id` | string | | yes | | not empty; must be unique among all files (the second file with the same `id`, in the order of section 1, is skipped). Compared with case: `Pouce` and `pouce` are two different ids. Spaces inside are allowed, but not at the start or the end, and the id must not contain `=`, `\`, `"`, `'`, `[`, `]`, a tab or a line break: the id is a key of the mod's config file, and the mod skips such a file at load (the validator does not check it, section 14) | `:32`, `:233`; `EmoteLibrary.cs:15`, `:63-71`; `Program.cs:24`, `:45` |
| `nom` | string, or object `{ "language": "name" }` | | no | file name without `.json` | object values must be strings. Display: a plain string is used for every language. An object: active game language, then `"EN"`, then the first non-empty name, then the file name. Empty or blank names are skipped | `:35`, `:40-51`, `:234-239`; `EmoteLibrary.cs:62` |
| `duree` | number | s | yes | 0 (rejected) | must be > 0 | `:59`, `:240` |
| `boucle` | bool | | no | `false` | `true` = the emote repeats until stopped (section 4.7) | `:56` |
| `debutBoucle` | number | s | no | 0 | only with `boucle: true`; must be ≥ 0 and ≤ `duree` − 0.1 | `:57`, `:246-248` |
| `chaines` | array of chains | | yes, unless `action` (section 10) is set | empty | at least one chain when there is no `action` | `:64`, `:244-245` |
| `images` | array of images | | no | empty | section 3.6 | `:65`, `:323-332` |
| `ordreCorps` | integer | | no | 0 | 0 to 40; added to the sorting order of every limb of the character (section 4.4) | `:72`, `:349` |
| `ordre` | integer | | no | 1000 | place in the wheel, smaller = first; ties keep the file order | `:53`; `EmoteLibrary.cs:83-85` |
| `touche` | string | | no | none | a Unity `KeyCode` name (`J`, `K`, `F5`...), case ignored. An unknown name gives no key; it is not an error. A number (`106` or `"106"`) is also read, as the numeric value of `KeyCode`: write the name instead. This is only the default key: once the config file of the mod exists, its `[Keys]` section decides | `:58`; `EmoteLibrary.cs:69-71`, `:100-104` |
| `icone` | string | | no | none | PNG file name in the `emotes` folder, shown in the wheel (24×24 px recommended). The file must exist. If it is missing, the wheel shows the name and the log has a warning; the 1.3.0 validator does not reject the file (section 15) | `:52`; `EmoteIcons.cs:27-36` |
| `formatVersion` | string | | no | `"1.0"` | the version of this format that the file follows: `"1.1"` when it uses the `Tail` segment (section 4.8). Never a reason to skip a file: a reader loads a newer version and ignores what it does not know. The validator warns about an unknown value, or about `Tail` without `"1.1"` | `EmoteDefinition.cs` (`FormatVersion`, `AvertissementFormat`) |

Top-level fields of the extensions (Part B): `type`, `partenaire`, `attente`, `phrasesCible`, `yeuxFermes`,
`egaliserEpaules`, `accepteurMarche` (section 12), `action`, `phrases`, `phraseDelai`, `sons` (section 10), `sprites`
(section 9).

Warning (not an error): if `duree` is more than 0.5 s after the last key of `cles`, `enveloppe` or `decalages`, the
log says that nothing moves at the end (`:216-228`).

### 3.2 Chain (`chaines[]`)

| Field | Type | Unit | Required | Default | Rules | Source |
|---|---|---|---|---|---|---|
| `segments` | array of segment names | | yes | | not empty, no `null` entry (section 14); parent first (section 4.3). Each name should be one of the 15 names of section 4.1: the validator does not check the names, and an unknown name is a missing limb at run time | `:130`, `:251` |
| `angles` | array of segment animations | | yes | | exactly one entry per segment | `:151`, `:270-277` |
| `absolu` | bool | | no | `false` | angles relative to the body instead of added to the game pose (section 4.2) | `:139`; `EmotePlayer.cs:888-895` |
| `enveloppe` | array of keys `[t, value]` | s, 0..1 | no | 1 at all times | at least 1 key (not checked by the 1.3.0 validator, section 14); scales the oscillations of the chain (section 4.6). Range 0..1 is recommended (not checked yet, section 15) | `:150`, `:278-282` |
| `decalages` | array of offsets or `null` | | no | none | exactly one entry per segment; `null` = no offset for that segment | `:152`, `:283-294` |
| `ordres` | array of integers or `null` | | no | none | exactly one entry per segment. Each integer is the **absolute** sorting order of that segment during the emote (it replaces the game order, it is not added to it); `null` = keep the game order. Section 4.4 | `:153`, `:295-296`; `EmotePlayer.cs:622-649` |

Chain fields of the extensions (Part B): `indispensable`, `complet`, `mainLibre`, `repli`, `segmentsMin`,
`ordresSiSeul` (section 8), `vise`, `caresse`, `trajet`, `preparation` (section 11).

### 3.3 Segment animation (`angles[]`)

| Field | Type | Unit | Required | Default | Rules | Source |
|---|---|---|---|---|---|---|
| `cles` | array of keys `[t, angle]` | s, degrees | yes | | at least 1 key; 2 numbers per key; times never decrease (two keys may have the same time, section 4.5) | `:185`, `:274-276`, `:400-410` |
| `oscillation` | object | | no | none | section 3.4 | `:186` |

### 3.4 Oscillation

Added on top of the key angle, see section 4.6 for the exact formula.

| Field | Type | Unit | Default | Meaning | Source |
|---|---|---|---|---|---|
| `amplitude` | number | degrees | 0 (no oscillation) | | `:191` |
| `frequence` | number | cycles per second | 0 | | `:192` |
| `debut` | number | s | 0 | no oscillation before this time | `:193` |
| `amorce` | number | s | 0 | ramp-up time of the amplitude; 0 or less = no ramp | `:194` |
| `retard` | number | s | 0 | phase delay (the hand follows the forearm) | `:195` |

No field of `oscillation` is validated.

### 3.5 Offset (`decalages[]`)

| Field | Type | Unit | Required | Rules | Source |
|---|---|---|---|---|---|
| `cles` | array of keys `[t, x, y]` | s, pixels, pixels | yes | at least 1 key; 3 numbers per key; times never decrease | `:200`, `:290-292` |

`x` points toward the front of the character (the mod multiplies it by the facing), `y` points up. The offset moves
the segment in world axes; the segments after it in the chain follow (section 4.3, `EmotePlayer.cs:877-884`).

### 3.6 Image (`images[]`)

A PNG stuck on a segment during the emote. No emote of CU Emotes 1.3.0 uses images yet.

| Field | Type | Unit | Required | Default | Rules | Source |
|---|---|---|---|---|---|---|
| `fichier` | string | | yes | | PNG in the `emotes` folder; the file must exist. The mod and the build tool check it for the top-level `images` only (section 14) | `:205`, `:328`; `EmoteLibrary.cs:90-96`; `Program.cs:40-44` |
| `segment` | string | | yes | | carrying segment. If it is a segment of a chain, the image goes on the limb that this chain really animates (section 8.4). Otherwise the limb is found by name (section 4.1). Not found: the image is skipped | `:206`, `:329`; `EmotePlayer.cs:485`, `:488-490`; `EmoteOverlay.cs:23-27` |
| `decalage` | `[x, y]` | pixels | no | `[0, 0]` | where the **centre** of the PNG goes, from the segment pivot, in the segment frame | `:207`, `:330`; `EmoteOverlay.cs:35-37`, `:76` |
| `rotation` | number | degrees | no | 0 | in the segment frame | `:208`; `EmoteOverlay.cs:38` |
| `devant` | integer | | no | 2 | added to the sorting order of the segment, as it is after `ordres` and `ordreCorps` (section 4.4) | `:210`; `EmoteOverlay.cs:46` |
| `teinte` | string | | no | `"segment"` | reserved, currently ignored: the image always takes the material and colour of the segment | `:209`; `EmoteOverlay.cs:43-49` |

- 1 pixel of the PNG = 1 pixel of the game (`EmoteOverlay.cs:64-77`).
- The image is a child of the segment: it follows its position, its rotation and the mirroring of the character
  (`EmoteOverlay.cs:34`).

## 4. Core conventions

### 4.1 The 15 segments

The game character has 15 limbs. All of them are direct children of the `Body` object (flat hierarchy): the
chain order in the JSON is what makes children follow their parent (measured in game; `LimbReport.cs` writes this table to the log).

| Index | Name | Attached to | Game sorting order |
|---|---|---|---|
| 0 | `Head` | `UpTorso` | 50 |
| 1 | `UpTorso` | `DownTorso` | 20 |
| 2 | `DownTorso` | body | 10 |
| 3 | `UpArmF` | `UpTorso` | 150 |
| 4 | `DownArmF` | `UpArmF` | 160 |
| 5 | `HandF` | `DownArmF` | 170 |
| 6 | `UpArmB` | `UpTorso` | −50 |
| 7 | `DownArmB` | `UpArmB` | −60 |
| 8 | `HandB` | `DownArmB` | −40 |
| 9 | `ThighF` | `DownTorso` | 100 |
| 10 | `CrusF` | `ThighF` | 90 |
| 11 | `FootF` | `CrusF` | 80 |
| 12 | `ThighB` | `DownTorso` | −10 |
| 13 | `CrusB` | `ThighB` | −20 |
| 14 | `FootB` | `CrusB` | −30 |

- `Up` = upper part, `Down` = lower part, `Crus` = shin.
- `F` = front side: the limb drawn in front of the torso, on the camera side. `B` = back side, drawn behind the
  torso. The game mirrors the character when it turns, so `F` stays the camera side whatever the facing.
- Segments are found by name. If a character has no limb with that name, the mod uses the limb at the standard
  index above (`EmotePlayer.cs:67`, `:342-353`). A limb that is not found, or that was torn off, is a missing limb.
- A character can miss limbs. CU Emotes then shortens, replaces or skips chains (section 8). An implementation that
  does not support section 8 should at least skip a chain whose first segment is missing.

### 4.2 Angles

- **Sign.** A positive angle turns the segment counterclockwise when the character faces right. When the character
  faces left, the mod multiplies every angle by −1, like the game does, so the gesture is mirrored
  (`EmotePlayer.cs:843-845`, `:887`).
  - For a segment that hangs down (arms), positive = the free end moves **forward**.
  - For a segment that points up (`UpTorso`, `Head`), positive = it leans **backward** (head up). Negative = it
    leans forward.
- **Relative to the parent.** Inside one chain, the rotation of segment `i` is the sum of the angles of segments
  `0` to `i` (`EmotePlayer.cs:862`, `:887`). So each angle in the JSON is relative to the previous segment of the
  same chain.
- **First segment of a chain.** Chains do not know each other: the first segment of a chain is never relative to
  another chain, neither for its angle nor for its position (section 4.3). For example, in the Groove, the upper arm
  is relative to the body, not to `UpTorso` (`EmotePlayer.cs:888-894`).
- **What 0 means** depends on `absolu`:
  - `absolu: false` (default): the angle is **added to the pose that the game animation gives at that frame**
    (breathing, looking at the mouse...). 0 = no change from the game pose. `EmotePlayer.cs:895`.
  - `absolu: true`: the cumulative angle is the angle of the segment **relative to the body**. 0 = the segment has
    the same rotation as the body. For the arms, that is hanging straight down. `EmotePlayer.cs:888-894`.
- Aimed chains (section 11) compute some angles themselves when they have a target.
- The tail (`Tail`) follows the same sign rule; what 0 means for it is in section 4.8.

### 4.3 Order of operations, each frame

`EmotePlayer.cs:839-898`:

1. The game computes its own pose.
2. `t` = time in the keys (section 4.7).
3. For each chain, in file order:
   1. before moving anything, the mod notes where the joint of each segment (from the 2nd on) is, in the frame of
      the previous segment, as the game posed it (`:855-856`);
   2. then for each segment, from parent to child:
      1. **from the 2nd segment on**: stick the segment back on that joint of the previous segment, which may
         already have moved (`:871-875`). **The 1st segment is not moved back**: it stays at its own joint, where
         the game put it, even if another chain moved its parent (`:867-870`). This is why the Groove gives the
         arms an offset: so the shoulders follow the leaning torso;
      2. move it by its offset (`decalages`), converted from pixels to world units with the sprite pixels per unit;
         `x` is multiplied by the facing (+1 right, −1 left) (`:877-884`);
      3. turn it around its joint by the cumulative angle, or set it to that angle relative to the body if `absolu`
         (`:886-895`).

Segments that are in no chain keep the game pose.

### 4.4 Sorting order

`EmotePlayer.cs:507-517`, in this order, when the emote starts:

1. `ordres` (section 3.2): each integer is the absolute order of the segment. The mod shifts the segment **and
   everything drawn on it** (clothes, temporary sprites) by the difference with its current order
   (`EmotePlayer.cs:622-649`).
2. `ordreCorps` (section 3.1): every limb of the character, and everything drawn on it, is shifted by this value
   (`EmotePlayer.cs:654-673`). The limbs keep their order between them; the whole character passes in front of
   another one. A segment with an `ordres` value therefore ends at that value + `ordreCorps`.
3. `images` (section 3.6): order of the segment at this moment + `devant`.

At the end of the emote, every shift is removed (`EmotePlayer.cs:675-696`).

### 4.5 Interpolation between keys (S curve)

`EmoteDefinition.cs:466-487`. For a key list and a time `t`:

- at or before the first key: the value of the first key;
- after the last key: the value of the last key;
- otherwise, take `k` = the first key with `t ≤ t1` (its time `t1`, its value `v1`), and the key before it (time
  `t0`, value `v0`):
  - `x = (t − t0) / (t1 − t0)`, clamped to 0..1;
  - `s = x³ × (x × (6x − 15) + 10)` — the "smootherstep" curve: speed and acceleration are 0 at both ends;
  - value = `v0 + (v1 − v0) × s`.
- **Two keys with the same time** make an instant step. At exactly that time, the value is the one of the earlier
  key; just after it, the interpolation starts from the later key. Example: `[[0, 0], [1, 10], [1, 50], [2, 0]]`
  gives 10 at `t` = 1, and about 50 at `t` = 1.0001.

The same function is used for `cles` (angles), `decalages` (x and y separately) and `enveloppe`.
All computations use 32-bit floats (C# `float`).

### 4.6 Full angle of a segment

`EmoteDefinition.cs:439-451`:

```
angle(t) = interpolate(cles, t)
if oscillation exists and amplitude != 0 and t >= debut:
    env    = interpolate(enveloppe, t)          (1 if no enveloppe)
    ramp   = smootherstep((t - debut) / amorce)  (1 if amorce <= 0; smootherstep clamps to 0..1)
    angle += env * amplitude * sin((t - debut - retard) * frequence * 2π) * ramp
```

### 4.7 Time and loops

`EmoteDefinition.cs:414-419`, `EmotePlayer.cs:149`. `elapsed` = seconds since the emote started.

- No loop: `t = elapsed`. The emote ends when `elapsed ≥ duree`. The game pose comes back at once, with no blend
  (`EmotePlayer.cs:753`): the last keys should bring every value back to 0 (all existing emotes do).
- Loop: while `elapsed < duree`, `t = elapsed`. After that,
  `t = debutBoucle + (elapsed − debutBoucle) mod (duree − debutBoucle)`. The part before `debutBoucle` is an intro,
  played once.
- The validator checks that a loop closes: for each segment, the full angle (section 4.6, oscillation included) at
  `debutBoucle` and at `duree` must differ by at most 0.5°, and the offset by at most 0.05 px on x and on y
  (`EmoteDefinition.cs:308-321`). `trajet` (section 11) is not part of this check.

### 4.8 The tail (`Tail`, format 1.1)

The three playable characters have a tail. It is not one of the 15 limbs: it is a separate object attached to
`DownTorso`, drawn behind it, and the game turns it every frame by itself (it trails behind when the character
moves, and goes back to about **+24°** from `DownTorso` when the character stands still, in 1 to 3 s).

- **One segment, alone in its chain:** `"segments": ["Tail"]`. A chain that mixes `Tail` with limbs is rejected.
- **Fields used:** `angles` (one entry), `absolu`, `enveloppe`, `indispensable`. The fields `vise`, `trajet`,
  `preparation`, `repli`, `decalages`, `ordres`, `ordresSiSeul` and `mainLibre` are rejected on a `Tail` chain.
  `images` and `sprites` (section 9) cannot target `Tail`.
- **Sign:** as section 4.2, mirrored when the character faces left. The tail points backward, so a positive angle
  moves its tip **down**, a negative angle moves it **up**.
- **What 0 means:**
  - `absolu: false` (default): the angle is added to the angle the game gives the tail at that frame. 0 = the tail
    moves as without the emote.
  - `absolu: true`: the angle of the tail **relative to the body**. 0 = in line with the body; the game's resting
    angle is about +24° plus the lean of `DownTorso`.
- **End of the emote:** the mod stops setting the angle; the game turns the tail back from the last angle of the
  emote to its own angle, smoothly.
- **Missing tail:** a character without a tail (none today, maybe a modded one) treats `Tail` as a missing limb: the
  chain is skipped, or the emote is refused if the chain is `indispensable` (section 8.3).
- **Older readers:** CU Emotes 1.3 and older do not know `Tail`: they skip the chain as a missing limb and play the
  rest of the emote. Because a chain was skipped, they also apply the `ordresSiSeul` of the other chains (section
  8.3, step 8): avoid `ordresSiSeul` in an emote that has a `Tail` chain. The 1.3 validator accepts the file.
- Write `"formatVersion": "1.1"` in a file that uses `Tail`.

Example (Groove: a light sway of ±6° on top of the game angle, tip up in the first pose, down in the second):

```json
{
  "segments": ["Tail"],
  "angles": [
    { "cles": [[0, 0], [0.4, -6], [0.55, -6], [0.9, 6], [1.05, 6], [1.4, -6]] }
  ]
}
```

Source: `EmotePlayer.cs` (`TrouverQueue`, `QueueAvant`, `QueueApres`, the `EstQueue` case of `Resoudre`),
`Patches.cs` (`TailScriptPatch`), `EmoteDefinition.cs` (`EstQueue`, `Valider`).

## 5. Examples

Fields of Part B are marked "(ext)" in the comments. The comments are written after each file, because JSON does not
allow comments.

### 5.1 Simple solo: Thumbs up (`pouce.json`)

```json
{
  "id": "pouce",
  "nom": { "EN": "Thumbs up", "fr-FR": "Pouce levé", "zh-CN": "竖大拇指" },
  "duree": 3.0,
  "chaines": [
    {
      "segments": ["UpArmF", "DownArmF", "HandF"],
      "indispensable": true,
      "complet": true,
      "mainLibre": true,
      "repli": { "segments": ["UpArmB", "DownArmB", "HandB"], "ordres": [null, 130, 140], "mainLibre": true, "decalageSprites": [0, -1] },
      "angles": [
        { "cles": [[0, 0], [0.25, 80], [2.6, 80], [3.0, 0]] },
        { "cles": [[0, 0], [0.25, 40], [2.6, 40], [3.0, 0]] },
        { "cles": [[0, 0], [0.25, 15], [2.6, 15], [3.0, 0]] }
      ]
    }
  ],
  "sprites": [
    {
      "segment": "HandF",
      "fichier": "pouce_patch.png",
      "position": [4, 1],
      "auto": { "position": [4, 1], "taille": [3, 4] }
    }
  ]
}
```

- Core: one chain, the front arm. Angles: no `absolu`, so they are added to the game pose. The arm rises in 0.25 s
  (upper arm +80° forward, forearm +40° more, hand +15° more), holds until 2.6 s, then comes back to 0 at 3.0 s.
- (ext, section 8) The arm must be whole (`complet`) and the hand must be empty (`mainLibre`), otherwise the emote is
  refused (`indispensable`). If the front arm cannot play, the back arm is used (`repli`); its forearm and hand are
  drawn at orders 130 and 140, so they pass in front of the torso.
- (ext, section 9) During the emote, the hand sprite is a copy with a thumb. If `pouce_patch.png` is missing, a
  3×4 px block is drawn at (4, 1). On the back hand (fallback), the patch is moved 1 px down (`decalageSprites`).

### 5.2 Loop: Groove (`groove.json`)

The file is long (5 chains); here is its structure, then one chain in full.

- `"boucle": true`, `"debutBoucle": 0.4`, `"duree": 1.4`: intro from 0 to 0.4 s (rest pose → pose A), then a
  1.0 s cycle repeated until stopped: A at 0.4 s, B at 0.9 s, A again at 1.4 s.
- All chains use `"absolu": true`: the pose does not depend on where the mouse is.
- Chains: `UpTorso > Head` (body sway), front arm, back arm, front leg, back leg.
- The arms have an offset on their first segment (`decalages`), so the shoulders follow the leaning torso
  (section 4.3).
- (ext, section 8) The front arm has the back arm as fallback, drawn at the front orders 150/160/170. If the front
  arm chain falls back on the back arm, the separate back arm chain is skipped.

The front leg chain:

```json
{
  "segments": ["ThighF", "CrusF", "FootF"],
  "absolu": true,
  "angles": [
    { "cles": [[0, -5.8], [0.4, 32.5], [0.55, 32.5], [0.725, 16.3], [0.9, -5.8], [1.05, -5.8], [1.225, 16.3], [1.4, 32.5]] },
    { "cles": [[0, -62.8], [0.4, -84.1], [0.55, -84.1], [0.725, -83.8], [0.9, -62.8], [1.05, -62.8], [1.225, -83.8], [1.4, -84.1]] },
    { "cles": [[0, 103.2], [0.4, 51.2], [0.55, 51.2], [0.725, 84.6], [0.9, 103.2], [1.05, 103.2], [1.225, 84.6], [1.4, 51.2]] }
  ]
}
```

- The keys at 0 s are the standing pose measured in game, so the intro starts without a jump.
- Each value at 1.4 s equals the value at 0.4 s: the loop closes, as the validator requires.
- The keys at 0.725 and 1.225 s are in-between poses. They keep the foot on the ground during the transitions.

### 5.3 Two-player: Hug (`calin.json`)

```json
{
  "id": "calin",
  "nom": { "EN": "Hug", "fr-FR": "Câlin", "zh-CN": "拥抱" },
  "type": "a_deux",
  "ordre": 2010,
  "boucle": true,
  "debutBoucle": 0.5,
  "duree": 2.0,
  "phrases": {
    "EN": ["I needed that.", "Mmh.", "We'll make it.", ""],
    "fr-FR": ["J'en avais besoin.", "Mmh.", "On va s'en sortir.", ""],
    "zh-CN": ["我正需要这个。", "嗯。", "我们会撑过去的。", ""]
  },
  "yeuxFermes": true,
  "ordreCorps": 25,
  "egaliserEpaules": true,
  "chaines": [
    {
      "segments": ["UpTorso", "Head"],
      "absolu": true,
      "angles": [
        { "cles": [[0, 0], [0.5, -15], [2.0, -15]] },
        { "cles": [[0, 0], [0.5, -10], [2.0, -10]] }
      ]
    },
    {
      "segments": ["UpArmF", "DownArmF", "HandF"],
      "indispensable": true,
      "complet": true,
      "mainLibre": true,
      "vise": "dos",
      "caresse": { "amplitude": 12, "passages": 2, "hauteur": 0.3, "ecart": 1.3, "cote": 1.0, "hauteurMax": 1.0 },
      "repli": { "segments": ["UpArmB", "DownArmB", "HandB"], "ordres": [null, 130, 140], "mainLibre": true },
      "angles": [
        { "cles": [[0, 0], [0.5, 60], [2.0, 60]] },
        { "cles": [[0, 0], [0.5, 40], [2.0, 40]] },
        { "cles": [[0, 0], [2.0, 0]] }
      ]
    },
    {
      "segments": ["UpArmB", "DownArmB", "HandB"],
      "complet": true,
      "mainLibre": true,
      "vise": "dos",
      "caresse": { "amplitude": 10, "passages": 2, "hauteur": 0.1, "ecart": 1.0, "cote": 0.9, "hauteurMax": 1.0 },
      "angles": [
        { "cles": [[0, 0], [0.5, 60], [2.0, 60]] },
        { "cles": [[0, 0], [0.5, 40], [2.0, 40]] },
        { "cles": [[0, 0], [2.0, 0]] }
      ]
    }
  ],
  "partenaire": {
    "boucle": true,
    "debutBoucle": 0.5,
    "duree": 2.0,
    "chaines": [ "... same 3 chains as above ..." ]
  }
}
```

The `partenaire` block in the real file repeats the 3 chains above exactly. They are shortened here; the
shortened line is not valid JSON.

- Core: a loop with a 0.5 s entry, then a 1.5 s cycle. Both characters lean forward (torso −15°, head −10° more),
  relative to the body. `ordreCorps` 25: the offerer's whole body is drawn in front of the partner.
- (ext, section 12) Two-player, looping: the hug lasts until one player stops it. `partenaire` has the same
  `boucle`, `debutBoucle` and `duree`, as required; the accepter does the same gesture, aimed at the offerer.
  `egaliserEpaules`: the taller one crouches. `yeuxFermes`: the offerer closes the eyes too.
- (ext, section 11) Both arms aim at the partner's back (`vise: "dos"`), the front arm at the far edge (`cote` 1.0),
  the back arm near it (0.9). During each cycle, each forearm lifts twice (`passages` 2). The walker stops when the
  torso pivots are 1.3 units apart (`ecart` of the first aimed chain), or closer if the arm is too short. The two
  characters' positions may differ by at most 1 unit in height.
- (ext, section 10) One phrase is drawn at random when the gesture starts; `""` = silence.
- For a two-player emote with `attente`, `trajet` and `vise: "rencontre"`, see `tope.json` (High five).

## 6. Reference checks

These values let another program check that it reads the format exactly like CU Emotes. They were computed by
calling the mod's own compiled code (`EmoteDefinition.Temps`, `.Angle`, `.Deplacement` and `.Trajet` in the
`CUEmotes.Validate` build), on the emote files of CU Emotes 1.3.0. All of them are printed by
`outils/reference_checks/reference_checks.ps1`.

- `elapsed` = seconds since the start; `t` = time in the keys after the loop rule (section 4.7).
- Angles are the **per-segment JSON values** (section 4.6), in degrees, before summing along the chain and before
  multiplying by the facing. The rotation shown on screen for segment `i` is the sum of segments `0..i`.
- Values are rounded to 3 decimals. A reader using 32-bit floats should match within 0.001. An implementation
  written from Part A only, with 64-bit floats, gave exactly the values of 6.1 to 6.3.
- The angles of aimed chains with a target are not included: they depend on where the characters are.

### 6.1 Thumbs up (`pouce.json`), front arm

| elapsed | t | UpArmF | DownArmF | HandF |
|---|---|---|---|---|
| 0 | 0 | 0.000 | 0.000 | 0.000 |
| 0.1 | 0.1 | 25.395 | 12.698 | 4.762 |
| 0.125 | 0.125 | 40.000 | 20.000 | 7.500 |
| 0.25 | 0.25 | 80.000 | 40.000 | 15.000 |
| 1.0 | 1.0 | 80.000 | 40.000 | 15.000 |
| 2.8 | 2.8 | 40.000 | 20.000 | 7.500 |
| 3.0 | 3.0 | 0.000 | 0.000 | 0.000 |

Check by hand at 0.1 s: `x = 0.4`, `s = 0.4³ × (0.4 × (2.4 − 15) + 10) = 0.31744`, `80 × 0.31744 = 25.395`.

### 6.2 Wave (`saluer.json`), front arm (keys + oscillation + envelope)

| elapsed | t | UpArmF | DownArmF | HandF |
|---|---|---|---|---|
| 0 | 0 | 0.000 | 0.000 | 0.000 |
| 0.2 | 0.2 | 94.818 | −9.482 | 0.000 |
| 0.35 | 0.35 | 150.000 | −15.000 | 0.000 |
| 0.5 | 0.5 | 154.938 | −10.062 | 6.742 |
| 0.75 | 0.75 | 144.122 | −20.878 | 2.757 |
| 1.0 | 1.0 | 148.436 | −16.564 | −17.383 |
| 2.8 | 2.8 | 55.969 | −9.485 | −2.956 |
| 3.0 | 3.0 | 0.000 | 0.000 | 0.000 |

At 0.35 s the oscillation starts (`debut` 0.35) with a value of 0, so only the keys count. At 3.0 s the envelope
is 0.

### 6.3 Groove (`groove.json`), all chains (loop)

Chains in file order: torso and head; front arm (offset on `UpArmF`, in pixels `(x; y)`); back arm (offset on
`UpArmB`); front leg; back leg.

| elapsed | t | UpTorso | Head | UpArmF | off UpArmF | DownArmF | HandF | UpArmB | off UpArmB | DownArmB | HandB |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 0 | 0 | 0.000 | 0.000 | 0.000 | (0.000; 0.000) | 0.000 | 0.000 | 0.000 | (0.000; 0.000) | 0.000 | 0.000 |
| 0.2 | 0.2 | −17.500 | 10.000 | 0.000 | (2.500; −1.650) | 45.000 | 0.000 | −51.500 | (2.500; −1.650) | 42.500 | 0.000 |
| 0.4 | 0.4 | −35.000 | 20.000 | 0.000 | (5.000; −3.300) | 90.000 | 0.000 | −103.000 | (5.000; −3.300) | 85.000 | 0.000 |
| 0.65 | 0.65 | −29.943 | 17.472 | −14.904 | (4.305; −2.478) | 89.276 | 0.000 | −88.096 | (4.305; −2.478) | 85.724 | 0.000 |
| 0.725 | 0.725 | −27.000 | 16.000 | −51.500 | (3.900; −2.000) | 87.500 | 0.000 | −51.500 | (3.900; −2.000) | 87.500 | 0.000 |
| 1.0 | 1.0 | −35.000 | 20.000 | −103.000 | (5.000; −3.300) | 85.000 | 0.000 | 0.000 | (5.000; −3.300) | 90.000 | 0.000 |
| 1.4 | 0.4 | −35.000 | 20.000 | 0.000 | (5.000; −3.300) | 90.000 | 0.000 | −103.000 | (5.000; −3.300) | 85.000 | 0.000 |
| 1.65 | 0.65 | −29.943 | 17.472 | −14.904 | (4.305; −2.478) | 89.276 | 0.000 | −88.096 | (4.305; −2.478) | 85.724 | 0.000 |
| 2.4 | 0.4 | −35.000 | 20.000 | 0.000 | (5.000; −3.300) | 90.000 | 0.000 | −103.000 | (5.000; −3.300) | 85.000 | 0.000 |

| elapsed | t | ThighF | CrusF | FootF | ThighB | CrusB | FootB |
|---|---|---|---|---|---|---|---|
| 0 | 0 | −5.800 | −62.800 | 103.200 | 24.700 | −74.700 | 96.400 |
| 0.2 | 0.2 | 13.350 | −73.450 | 77.200 | 24.700 | −74.700 | 96.400 |
| 0.4 | 0.4 | 32.500 | −84.100 | 51.200 | 24.700 | −74.700 | 96.400 |
| 0.65 | 0.65 | 22.260 | −83.910 | 72.313 | 37.216 | −81.780 | 79.839 |
| 0.725 | 0.725 | 16.300 | −83.800 | 84.600 | 44.500 | −85.900 | 70.200 |
| 1.0 | 1.0 | −5.800 | −62.800 | 103.200 | 55.700 | −76.700 | 32.300 |
| 1.4 | 0.4 | 32.500 | −84.100 | 51.200 | 24.700 | −74.700 | 96.400 |
| 1.65 | 0.65 | 22.260 | −83.910 | 72.313 | 37.216 | −81.780 | 79.839 |
| 2.4 | 0.4 | 32.500 | −84.100 | 51.200 | 24.700 | −74.700 | 96.400 |

Loop rule check: at `elapsed` = 1.4 (= `duree`), `t = 0.4 + (1.4 − 0.4) mod 1.0 = 0.4`; at 1.65, `t = 0.65`; at
2.4, `t = 0.4`.

### 6.4 High five (`tope.json`), `trajet` of the front arm (extension, section 11)

`poids`, `avance` and `recul` depend only on `t`. Offerer: the front arm chain of `chaines`; partner: the front arm
chain of `partenaire` (its first key has `poids` 0).

| t | offerer `poids` | `avance` | `recul` | partner `poids` | `avance` | `recul` |
|---|---|---|---|---|---|---|
| 0 | 1.000 | 0.000 | 0.000 | 0.000 | 0.000 | 0.000 |
| 0.2 | 1.000 | 0.000 | 0.000 | 0.606 | 0.000 | 0.000 |
| 0.35 | 1.000 | 0.000 | 0.000 | 1.000 | 0.000 | 0.000 |
| 0.45 | 1.000 | 0.204 | 0.000 | 1.000 | 0.204 | 0.000 |
| 0.52 | 1.000 | 1.000 | 0.000 | 1.000 | 1.000 | 0.000 |
| 0.6 | 1.000 | 1.000 | 0.461 | 1.000 | 1.000 | 0.461 |
| 0.66 | 1.000 | 1.000 | 0.500 | 1.000 | 1.000 | 0.500 |
| 0.8 | 1.000 | 1.000 | 0.500 | 1.000 | 1.000 | 0.500 |
| 1.15 | 0.500 | 1.000 | 0.500 | 0.500 | 1.000 | 0.500 |
| 1.4 | 0.000 | 1.000 | 0.500 | 0.000 | 1.000 | 0.500 |

Checks by hand: at 0.45 s the segment 0.35 → 0.52 ends on a key with `courbe` 1, `x = 0.1 / 0.17 = 0.588`,
`x³ = 0.204`. At 0.6 s (`courbe` 2), `x = 0.08 / 0.14 = 0.571`, `1 − (1 − x)³ = 0.921`, `recul = 0.5 × 0.921 = 0.461`.
Partner at 0.2 s (`courbe` 0), `x = 0.571`, `x² × (3 − 2x) = 0.606`.

# Part B. CU Emotes extensions

## 7. About the extensions

- Each section of Part B is optional for another implementation. Supporting it means doing exactly what the section
  says.
- An implementation that does not support an extension must still accept its fields (and should validate them,
  section 1): a file that uses them stays valid.
- Each section ends with "If not supported": what the emote looks like without the extension.

## 8. Missing limbs and fallbacks

### 8.1 Fields (in a chain)

| Field | Type | Default | Rules | Source |
|---|---|---|---|---|
| `indispensable` | bool | `false` | if this chain (and its fallback) cannot play, the emote is refused | `:159`; `EmotePlayer.cs:212-219` |
| `complet` | bool | `false` | all segments must be present: no shortened chain. Also applies to the fallback | `:160`; `EmotePlayer.cs:293`, `:190` |
| `mainLibre` | bool | `false` | the hand of the chain must not hold an item. Also applies to the fallback | `:161`; `EmotePlayer.cs:299`, `:190` |
| `repli` | object | none | other limbs used when the chain cannot play (section 8.2) | `:162`, `:299-307` |
| `segmentsMin` | integer | 0 | if the chain is shortened below this number of segments, the fallback is used when it has more | `:165`; `EmotePlayer.cs:194-204` |
| `ordresSiSeul` | array of integers or `null` | none | exactly one entry per segment; absolute orders used instead of `ordres` when another chain of the emote is skipped (section 8.3, step 8) | `:169`, `:297-298`; `EmotePlayer.cs:245-254` |

### 8.2 Fallback (`repli`)

Other limbs that play the same chain (for example the back arm when the front hand is missing). The fallback uses
the same `angles`, `decalages`, `enveloppe`, `absolu` and aimed fields as the chain.

| Field | Type | Required | Default | Rules | Source |
|---|---|---|---|---|---|
| `segments` | array of segment names | yes (if `repli` is present) | | same number of entries as the chain, same order | `:175`, `:301-302` |
| `ordres` | array of integers or `null` | no | none | same number of entries as the chain. When the fallback plays, these orders **replace** the chain's `ordres` (absent = game order for every segment) | `:176`, `:303-304`; `EmotePlayer.cs:226` |
| `mainLibre` | bool | no | `false` | the fallback hand must be free (the chain's `mainLibre` also applies) | `:177`; `EmotePlayer.cs:190` |
| `decalageSprites` | `[x, y]` | no | none | pixels, added to the positions of the `sprites` edits (section 9) of the chain's segment names, when the fallback plays | `:180`, `:305-306`; `EmotePlayer.cs:519-525` |

### 8.3 Which limbs play

When the emote starts, for each chain in file order (`EmotePlayer.cs:175-257`):

1. **Try the chain's segments** in order (`EmotePlayer.cs:282-305`). At the first missing limb (section 4.1): if it
   is the first segment, or if the chain is `complet`, the chain **cannot play**; otherwise the chain is
   **shortened** to the segments before it. Then, with `mainLibre`, if one of the kept hands holds an item, the
   chain cannot play.
2. If the chain cannot play and has a `repli`: try the fallback segments the same way, with the chain's `complet`,
   and with `mainLibre` = the chain's `mainLibre` or the fallback's (`:188-193`).
3. If the chain is shortened below `segmentsMin` and has a `repli`: try the fallback; it replaces the chain if it
   has more segments (`:194-204`).
4. If one of the chosen limbs is already animated by an earlier chain, this chain is skipped (`:205-211`).
   Example: the Groove front arm falls back on the back arm, so the separate back arm chain is skipped.
5. If the chain still cannot play: refused emote if it is `indispensable`, otherwise the chain is skipped
   (`:212-223`).
6. Sorting orders: the fallback's `ordres` if the fallback plays, otherwise the chain's `ordres` (`:226`).
7. If no chain can play, the emote is refused (`:239-243`). An emote without chains (`action`, section 10) is not
   refused for this.
8. If at least one chain was skipped: every chain that plays **its own segments** (not its fallback) and has
   `ordresSiSeul` uses `ordresSiSeul` instead of `ordres` (`:245-254`). This brings the back arm in front when it is
   the only arm left.

During the emote (`EmotePlayer.cs:141-147`): if an animated limb is lost, the emote stops; if an item is taken in a
hand of a chain that needs `mainLibre`, the emote stops.

### 8.4 Segment names of `images` and `sprites`

When the emote starts, each segment name of a chain is linked to the limb that really plays it
(`EmotePlayer.cs:485`). So when a chain plays its fallback, an image or a sprite edit on `HandF` goes on the
fallback limb (for example `HandB`). Names that are in no playing chain are looked up as in section 4.1
(`EmotePlayer.cs:488-494`).

**If not supported:** play each chain with the limbs that are present, and skip a chain whose first segment is
missing (section 4.1). Emotes that need a fallback (a missing front hand, for example) then play less or nothing.

## 9. Sprite edits (`sprites[]`)

During the emote, the sprite of a segment (in practice a hand) is replaced by an edited copy (for example a hand with the thumb up).
Coordinates are pixels of the original sprite, origin at the bottom left, `y` up.

| Field | Type | Required | Rules | Source |
|---|---|---|---|---|
| `segment` | string | yes | segment whose sprite is replaced (name linked as in section 8.4); only some sprites can be edited, see below | `:99`, `:338` |
| `fichier` | string | `fichier` or `auto` | PNG pasted on the copy, if the file exists. The validator does not check that it exists | `:100`, `:339` |
| `position` | `[x, y]` | yes with `fichier` | where the bottom left corner of the PNG goes | `:101`, `:340` |
| `auto` | `{ "position": [x, y], "taille": [w, h] }` | `fichier` or `auto` | block drawn when the PNG is absent; `taille` values ≥ 1 | `:102`, `:105-109`, `:341-342` |

Behaviour (`mod/CUEmotes/SpriteModifier.cs`):

- **Only sprites of 6×4, 6×6 or 5×4 pixels from the game's own texture are edited** (in practice, the hands)
  (`:89-94`, `:141-160`). The name of the segment is not checked, only the size and the texture of its sprite. Any
  other sprite, for example a hand changed by a skin mod, is kept (a warning is logged) and the gesture still plays.
- The edit is also skipped on a prosthetic limb (`:72-77`), a missing limb (`:78-82`), and a hand that holds an
  item (`:83-88`).
- The patch is the PNG `fichier` if the file exists, otherwise the `auto` block, otherwise nothing (`:215-233`).
  Positions and sizes are rounded to whole pixels (`:219`, `:224-225`).
- Pasting: pixels of the patch with alpha > 127 replace the pixels of the copy; the others are ignored (no
  half-transparency) (`:247`). A patch outside the sprite enlarges the copy; the pivot stays at the same place on
  screen (`:235-259`).
- `auto` block: a rectangle filled with the most frequent opaque colour of the hand, outlined with its darkest
  opaque colour, without outline on the side that faces the hand (`:269-300`).
- With a fallback, `repli.decalageSprites` is added to `position` and `auto.position` (`:49-63`).
- If something else changes the sprite during the emote (the game, a skin mod), the edit is dropped for this emote
  (`:110-121`). At the end, the original sprite comes back (`:123-138`).

**If not supported:** the gesture plays without the edit (no thumb). CU Emotes does the same on sprites it does not
recognise.

## 10. Game routines and phrases

### 10.1 Game routine (`action`)

| Field | Type | Default | Rules | Source |
|---|---|---|---|---|
| `action` | string | none | `"ebrouer"` (the game's shake off water) or `"asseoir"` (the game's sitting). `"asseoir"` needs `boucle: true` | `:63`, `:242-243` |

- The game routine starts with the emote (`EmotePlayer.cs:501-505`). An emote with `action` may have no chains:
  the game then animates the character itself. The refusal rules of each routine (fur, water, delay) are in
  `EmoteActions.cs`.

**If not supported:** an emote with `action` and no chains shows nothing; an implementation should not list it.

### 10.2 Phrases

| Field | Type | Unit | Default | Rules | Source |
|---|---|---|---|---|---|
| `phrases` | object `{ "language": [strings] }` | | none | each list not empty, strings only; `""` = silence | `:87`, `:345`, `:386-397` |
| `phraseDelai` | number | s | 0 | ≥ 0 and < `duree`; delay between the start of the emote and the phrase | `:90`, `:348` |

- Language: the list of the active game language, then the `"EN"` list, then nothing. Unlike `nom`, there is no
  fallback on another language (`EmoteDefinition.cs:378-384`).
- When the emote starts, one string of the list is drawn at random; `""` means the character stays silent. It is
  shown in the game's speech bubble, after `phraseDelai` (`EmotePlayer.cs:415-431`).
- `phrasesCible` (two-player): section 12.2.

**If not supported:** no speech bubble.

### 10.3 Sounds (`sons`, format 1.1)

| Field | Type | Unit | Default | Rules | Source |
|---|---|---|---|---|---|
| `sons` | array of `{ "t": number, "son": string }` | | none | no `null` entry; `t` ≥ 0 and < `duree`; `son` not empty | `EmoteDefinition.cs` (`Sons`, `Valider`) |
| `sons[].t` | number | s | 0 | time after the start of the emote | |
| `sons[].son` | string | | | name of the sound. Known in CU Emotes 1.4: `"bark"` (the game's bark, as with the bark key) | `EmoteDefinition.SonsConnus` |

```json
"sons": [{ "t": 0.1, "son": "bark" }, { "t": 0.7, "son": "bark" }]
```

- Each sound plays once, when its time has passed. In a loop, only during the first pass (`EmotePlayer.cs`,
  `JouerSons`).
- Every machine that shows the emote plays the sound for that character, like the other parts of the emote. With
  Casualties Together, the other player hears it once: Together only sends the bark of the bark key, not a bark
  made by an emote. A player on CU Emotes 1.3 or older hears nothing.
- `"bark"` follows the game's rules: no bark less than 0.5 s after the previous one (or after eating), and none
  while the character is out of breath (low stamina). Space two barks by 0.6 s or more.
- **An unknown sound name is not an error**, unlike the other lists of choices (section 13, rule 4): the file
  loads, that sound is skipped, and the validator and the mod's log give a warning. New sounds can then be added
  later without older readers rejecting the emote.

**If not supported:** silence; the emote plays the same.

### 10.4 Closed eyes on a solo emote (`yeuxFermes`, format 1.1)

`yeuxFermes: true` (section 12.2) also works on a solo emote: the character keeps the eyes closed during the whole
emote, on every machine that shows it (`EmotePlayer.cs`, `Suivre`). CU Emotes 1.3 reads the field but uses it only
for two-player emotes.

**If not supported:** the eyes stay open.

## 11. Aimed gestures

In a two-player emote, the arm of a chain goes to a point on the partner, computed each frame.

### 11.1 Fields (in a chain)

| Field | Type | Unit | Required | Default | Rules | Source |
|---|---|---|---|---|---|---|
| `vise` | string | | no | none | `"tete"`, `"dos"` or `"rencontre"`; needs ≥ 2 segments; `"rencontre"` is allowed only in the top-level `chaines` of an emote that has a `partenaire` block, and inside the `partenaire` block; it is refused in `attente`, even when the emote has a `partenaire` (the check looks at the block itself) | `:136`, `:252-254` |
| `caresse` | object | | no | none | section 11.2; only read on aimed chains | `:149` |
| `trajet` | array of keys `[t, poids, avance, recul]` or `[t, poids, avance, recul, courbe]` | s, 0..1, 0..1, game units | no | none | only with `vise`; at least 2 keys; first key at exactly 0, last key at `duree` (±0.001 s); `poids`, `avance` and `recul` in 0..1 (so `recul` is at most 1 game unit); `courbe` 0, 1, 2 or 3; all keys have the same length as the first one | `:146`, `:255-267` |
| `preparation` | `[forward, up]` | fraction of arm length | no | `[0.25, 0.85]` | exactly 2 numbers; only used with `trajet` | `:148`, `:268`; `EmotePlayer.cs:1002` |

### 11.2 Settings (`caresse`)

| Field | Type | Unit | Default | Meaning | Source |
|---|---|---|---|---|---|
| `amplitude` | number | degrees | 8 | how far the forearm lifts during the hold (section 11.4) | `:114` |
| `passages` | integer | | 3 | number of lifts during the hold (minimum 1) | `:115`; `EmotePlayer.cs:1038` |
| `hauteur` | number | | 0.65 | `tete`, `dos`: 0 = bottom of the target sprite, 1 = top (clamped 0..1). `rencontre`: margin in game units above the lower head | `:117`; `EmoteDuo.cs:660`, `:701` |
| `ecart` | number | game units | 4.5 | wanted horizontal gap when the gesture starts (clamped 0.3..6); what it is measured between: section 12.4 | `:120`; `EmoteDuo.cs:795-799` |
| `cote` | number | | 0.25 | `tete`: 0 = near edge of the head, 0.5 = middle (clamped 0..0.5). `dos`: up to 1 = far edge (the back). `rencontre`: half gap between the palms, game units (minimum 0) | `:123`; `EmoteDuo.cs:661`, `:701` |
| `hauteurMax` | number | game units | 2 | largest vertical distance between the positions of the two characters (clamped 0.2..2); section 12.4 | `:125`; `EmoteDuo.cs:802-806` |

With `vise: "rencontre"`, always give `caresse` with `hauteur` and `cote`: the values used when they are absent are
not specified (section 14).

### 11.3 When the aim applies

- A chain aims only when it has a target: in the offerer's `chaines` and in `partenaire` of a two-player emote,
  once the gesture has started (`EmotePlayer.cs:861`). Anywhere else (solo emote, `attente`), or before a target
  exists, the `angles` keys play as usual.
- With a target (`EmotePlayer.cs:861`, `:878-895`):
  - the rotations of the 1st and 2nd segments are computed to reach the point; every later segment (the hand)
    gets the same rotation as the 2nd: the hand follows the forearm;
  - these rotations are **added to the game pose**, whatever `absolu` says; the `angles` keys are not used;
  - the `decalages` still apply.

### 11.4 Arm angles and weight

`EmotePlayer.cs:987-1074`.

- Arm lengths: shoulder joint → elbow joint, and elbow joint → centre of the hand sprite (if there is no hand: the
  forearm is as long as the upper arm) (`:964-982`).
- Shoulder–elbow–hand form a triangle, elbow down. If the point is out of reach, the arm points straight at it
  (`:1006-1016`).
- **Weight** of the aimed pose (0 = game pose, 1 = aimed pose), with a smoothstep curve `x² × (3 − 2x)`
  (`:1024-1031`):
  - without loop: entry length = `min(0.4 s, duree / 3)`; the weight goes 0 → 1 during the entry, stays at 1, then
    goes 1 → 0 during the last "entry length" seconds;
  - in a loop with `debutBoucle > 0.05`: the entry lasts `debutBoucle`, then the weight stays at 1 (no exit);
  - in a loop with `debutBoucle ≤ 0.05`: not specified (section 14);
  - with `trajet`: the weight is `poids` (section 11.5).
- **Lift** (`:1033-1041`): without `trajet`, with a `caresse` block, during the hold (from the end of the entry,
  length `duree − 2 × entry`, or `duree − entry` in a loop, and only if it is longer than 0.05 s):
  `forearm += amplitude × 0.5 × (1 − cos(2π × phase))`, with
  `phase = (t − entry) / hold × max(1, passages)`. The forearm goes from 0 up to `amplitude` and back to 0,
  `passages` times; it never goes below 0. "Up" is upward on both facings.

### 11.5 Steps (`trajet`)

- Between two keys, the curve is chosen by `courbe`, the 5th value of the key that **ends** the segment (the 5th
  value of the first key is never used) (`EmoteDefinition.cs:423-437`). `x` is as in section 4.5:

| `courbe` | Curve |
|---|---|
| 0 (or absent) | `x² × (3 − 2x)` (smoothstep) |
| 1 | `x³` — accelerates until the key (hit) |
| 2 | `1 − (1 − x)³` — fast start, then slows down (recoil) |
| 3 | `x` — constant speed |

- `poids`: weight of the aimed pose. `avance`: 0 = raised hand, 1 = aimed point. `recul`: game units back, toward the
  back of the character, after the hit (`EmotePlayer.cs:998-1005`):
  - raised hand = shoulder + (`facing × preparation[0] × L`, `preparation[1] × L`), with `L` = arm length;
  - point = raised hand + (aimed point − raised hand) × `avance`, then moved `recul` units back.
- Reference values: section 6.4.

### 11.6 Aimed points

`EmoteDuo.cs:644-714`:

- `tete`: on the partner's head sprite (limb 0). Height `caresse.hauteur` (0 = bottom, 1 = top), width
  `caresse.cote` (0 = edge on the side of the one who aims, 0.5 = middle).
- `dos`: on the partner's `UpTorso` sprite (limb 1), same rules, `cote` up to 1 (far edge = the back).
- `rencontre`: one point shared by both characters. x = middle of both shoulders, minus `cote` on the side of each
  character; y = top of the lower head + `hauteur`, capped at what each arm reaches at 92 % of its length.

**If not supported:** play the `angles` keys, as CU Emotes does when there is no target.

## 12. Two-player emotes

### 12.1 Roles

- `type: "a_deux"`: choosing the emote plays nothing at first. It makes an **offer**, shown as an icon above the
  offerer.
- The top-level `chaines` are the **offerer's** gesture.
- `partenaire` (optional) is the **accepter's** gesture. Without it, the accepter only closes the eyes and may say
  `phrasesCible` (head pat). `EmoteDefinition.cs:67-69`; `EmoteDuo.cs:303-315`.
- `attente` (optional) is the offerer's pose while the offer is open, then while waiting (high five: hand up).
  It is replaced by the two-player gesture when the gesture starts. `EmoteDefinition.cs:81-83`.

### 12.2 Fields (top level)

| Field | Type | Default | Rules | Source |
|---|---|---|---|---|
| `type` | string | `"solo"` | `"solo"` or `"a_deux"` (two-player) | `:54`, `:241` |
| `partenaire` | emote object | none | only with `type: "a_deux"`; section 12.3 | `:69`, `:362-373` |
| `attente` | emote object | none | only with `type: "a_deux"`; section 12.3 | `:83`, `:352-361` |
| `phrasesCible` | like `phrases` (section 10.2) | none | only with `type: "a_deux"` and no `partenaire`; phrases of the target, chosen like `phrases` (timing with `phraseDelai`: section 14) | `:89`, `:345-347`; `EmoteDuo.cs:315` |
| `yeuxFermes` | bool | `false` | the offerer also closes the eyes (the target always does). On a solo emote: section 10.4 | `:74`; `EmoteDuo.cs:336-338` |
| `egaliserEpaules` | bool | `false` | needs `partenaire`; the taller character crouches until both shoulders are at the same height, computed on each machine | `:75-77`, `:350` |
| `accepteurMarche` | bool | `false` | needs `partenaire`; the accepter walks and the offerer waits | `:78-80`, `:351` |

### 12.3 Validator rules for the blocks

`EmoteDefinition.cs:345-373`:

- `partenaire` is a full emote object, validated with the same rules, but: `type` absent or `"solo"`, no nested
  `partenaire`, no `attente`, and the same `boucle`, `debutBoucle` and `duree` as the emote (±0.001 s). Its `id` is
  optional (default: `<id>.partenaire`).
- `attente` is a plain gesture: `type` absent or `"solo"`, no `partenaire` or `attente`, and it must have
  `boucle: true`. Its own `duree` is free. Its `id` is optional (default: `<id>.attente`).
- In both blocks, `nom`, `touche`, `icone` and `ordre` are accepted but not used. Their `phrases` and `phraseDelai`
  are used.
- `phrasesCible` only without `partenaire` (put `phrases` inside `partenaire` instead).
- Errors inside the blocks are prefixed: `partenaire: ...`, `attente: ...`.

### 12.4 Offer and placement

- The offer lasts 8 s; there must be 5 s between two offers of the same player (`EmoteOffre.cs:29-30`).
- Another player within 9 units accepts (right click on the icon, or the accept key) (`EmoteOffre.cs:33`). The
  offerer's machine decides: the first acceptance wins (`EmoteOffre.cs:23-24`, `:421`).
- **Who walks.** By default the offerer walks to the target with the normal game walk. With
  `accepteurMarche: true`, the accepter walks and the offerer waits. Each machine only moves its own player's
  character; the coop mod copies positions to the others. Nothing is teleported (`EmoteDuo.cs:10-12`).
- **Limits** (`EmoteDuo.cs:29-31`, `:89-99`): the horizontal distance between the offerer and the target may be at
  most 5 units more than the arm reach of the offerer (1.5 units if the arm cannot be measured); this uses the
  offerer's arm even with `accepteurMarche` (`EmoteOffre.cs:397`, `:446`); the vertical distance between the positions of the two characters must be at most `caresse.hauteurMax` (it compares
  where they stand, not how tall they are); the placement is given up after 3 s.
- **Distance.** The walker stops at the gap `caresse.ecart` of the first chain of the top-level `chaines` that has
  both `vise` and `caresse` (`EmoteDuo.cs:686-692`, `:795-799`). If no chain has both, the gap is 4.5 and the height
  limit 2. The gap is measured (`EmoteDuo.cs:187-213`):
  - `tete`: between the centres of the two heads;
  - `dos` or `rencontre` with a `partenaire` block: between the pivots of the two `UpTorso`;
  - `dos` without `partenaire`: from the walker's shoulder to the aimed point.

  If the arm is too short for this gap, the walker stops where the hand still reaches the point with the arm at
  99 % of its length.
- `ecart` and `hauteurMax` are read from the top-level `chaines` only. In `partenaire`, `hauteur` and `cote` are used
  for the accepter's own aim.

### 12.5 Synchronisation

- When the walker is in place, its machine sends a "depart" (start) message to the other players and starts the
  gesture at once (`EmoteOffre.cs:470-491`). Every other machine starts it when the message arrives
  (`EmoteOffre.cs:519-550`). On each machine, the offerer's gesture and the `partenaire` gesture start at the same
  moment (`EmoteDuo.cs:284-314`), and both use that machine's own clock. So the start differs between machines by
  the network delay.
- The message also carries a start tick (`depart`: the coop mod's shared tick + 15, about 0.5 s ahead;
  `EmoteOffre.cs:35`, `:474-477`, `:486-489`). It is **not used yet**: the receiver only writes it to the log
  (`EmoteOffre.cs:527-528`) and does not wait for it.
- This is why `partenaire` must have the same `duree`, `boucle` and `debutBoucle`: the two gestures run on the same
  timeline.
- The aimed point is recomputed each frame on each machine, from the characters it displays.
- The pair is one unit: if one of the two moves, jumps or falls, or if the partner gesture cannot start, the
  gesture stops for both (`EmoteDuo.cs:19`, `:303-312`).
- Network messages are not part of the file format. They are listed in `EmoteNet.cs:11-18` and
  `EmoteOffre.cs:15-20`.

**If not supported:** an implementation should not list emotes with `type: "a_deux"`. Their top-level `chaines` are
only half of a gesture, made to aim at a partner.

# Part C. Evolution

## 13. Evolution of the format

Rules to add fields without breaking anything:

1. **Add, never change.** A new field must be optional, with a default value that gives exactly the old behaviour.
   Do not change the meaning, unit or type of an existing field: add a new field instead.
2. **Do not rename or remove a field.** Old files must keep working.
3. **Keep the same JSON types.** A field that is a number stays a number. If a field needs more data, add a new
   field next to it.
4. **New values in a list of choices** (`type`, `action`, `vise`, `courbe`): the current validator rejects
   unknown values, so an older reader skips the whole emote. That is safer than playing it wrong, but authors
   should know it. Exception: `sons[].son` (section 10.3), where an unknown sound is skipped with a warning.
5. **New field names in French**, in the same style (`camelCase`, no accents), so the format stays consistent.
6. **Say whether a new field is core (Part A) or an extension (Part B).**
7. **Change the format version** of this document: the second number (1.1, 1.2...) for added optional fields, the
   first number (2.0) for a change that old readers cannot handle.
8. **Update the validator, this document and the reference checks together.** For a new field: name, type, unit,
   default, rules and source line.

Emote files can say which version they follow with `formatVersion` (section 3.1). Format 1.1 adds the `Tail`
segment (section 4.8), `sons` (section 10.3) and `yeuxFermes` on solo emotes (section 10.4).

## 14. Not specified yet

What CU Emotes 1.3.0 does in these cases is not part of the format and may change. Write files that avoid them.

- A number that is not finite (`NaN`, `Infinity`): write finite numbers only.
- A `trajet` with fewer than 2 keys.
- A chain marked `indispensable` whose limbs can be taken by the fallback of an earlier chain.
- `phraseDelai` with `phrasesCible`: when the target says its phrase.
- An aimed chain in a loop with `debutBoucle ≤ 0.05`: how the weight of the aimed pose behaves at each cycle.
- `vise: "rencontre"` without `caresse.hauteur` and `caresse.cote`.
- `vise` outside a two-player gesture (solo emote, `attente`): the validator accepts it, and it does nothing today.
- A PNG of `images` inside `partenaire` or `attente`: it must exist, but the mod and the build tool do not check it
  yet.
- An empty `enveloppe` (`[]`): the validator accepts it outside a loop, then the emote fails at run time as soon as
  an oscillation uses it (`EmoteDefinition.cs:446`, `:468`); in a loop, the file is rejected with an unclear message.
- A `null` entry in `segments` (or `repli.segments`): the validator accepts it, then the emote fails when it starts
  (`EmotePlayer.cs:347`).
- An explicit `null` on a field: on a number or a boolean (`"duree": null`) the file is rejected; on `type` it is
  rejected; on most other fields (`nom`, `touche`, `action`, `chaines`...) it counts as absent. Leave the field out
  instead.
- An `id` that the config file cannot hold (section 3.1): the validator accepts it, the mod skips the file at load.

## 15. Planned

These items are planned for CU Emotes 1.4. They are **not in the mod yet**.

- **`enveloppe`**: the validator will check that every value is in 0..1.
- **`icone`**: the validator will check that the PNG file exists.

---

This document was written with AI assistance (Claude) and checked against the mod's code.
