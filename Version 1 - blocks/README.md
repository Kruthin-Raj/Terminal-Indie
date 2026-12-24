# The Smallest Sun

A story platformer that runs in the terminal. The sun went out; you are the last spark.
Your light is how you see, and it is also your health.

**Play:** double-click `SmallestSun.exe`. It opens full screen in Windows Terminal (F11 leaves full screen).

| Key | Does |
| --- | --- |
| Arrows or WASD | Move |
| Space, Z or Up | Jump (hold for higher) |
| X, C or J | Flare: a burst of light and a dash, in the direction you hold, even up |
| Down + Space | Drop through thin platforms |
| R | Go back to the last lantern |
| Esc or P | Pause |
| M | Music on or off |

- Lanterns warm you and are checkpoints. Away from them you slowly cool down.
- Brambles burn. The Cold (pale ghosts) melts if you flare through it, and then you can flare again.
- Each of the 6 chapters hides 3 star shards. Finding all 18 adds something to the ending.
- Too hard? Turn on *Gentle mode* in Settings.
- Smaller text (Ctrl and minus) shows more of the world.

## For tinkering

- `build.cmd` rebuilds the game with the C# compiler that is part of Windows. Nothing to install.
- `SmallestSun.exe --verify` has a solver play every chapter to prove that everything can be reached.
- `SmallestSun.exe --demo 3` watches the solver play chapter 3.
- `SmallestSun.exe --fps 60` sets the frame rate. Normally it matches your display.
- Levels and story lines are in `src/Levels.cs`. Progress is kept in `save.txt`.
