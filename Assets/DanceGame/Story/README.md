# Story scripts

`Intro.txt`, `GoodEnding.txt` and `BadEnding.txt` are plain UTF-8 text files.
Edit them in any text editor; Unity picks up changes automatically.
They are assigned on **Canvas → StoryCanvas → Story Flow** in the Inspector.

## Dialogue lines

```
speaker: 한국어 대사 | English translation
speaker(expression): 한국어 대사 | English translation
narration: 내레이션 | Narration (no name plate)
```

* `speaker` is a character id: `player`, `scout`, `sara` (see the character placeholders).
* `(expression)` is optional and changes that character's expression (e.g. `excited`, `smile`, `sad`).
* The `| translation` part is optional. Use `\n` for a manual line break.
* A line without `speaker:` is narration.
* Lines starting with `#` are comments.

## Commands

| Command | What it does |
|---|---|
| `@bg <id> [cross\|fade\|cut] [seconds]` | Change background. `cross` = crossfade (default), `fade` = through black, `cut` = instant. |
| `@show <id> [left\|center\|right] [expression]` | Character fades in (or moves if already visible). |
| `@hide <id>` / `@hideall` | Character(s) fade out. |
| `@move <id> <left\|center\|right>` | Slide a visible character. |
| `@expr <id> <expression>` | Change expression without speaking. |
| `@fade out [seconds]` / `@fade in [seconds]` | Fade the screen to / from black. Scripts start black, so begin with `@fade in`. |
| `@wait <seconds>` | Pause (a click skips it). |
| `@title 한국어 \| ENGLISH` / `@title clear` | Big centred caption (used for the ending montage). |
| `@hidebox` | Hide the dialogue box (it reappears on the next line). |
| `@choice` + `- 선택지 \| Option -> label` lines | Show choice buttons and jump to a label. |
| `@label <name>` / `@goto <name>` | Branch targets / jumps. |
| `@end` | End the script. |

Background ids: `street`, `agency`, `audition_room`, `debut_stage`, `contract`, `fans`, `lightsticks` (uses bg_fans), `announcement`.
Cutscene ids (full-screen illustrations, use `@hideall` first): `cs01` scout notices player, `cs02` agency arrival,
`cs03` first meeting Sa Ra, `cs04` contract signing, `cs05` idol debut, `cs06` audition failed.
(Edit the list on **StoryCanvas → Story Director → Backgrounds**.)

Expressions with artwork: `scout` = `neutral`, `smiling`, `excited`, `shocked` · `sara` = `neutral`, `smiling`, `worried`.
`player` = `neutral`, `confused`, `shy`. An unknown expression falls back to the neutral sprite.

## Art (Assets/DanceGame/Art)

Assigned by **BECOME AN IDOL → Apply Art Pack** (safe to re-run after adding or replacing images).

## Replacing or adding art

* **Backgrounds:** StoryCanvas → Story Director → Backgrounds → assign a Sprite to an entry. The placeholder gradient and label disappear automatically.
* **Characters:** select `CharacterLayer/ScoutPlaceholder` (etc.) → Story Character View → assign *Default Sprite*, optional *Portrait Sprite* (dialogue-box face) and *Expressions* (name + Sprite). Expression names must match the script, e.g. `excited`.
* **Ending screens:** StoryCanvas → Story Flow → Good / Bad Screen → Background / Character sprites.
