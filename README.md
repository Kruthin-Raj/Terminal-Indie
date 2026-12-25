# The Smallest Sun

A story platformer. The sun went out; you are the last spark.
Your light is how you see, and it is also your health.

## Play

Open a terminal in this folder and type one of these, or double-click the file:

| Type | You get |
| --- | --- |
| `.\real` | The HD game, full screen in its own window |
| `.\symbols-hd` | The HD game drawn with tens of thousands of tiny symbols |
| `.\symbols` | The symbols version, inside your terminal |
| `.\blocks` | The first version, with colour blocks, inside your terminal. It keeps the original levels |

If you downloaded the source, run `build.cmd` once first.

## Controls

Every key can be changed in *Settings, Controls*. An Xbox-style controller can be plugged in at any time.

| | Keyboard | Controller |
| --- | --- | --- |
| Move | Arrows or WASD | Stick or cross |
| Jump (hold for higher) | Space, Z, K or Up | A |
| Flare: a burst of light and a dash, in the direction you hold | X, J or C | X, RB or RT |
| Throw an ember * | V or F | Y |
| Shield (hold) * | Q | LB or LT |
| Rope (hold, below a burning lamp) * | E | B |
| Burst (hold flare, then let go) * | X, J or C | X, RB or RT |
| Drop through thin platforms | Down + jump | Down + A |
| Pause | Esc or P | Menu |
| Back to the last lantern | R | View |
| Music on or off | M | |
| Change the look | G | |
| Full screen or window (HD) | F11 | |
| Larger or smaller symbols (HD symbols) | + and - | |

\* Once you have found it. You are never forced to use these to finish the game.

## Two players

Choose it on the title screen: sharing one keyboard, or one on the keyboard and one on a controller.
If one of you goes out, the other brings them back. You only return to the lantern when both are out.
Times are not kept, and the picture stays with both of you, so do not run too far apart.

| One keyboard | First player | Second player |
| --- | --- | --- |
| Move and jump | Arrows | WASD (or Space to jump) |
| Flare, throw | `.` and `/` | F and T |
| Shield, rope | L and `;` | Q and E |

## Friends and clothes

- **The moth** flies towards the nearest shard you have not found. It can be switched off in the wardrobe.
- **The little ghost** freezes water under your feet. Win it over by staying close without flaring.
- **The lantern keeper** has something to say in every chapter.
- **The wardrobe** sells flames and hats for star shards. Buying never lowers the number of shards you have found.
- Every chapter from 1 to 6 hides a secret room with a golden shard, worth 3. Each needs a power, often one from a later chapter.

## Good to know

- Lanterns warm you and are checkpoints. Away from them you slowly cool down.
- Every chapter has a new idea: puffcaps, fuse roots, bells, turning wind, ice, and then the Long Winter.
- Each of the 6 chapters hides 3 star shards. Finish the game with all 18 and a secret chapter opens.
- Racing: in *Chapters*, left and right switch on a race against the ghost of your best run.
- Too hard? *Gentle mode* in Settings stops the cooling and slows the Cold. Times are not kept in it.
- `real`, `symbols-hd` and `symbols` share one save file. `blocks` has its own.
- The terminal versions need at least 80 x 24 characters. Ctrl and minus makes the letters smaller, which fits more symbols.
- If your terminal cannot tell when a key is released: tap left or right to go, tap Down to stop.

## What it needs

| | Terminal versions | HD game |
| --- | --- | --- |
| Windows | 10 or 11, 64-bit | 10 or 11, 64-bit |
| Graphics | None needed | Any chip with OpenGL 3.3 |
| Memory used | About 60 MB | About 200 to 300 MB |
| Storage | Under 1 MB | Under 1 MB |

On a slow computer the HD game lowers its quality by itself. In *Settings, Graphics* you can also choose the
quality, the resolution, how many frames are drawn, and full screen or a window.

Measured on Intel UHD Graphics, without a separate graphics card, in the heavier scenes:

| | High | Medium | Low | Low, half resolution |
| --- | --- | --- | --- | --- |
| 1920 x 1080 | 78 fps | 124 fps | 148 fps | 366 fps |
| 1366 x 768 | 144 fps | 218 fps | 260 fps | 607 fps |

## For tinkering

- `build.cmd` rebuilds both programs with the C# compiler that is part of Windows. Nothing to install.
- `.\SmallestSun.exe --verify 3` has a solver play chapter 3 to prove that everything in it can be reached. Without a number it does all of them.
- `.\real --demo 3` watches the solver play chapter 3 in HD, which is handy for recording a video. It thinks for a few seconds first, up to half a minute for chapter 4.
- `--no-controller` ignores controllers, for example when a stick drifts.
- `.\symbols --fps 60` limits the frame rate in the terminal.
- Levels and story lines are in `src/Levels.cs`, the rules in `src/World.cs`, the HD graphics in `src/hd`.
- `old` holds an earlier symbols version, and `Version 1 - blocks` the first one.
