# The Smallest Sun

A story platformer. The sun went out; you are the last spark.
Your light is how you see, and it is also your health.

## Play

Open a terminal in this folder and type one of these, or double-click the file:

| Type | You get |
| --- | --- |
| `.\real` | The HD game with real pixels, full screen in its own window |
| `.\symbols-hd` | The HD game drawn with tens of thousands of tiny symbols |
| `.\symbols` | The symbols version, inside your terminal |
| `.\blocks` | The first version, with colour blocks, inside your terminal |

| Key | Does |
| --- | --- |
| Arrows or WASD | Move |
| Space, Z or Up | Jump (hold for higher) |
| X, C or J | Flare: a burst of light and a dash, in the direction you hold, even up |
| Down + Space | Drop through thin platforms |
| R | Go back to the last lantern |
| Esc or P | Pause |
| M | Music on or off |
| G | HD game: real or symbols. Terminal: symbols or blocks |
| + and - | HD symbols: larger or smaller symbols |
| F11 | HD game: full screen or window |

- Lanterns warm you and are checkpoints. Away from them you slowly cool down.
- Brambles burn. The Cold (pale ghosts) melts if you flare through it, and then you can flare again.
- Each of the 6 chapters hides 3 star shards. Finding all 18 adds something to the ending.
- Too hard? Turn on *Gentle mode* in Settings.
- The terminal versions need at least 80 x 24 characters. Ctrl and minus makes the letters smaller, which fits more symbols.
- If your terminal cannot tell when a key is released: tap left or right to go, tap Down to stop.
- `.\real`, `.\symbols-hd` and `.\symbols` share one save file. `.\blocks` has its own.

## For tinkering

- `build.cmd` rebuilds both programs with the C# compiler that is part of Windows. Nothing to install.
- `.\SmallestSun.exe --verify` has a solver play every chapter to prove that everything can be reached.
- `.\real --demo 3` watches the solver play chapter 3 in HD, which is handy for recording a video.
- Levels and story lines are in `src/Levels.cs`; the HD graphics are in `src/hd`.
- `old` holds an earlier symbols version, and `Version 1 - blocks` the first one.
