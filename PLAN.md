# The Smallest Sun: plan for the next update

Status: built. Applies to the symbols version and the HD game.
`Version 1 - blocks` stays exactly as it is.

## Build order

Order matters: ghosts come last, because a ghost recorded on an old level is useless once the level changes.

| Step | What | Why here |
| --- | --- | --- |
| 1 | Groundwork | Makes a 7th chapter and new save data safe |
| 2 | Volume sliders, controller | Small, separate, useful at once |
| 3 | More interesting levels | The biggest gain, and everything after it depends on it |
| 4 | Boss | Uses the improved chapter 6 |
| 5 | Bonus chapter | Reuses the new level pieces |
| 6 | Speedrun mode and ghost | Needs the final levels |
| 7 | Full test and README | |

Each step ends with a game that works, so we can stop after any of them.

## 1. Groundwork

- **Chapter table.** "Chapter 6 is the last" and "18 shards" are written into the code in many places. Move them into one table: name, subtitle, theme, song, whether it is the final or the bonus chapter.
- **Trap to avoid:** the bonus chapter would be number 6 in the code, and song 6 and theme 6 already belong to the title screen.
- **Saves.** Add a version number, keep a backup copy, and write to a temporary file first so a crash cannot damage progress. Old saves keep their unlocked chapters and shards.

## 2. Volume and controller

**Volume**
- Music and Sound go from on/off to 0-10. Left and right change them in Settings, with a sound to preview.
- M still mutes the music. Old saves become 10 or 0.

**Controller** (Xbox-style, through the XInput part of Windows, so nothing to install)
- Stick or D-pad moves, A jumps, X or right trigger flares, Start pauses, B goes back.
- Works in both versions. Can be plugged in or out while playing. Keyboard always keeps working.
- On-screen hints change to match what you last used. Light rumble for flares and hits, with an off switch.
- The controller is ignored while the game is not the active window.

## 3. More interesting levels

**What is flat today:** chapter 1 has only steps, spikes and water. Wind first appears in chapter 4, and most chapters are a single path from left to right.

**Rule for every chapter:** one new idea, taught safely, then tested, then twisted, then one big moment.

| Chapter | New idea | Big moment |
| --- | --- | --- |
| 1 The Hollow | **Puffcaps:** glowing mushrooms that bounce you; higher if you hold jump | The floor crumbles behind you and you have to run |
| 2 Rootworks | **Fuse roots:** light one end and the fire travels along it, opening a gate far away for a short time | Race your own fire through the roots |
| 3 The Drowned Choir | **Bells:** flare one to raise stones or lower the water for a few seconds | Ring three bells in the right order, shown by light as well as sound |
| 4 Gale Stair | **Turning wind:** gusts change direction in a steady rhythm that you can see coming | Ride one long storm to the top without landing |
| 5 The Frost Court | **Ice:** slippery floors, and ice blocks that a flare melts and the cold freezes again | The lanterns go out and something follows you to the next one |
| 6 The Cold Sun | The boss, then everything together | The final climb |

**In every chapter as well**
- A fork: a safe way, and a faster or harder way that suits speedruns.
- Shards that ask for a clever idea, not only a long jump.
- About twice today's length, with a lantern at least as often as now.
- Quiet places with nothing to dodge, so the story has room.

## 4. Boss: the Long Winter

Placed at the start of chapter 6, before the climb. It uses only what the player already knows: jump, flare, lanterns.

**Idea:** the Cold is not evil, it is hungry. You do not kill it. You warm it.

1. **It hunts your light.** It sweeps and drops icicles, each with a clear warning. Lure it into striking the ground, then flare through the glowing crack in its chest.
2. **It calls the small ones.** Melt them to flare again in the air and reach the crack higher up.
3. **It swallows the lanterns.** The only light left is you. Relight all three while it hunts you.

**Ending:** it breaks apart and sinks. *"It is not gone. It is under you."* This becomes the rising Cold that chases you up, so the chase finally has a reason.

- A lantern right before the fight, and each phase you finish stays finished if you go out.
- Gentle mode: slower attacks and longer warnings.
- Its moves follow fixed rules with no luck, so the solver can prove it can be beaten.

## 5. Bonus chapter: Where the Dark Lives

Opens after finishing the game with all 18 shards. It takes place on the evening after the ending.

- **The twist:** light and dark swap. Some stones exist only where it is *dark*, so your own glow makes them vanish. Holding Down dims you.
- You help the Dark hang the eighteen stars you found, one at a time, and the sky fills up as you go.
- No enemies and no cooling down. A gentle puzzle chapter and a thank-you.
- The Dark finally tells you its side of the story.
- It has no shards of its own, so 18 stays the full set.

## 6. Speedrun mode and ghost

- Switch it on in the Chapters menu. Story lines are skipped, and the clock starts when you first move.
- Your best run plays beside you as a pale, see-through flame that you cannot touch.
- Shows how far ahead or behind you are at every lantern.
- The ghost stores where you were, not which keys you pressed, so small rule changes cannot break it.
- Each ghost remembers which layout it was made on, and is put aside if that chapter changes.
- Stored in a `ghosts` folder, which needs adding to `.gitignore`.

## 7. How we check it

- The solver must finish every chapter, the boss, both sides of every fork, and reach every shard.
- The solver learns the new pieces: bounce, bells, fuses, ice, turning wind and dark stones.
- Every new piece must be readable in the symbols version too, not only in HD.
- New movement in the picture is measured, so the symbols version stays calm.
- Tests run with a speed limit this time, so the laptop does not heat up.
- What only a person can judge: whether it is fun, and whether it is too hard. One play-through after steps 3 and 4.

## What differs from the plan

- Second, higher paths exist in chapters 1, 2, 3 and 5. Chapters 4 and 6 climb through open air, where there are many ways up anyway.
- Added on request: rebindable keys and buttons, and graphics settings (quality, resolution, frames, screen).
- Holding Down to dim yourself only does something in the secret chapter.
- The solver can prove that a chapter is possible, not that it is fun. That needs a person.

## Third update: powers, friends and clothes (built)

| Where | What you find | What it does | Secret room it opens |
| --- | --- | --- | --- |
| Chapter 1 | Moth | Points at the nearest shard | |
| Chapter 2 | Ember | A thrown flame lights, melts and rings things from afar | Chapter 4, a bell behind bars |
| Chapter 3 | Shield | Blocks almost everything, slowly burns warmth | Chapter 5, winter's own breath |
| Chapter 3 | Little ghost | Freezes water for a moment | Chapter 3, a flooded passage |
| Chapter 4 | Rope | Swing from any burning lamp | Chapter 1, a high ledge |
| Chapter 5 | Burst | Hold and release: breaks cracked rock | Chapters 2 and 6 |

Rules that keep it safe: no chapter needs a power to be finished, secret rooms stay shut without one, and there is always a way out again.
The solver checks all three.

## Still open

- A game icon.
- Play-testing: is anything too hard, too easy or too long?
- Two players were tested by simulated key presses, not yet by two people.
