<p align="center">
  <a href="https://kruthin-raj.itch.io/the-smallest-sun"><img src="itch/cover-new.png" width="480" alt="The Smallest Sun: a tiny flame glowing inside the U of the word SUN"></a>
</p>

# The Smallest Sun

**A story platformer for Windows, with its own engine, in less than 1 MB.**
The sun went out, and you are the last spark. Your light is how you see, and it is also your life.

**[Download it on itch.io](https://kruthin-raj.itch.io/the-smallest-sun)**

| Swing from burning lamps | Ring the bells in order |
| --- | --- |
| ![A spark in a top hat swinging on a rope](itch/screenshots/1-rope.png) | ![Three glowing bells in a ruined choir](itch/screenshots/2-bells.png) |
| **Play with a friend** | **The same game, inside a terminal** |
| ![Two sparks, one orange and one blue](itch/screenshots/3-two-players.png) | ![The game drawn with keyboard symbols](itch/screenshots/4-symbols.png) |

## At a glance

| | |
| --- | --- |
| **Type** | 2D story platformer, for one or two players |
| **Platform** | Windows 10 and 11, 64-bit |
| **Language** | C# and GLSL, about 5,800 lines |
| **Graphics** | OpenGL 3.3, called directly; or coloured text in a terminal |
| **Engine and libraries** | No game engine and no third-party libraries |
| **Size** | About 0.6 MB for both programs, with no picture or sound files |
| **Status** | Released on itch.io, December 2026 |

## Features

- Six chapters, each built around a new idea, plus a boss fight and a secret chapter
- Real-time light and shadow that is part of the rules: away from the lanterns, you go cold
- Four powers to find, companions, hidden rooms, 18 star shards, and outfits to unlock
- Two players on one keyboard, or with a controller
- Races against a ghost of your own best run
- Keys that can all be changed, controller support, graphics settings, and an easier *Gentle mode*
- Three looks: HD, HD drawn with symbols, and a version that runs inside a terminal

## How it works

- **One game, two renderers.** The rules, levels, sound and menus are shared. One build draws them with the graphics card, the other with coloured characters in a terminal.
- **Lighting.** Lights are traced through a distance field of the level, which gives soft shadows. Glow and the symbol look are added in later shader passes.
- **Terminal drawing.** Only the characters that changed since the last frame are sent, so it can keep up with the screen's refresh rate.
- **Sound.** All 46 sound effects and 9 pieces of music are calculated while you play. The music grows as you light more lanterns.
- **Fixed-step simulation.** The world moves in exact steps, 120 times a second, however fast the picture is drawn. The same key presses always give the same result.
- **A solver that plays the game.** It searches for a way through each chapter and checks that the lanterns, shards and exits can be reached. It runs with one command, and found level mistakes during development.
- **Runs on modest computers.** The HD game lowers its quality by itself when needed. It reached 78 fps at 1920 x 1080 on Intel UHD graphics at the highest quality.

| Where | What is in it |
| --- | --- |
| `src/World.cs` | The rules: movement, powers, the boss, two players |
| `src/Levels.cs` | All chapters and the story |
| `src/Dev.cs` | The solver |
| `src/Audio.cs` | Sound effects and music |
| `src/Game.cs` | Menus, story and the main loop |
| `src/Render.cs`, `src/Term.cs` | The terminal version |
| `src/hd/` | The HD version: OpenGL, shaders and the window |

## Build it yourself

The compiler is already part of Windows, so there is nothing to install:

```
git clone https://github.com/Kruthin-Raj/Terminal-Indie.git
cd Terminal-Indie
build.cmd
```

Then type one of these, or double-click the file:

| Type | You get |
| --- | --- |
| `.\real` | The HD game, full screen in its own window |
| `.\symbols-hd` | The HD game drawn with thousands of tiny symbols |
| `.\symbols` | The symbols version, inside your terminal |
| `.\blocks` | The first version, with colour blocks. Only in the source: run `build.cmd` in `Version 1 - blocks` first |

Useful for developers:

- `.\SmallestSun.exe --verify 3` lets the solver check chapter 3. Without a number it checks all of them.
- `.\real --demo 3` shows the solver playing chapter 3. It thinks first, for up to half a minute.
- `--no-controller` ignores controllers, for example when a stick drifts.
- `.\symbols --fps 60` limits the frame rate in the terminal.
- `old` holds an earlier symbols version, and `Version 1 - blocks` the first one.

## How it was made

This game was made with AI. Kruthin Raj directed the project: the original idea of a colourful terminal game, which features to build, play-testing and feedback, and the release on itch.io. Claude, an AI assistant, wrote the code, levels, story, graphics and sound.

## Player guide

### Controls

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

### Two players

Choose it on the title screen: sharing one keyboard, or one on the keyboard and one on a controller.
If one of you goes out, the other brings them back. You only return to the lantern when both are out.
Times are not kept, and the picture stays with both of you, so do not run too far apart.

| One keyboard | First player | Second player |
| --- | --- | --- |
| Move and jump | Arrows | WASD (or Space to jump) |
| Flare, throw | `.` and `/` | F and T |
| Shield, rope | L and `;` | Q and E |

### Friends and clothes

- **The moth** flies towards the nearest shard you have not found. It can be switched off in the wardrobe.
- **The little ghost** freezes water under your feet. Win it over by staying close without flaring.
- **The lantern keeper** has something to say in every chapter.
- **The wardrobe** sells flames and hats for star shards. Buying never lowers the number of shards you have found.
- Every chapter from 1 to 6 hides a secret room with a golden shard, worth 3. Each needs a power, often one from a later chapter.

### Good to know

- Lanterns warm you and are checkpoints. Away from them you slowly cool down.
- Every chapter has a new idea: puffcaps, fuse roots, bells, turning wind, ice, and then the Long Winter.
- Each of the 6 chapters hides 3 star shards. Finish the game with all 18 and a secret chapter opens.
- Racing: in *Chapters*, left and right switch on a race against the ghost of your best run.
- Too hard? *Gentle mode* in Settings stops the cooling and slows the Cold. Times are not kept in it.
- `real`, `symbols-hd` and `symbols` share one save file. `blocks` has its own.
- The terminal versions need at least 80 x 24 characters. Ctrl and minus makes the letters smaller, which fits more symbols.
- If your terminal cannot tell when a key is released: tap left or right to go, tap Down to stop.

### What it needs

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
