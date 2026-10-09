# Demo4: Orchard Maze (Meta Quest)

A single-user VR search game for Meta Quest 2, built in Unity 6 (6000.5) with OpenXR and URP.
You start in a small stone clearing in front of the entrance arch of a hedge maze in an orchard. Somewhere in the maze are **five real apples**, hidden among **thirty red look-alikes** that only fool you from a distance. Find and collect all five as fast as you can.

* A HUD at the top of your view shows the timer (it starts when you walk through the arch), five apple icons that fill in as you collect, and a box with the item you are carrying.
* Two **silver** and **gold** keys, an **apple radar** and an **apple scanner** are hidden in the maze. You can carry one item at a time.
* Five locked gates (three silver, two gold) are shortcuts; they stop you and the ball until opened with the right key. Four **hidden holes** in the hedges let a thrown teleport ball through.
* Two map rooms help you plan, and a windmill, a silo, a barn and a row of poplars stand outside the maze as landmarks.
* There are two ways to travel, switchable at any time in the settings menu (X): **throw a ball and teleport where it lands**, or **drive** with the stick. Snap turning is on the left stick for both.
* Collecting the fifth apple stops the timer and shows your time and best time. Hold Y at any moment to start again.

The project is a showcase of three things, kept deliberately simple and readable:
* **World and search:** a maze built from a hand-drawn map, landmarks and maps that make it learnable, real apples hidden among fakes, a timed score.
* **Locomotion:** two complete systems that can both finish the hunt.
* **Comfort:** fade, vignette, snap turn, speed, recentering and seated mode, all in a settings menu and all remembered.

How the parts fit together:

```
            MazeLayout (the map as a grid of 1 m cells)
          ┌──────────────┼────────────────────┬────────────────────┐
     MazeBuilder     WorldDresser          MapBoard            PlayerRig / TeleportBall
   hedges, floors,  rooms, signs, gates,  draws the same      "can I stand here?" checks
   holes, windows   apples, fakes, items  grid on two boards  the same grid

   Player ──► BallThrower / DriveLocomotion / SnapTurn ──► PlayerRig (teleport, turn, body)
   Hands  ──► grip on Apple / ItemPickup / Keyhole ──► GameManager, Inventory, Gate ──► Hud
```

---

## How a frame runs
The Quest draws at **72 Hz** and physics steps at **1/72 s** (`GameManager` sets both), so the teleport ball moves once per displayed frame. Each frame:

1. **`Update`.**
   - `GameManager` starts the timer the first time the head leaves room S, adds time until the game is won, opens the menu on X and fills the restart bar while Y is held.
   - Each `HandController` finds the closest usable object near its palm, highlights it, and uses it if grip was just pressed.
   - In ball mode, `BallThrower` records the right palm and forms or throws the ball on the right trigger. In drive mode, `DriveLocomotion` moves the body with the right stick.
   - `SnapTurn` turns on a flick of the left stick. `PlayerRig` stands the body capsule under the head.
   - `AppleScanner` beeps if the scanner is carried.
2. **Physics step.** A thrown ball flies and bounces. The first time it touches the ground, it asks `PlayerRig` for a place to stand and teleports the player there.
3. **`LateUpdate`.** The HUD eases toward the spot in front of the eyes and updates its text. `ComfortEffects` sets the fade and vignette strength.

---

## The maze (`MazeLayout.cs`, `MazeBuilder.cs`)
**From drawing to grid.** The hand-drawn map was traced onto a grid of **1 m × 1 m cells**, **66 × 66 m**, keeping every connection of the drawing.
* Every path is **2 cells wide**, and every hedge is at least 1 cell thick.
* Only the tightly drawn paths around K1 were spread out slightly.
* `MazeLayout` lists the maze as plain rectangles in the same order as the drawing: `AddRoom("T", 15, 15, 20, 22, ...)`, `AddPath(...)`, `AddGate(...)`, `AddHole(...)` and `AddWindow(...)`.
* S, K1 and K2 are drawn as circles on the map, so they are made round with `AddRoundRoom`.

| Cell type | What it becomes |
|---|---|
| Path, Room | floor (grass on paths; stone, gravel, wood, marble or meadow in rooms) |
| Gate | floor, with a gate across two cells |
| Hedge | hedge |
| Hole | hedge with a small tunnel through it |
| Window | hedge with a barred opening |

**Building it at start.** `MazeBuilder` grows the hedges from the grid when the scene loads, so the maze, the maps and the teleport checks can never disagree:
- **Walls.** For every open cell, each side that touches hedge gets a wall face. A face is 1 m wide and about 3 m tall. It bulges a few centimeters in the middle, and its top follows a Perlin-noise line, so the hedges look grown rather than built. Only faces you can see are made: **17,202 vertices / 18,104 triangles in a single mesh** for the whole maze.
- **Floors.** One square per open cell, grouped into one mesh per floor type. A soft dark strip along the foot of every hedge stands in for real shadows.
- **Colliders.** Plain hedge cells are merged into as few `BoxCollider`s as possible: grow a box east, then south.
  * They are **20 m tall**, so the teleport ball can never be thrown over a hedge.
  * Closed gates get the same 20 m invisible wall (see Gates), so the ball can't go over them either.
- **Holes** (`HoleWidth` 0.6 m, 0.85–1.45 m off the ground). These are 1 m long tunnels, with colliders below, above and beside them. A person cannot fit; the 10 cm ball can. Leaves hang around the edges and leave a gap of about 30 × 40 cm, so a hole is easy to walk past but findable once you look.
- **Windows.** An 80 cm wide barred opening with a stone sill, filled by one solid collider. You can look through but nothing passes. V has two windows into R; H has three in its south wall.

**The rooms** (letters from the drawing):

| Room | Contents |
|---|---|
| S (start) | Round stone clearing with a goal sign, a controls sign, the entrance arch (facing you at the start) and a **MAP** arrow pointing east just outside |
| B | Bench at the south end with the **apple radar** on it; **MAP** arrow over the west door |
| M1 | Map board: all paths and rooms, unlabelled, no apples or gates. Silver and gold key pictures next to K1 and K2. The **hidden holes in purple** |
| M2 | **Apple** on a table. Map board: the same map, without holes or keys, but with the **real apples** marked |
| K1 / K2 | Marble pedestal with the **silver / gold key** |
| T | Tree with an **apple** hanging from it. Hidden hole to R in the east wall behind the tree |
| R | Statue of a gardener. The **apple scanner** sits on a stand on its base, in plain view through the silver gate south of R |
| V | Barred window in its west wall looking into R |
| H | Long gravel hall with benches along both sides. Barred windows in the south wall show the **apple** on crates behind it |

**Gates are shortcuts.** A closed gate stops both the player and the ball, but every apple can still be reached without any key:
* In **ball mode**, the T→R, M2 and M1 holes lead past the gates, and R also has a north door.
* In **drive mode** the holes can't be used, so the **gold key** is needed for the apples in M2 and below M1.
* The silver gates only save walking.
* Both key rooms are reachable without keys (checked by a flood fill below).

## Gates and items (`Gate.cs`, `Keyhole.cs`, `Inventory.cs`, `ItemPickup.cs`, `AppleScanner.cs`)
- **Inventory.** One slot. Items are never held in the hand.
  * Gripping an item puts it in the inventory: it disappears from the world and its icon shows in the HUD's item box, with a short message saying what it does.
  * Gripping a second item **swaps** them: the old item is put down exactly where the new one was.
  * Items float and turn slowly above their spot with a soft glow, so they read as "things to pick up", not decoration.
- **Gates.** Each gate is a double gate with a lock in the middle (`Keyhole`).
  * Gripping the lock **without** the matching key rattles the gate, plays a rattle and shows "Locked: this gate needs the silver key".
  * **With** the key, both halves swing **75°** away from you on their own and stay open for the rest of the game. The key stays in the inventory. 75° stops each half 0.27 m short of the hedge face, clear of the hedges' bulge (at most 0.12 m), so the gates never sink into the walls.
  * While a gate is closed, one invisible wall fills the gateway from the ground to 20 m, as high as the hedge colliders, on the same **Solid** layer. The player can't pass it, and the ball can't be thrown through the bars or over the top. Unlocking switches it off.
- **Apple radar.** While carried, the HUD shows `Radar: nearest apple 12 m`. That is the straight-line distance to the closest apple not yet collected (`Apple.NearestDistance`).
- **Apple scanner.** While carried, it beeps whenever an apple is within **12 m**. It beeps about once a second at the edge of that range, rising to about 7 times a second right beside an apple. The item icon pulses with each beep.

## The hunt (`GameManager.cs`, `Apple.cs`, `Props.cs`)
- **Apples.** Five real apples (streaky red skin, stem, leaf).
  * Reaching a hand within **12 cm** makes one glow; grip collects it with a bell arpeggio and a pop.
  * Three sit on tree stumps or crates, exactly like many of the fakes.
  * One hangs from T's tree and one is on M2's table.
- **The 30 fakes** (`Props.Fake`) are about apple-sized and red, so they look like apples down a hallway. Up close they are obviously something else, and they cannot be picked up:

  | Fake | Tell-tale |
  |---|---|
  | Tomato | squashed, glossy, green star of leaves |
  | Christmas bauble | mirror-shiny, silver cap and loop |
  | Toy ball | white stripe round the middle |
  | Toadstool | white spots, pale stem |
  | Pomegranate | darker, dull, little crown |
  | Painted rock | faceted, a grey chip showing |

  Placement as specified:
  * T: 4 (two baubles in the tree, a tomato on a crate, a toadstool)
  * H: 4 (on benches)
  * B: 1
  * V: 1
  * R: 1 (in the statue's hand)
  * Paths: 19, spread over the whole maze so no area is without one:
    * 9 mostly at dead ends;
    * 10 more filling the areas that had none: north under M2, west near K2, three in the south-west around M1, the path north of S, two east of B, two in the K1 maze.
    * Each sits at the edge of its path, so it never blocks the way.
- **Timer and score.**
  * The timer starts the moment your head leaves S and stops when the fifth apple is collected.
  * The victory panel shows your time, your best time (or "New best time!") and "Hold Y to play again".
  * The best time is saved.
- **Restart.** Holding **Y for 1.5 s** fills a bar on the HUD, then reloads the scene. Letting go early cancels it.

## Locomotion
Both systems can finish the hunt, and they share the same body (`PlayerRig`).
* The body is a `CharacterController` that stands under the head and is as tall as the head is high.
* Its play space is turned by snap turning.
* The floor is flat everywhere, so the player never moves up or down.

### Ball teleport (`BallThrower.cs`, `TeleportBall.cs`)
- **Throwing.**
  * Hold the right trigger and a glowing ball grows in your right palm over 0.2 s; let go to throw it.
  * The throw velocity is the palm's average velocity over the last **0.08 s**, ×1.5 so long hallways need fewer throws, capped at 16 m/s.
  * Palm positions are recorded relative to the player, so a snap turn during a throw does not fling the ball.
  * **No reaching through.** Every frame, a line from your eyes to your palm is checked against hedges, closed gates and windows (`PlayerRig.IsBlocked`). If it is blocked, pulling the trigger makes no ball (the HUD says "Pull your hand back from the wall"), and a ball already in your hand disappears. A ball can never start on the far side of a wall.
- **Flight.** A real Rigidbody: bouncy (0.55), ContinuousSpeculative collision, a trail.
  * It bounces off hedges, closed gates (bars and the air above them), benches, statues and windows.
  * The only ways past a wall are the hidden holes and opened gates.
- **Landing.** The first time it touches the **ground** collider, `PlayerRig.FindStandingSpot` looks for room to stand. It tries the landing point first, then rings 0.25, 0.5 and 0.75 m around it. A spot is good when all three hold:
  1. it is in an open maze cell;
  2. a 0.22 m-radius body capsule fits without touching a hedge, closed gate, bench or statue;
  3. no hedge or closed gate lies between it and the landing point.
- **Fizzling.** If no spot is found, or the ball comes to rest somewhere that isn't the ground (a bench, the statue's base, the inside of a hole) for 0.5 s, or flies for 6 s, it fizzles with a short message. So **you can only ever land where you could stand**.

### Drive (`DriveLocomotion.cs`)
- Push the right stick to walk in that direction, relative to where you are looking (head yaw).
- The speed is set in the menu (**1–3 m/s**, default 2). You reach full speed immediately and stop dead on release.
- `CharacterController.Move` stops you at hedges, gates, benches, stumps, signposts and the statue. Steps are limited to 10 cm, so you can't climb onto anything.
- There is a soft footstep every 0.75 m.

### Snap turn (`SnapTurn.cs`)
Flick the left stick left or right to turn by the set amount (**15–90°**, default 45°) around your own head. The stick has to come back to the middle before it turns again.

### Which system suits this orchard (for the video)
* **Ball teleport is the better fit, and it is the default.**
  * **Comfort:** there is no smooth motion at all, so nothing causes vection (the feeling of moving while sitting still), and the optional fade hides each jump.
  * **Speed:** one throw covers 4–8 m of hallway, and it goes through the hidden holes, which skip locked gates and are often the shortest route.
  * The maze is built around it: the holes only work with the ball.
* **Drive suits close searching.** Walking slowly past benches and dead ends makes it easy to compare a red shape with an apple without stopping to aim.
  * It costs more comfort: smooth motion in narrow 2 m hallways with high walls is the classic cause of sickness.
  * So it comes with the vignette, instant speed changes and snap turning.
  * It is also slower, because gates and walls must be gone around.

## Comfort (`ComfortEffects.cs`, `Settings.cs`, `SettingsMenu.cs`, `PlayerRig.cs`)
Press **X** to open the settings menu.
* It appears in front of you at chest height and stays put in the world. A panel fixed to the head is harder to aim at.
* While it is open you can't move or pick things up, and the right controller shows a **laser**: point and pull the right trigger. Sliders follow the laser while the trigger is held.
* Movement, the ball and the hands stay paused for one more frame after it closes (`SettingsMenu.BlocksInput`). Without that, the trigger press that clicks **Close** also started a teleport ball.

| Setting | Values (default) | What it does |
|---|---|---|
| Travel | Ball throw / Drive (Ball throw) | switches locomotion |
| Snap turn | 15–90° in 15° steps (45°) | angle of each left-stick turn |
| Drive speed | 1–3 m/s in 0.25 steps (2) | walking speed in drive mode |
| Teleport fade | On / Off (On) | 0.12 s fade to black, move, 0.2 s fade back |
| Drive vignette | On / Off (On) | while driving, darkness closes in on your side vision, where motion causes the most sickness (details below) |
| Seated mode | On / Off (Off) | raises the play space so your eyes are at standing height (1.6 m), measured when you turn it on |
| Recenter view | button | re-measures seated height and brings the HUD straight in front of your eyes |

* **Saved.** Every setting is written to `PlayerPrefs` as soon as it changes, so it survives a restart (Y) and also closing and reopening the app. The best time is saved the same way.
* **Drive vignette.**
  * It is a 6 m sheet 1 m in front of the eyes, painted clear in the middle and dark around it, drawn over the world but under the HUD.
  * At 1 m away both eyes see it in almost the same place. A sheet right at the eyes would sit in a different spot for each eye.
  * At full strength it is clear for the middle 20° around where you look, darkens quickly beyond that, and is fully black from about 39° out, over the sides and top of the view.
  * Below the middle the dark ring is squashed downward, past the bottom of the view, so **the floor ahead is never covered**.
  * It grows with your real speed (not while you push against a wall). It fades in within about 0.17 s while the sheet shrinks from 1.6× to its normal size, so the darkness sweeps inward. It fades out over about 0.3 s when you stop.
* **Head in a hedge.** If you physically lean your head into a hedge, closed gate, statue or bench (a 15 cm sphere around the eyes touches it), the view goes **black within 0.07 s** instead of showing the inside of the wall. It clears over 0.25 s once you pull back.
* **HUD.** It floats 1.3 m away, about 13° above the middle of your view, and eases after the head (6/s) instead of being glued to the face. It draws on top of everything, so hedges never cut through it.

## Landmarks, signs and maps (`Scenery.cs`, `MapBoard.cs`, `WorldDresser.cs`)
- **Landmarks** tower over the 3 m hedges so you can tell which way you face from almost anywhere:
  * north: a white **windmill** (17 m tower, sails reaching 23 m) that turns slowly
  * east: a **silo** (15 m)
  * south: a red **barn**
  * west: a row of **poplars** about 16 m tall
  * Rows of blossoming orchard trees surround the maze.
- **Signs.**
  * In S: the goal and the controls, plus the arch named THE ORCHARD MAZE.
  * Just outside S, a **MAP** arrow points east. In B, another points west to M1.
- **Map boards.**
  * Each board is painted pixel by pixel from `MazeLayout`, 8 pixels per cell, with a "you are here" star.
  * The frame names the landmark on each side.
  * M1 marks the holes (purple) and shows the keys. M2 marks the apples.

## Look (`Textures.cs`, `Palette.cs`, `Shapes.cs`, `MeshBuilder.cs`, `Icons.cs`)
* **Shapes and textures only.** Every model is made of primitives and low-poly blobs. Every texture and icon is painted in code:
  * leafy hedges from hundreds of overlapping leaf ovals;
  * tiling grass, gravel, flagstone, marble, planks and bark from smooth noise;
  * the apple skin's streaks;
  * the HUD icons drawn from distance functions.
* **One palette.** Deep hedge greens, warm wood and paper, pale stone, and **red reserved for apples and fakes**, so red always means "check this".
  * Items glow softly.
  * Interactables glow yellow-white when a hand is close.
* **Atmosphere.** The light is soft, the sky ambient, and light fog from 30 m. There are no real-time shadows; soft dark circles and strips under props and hedges stand in for them.

## Sound (`Sounds.cs`, `AmbientSound.cs`)
Every sound is generated in code when the game starts, from sine and square waves, filtered noise and fades. Event sounds are placed in 3D at their source.

| Event | Sound |
|---|---|
| Apple collected | bell arpeggio with a crunch |
| Item picked up | two bell notes |
| Victory | six-note fanfare |
| Ball forms / thrown / bounces / lands | rising hum / whoosh / tock (louder for harder hits) / falling pop |
| Teleport | soft whoosh |
| Ball fizzles | hiss with a falling tone |
| Footsteps (drive) | soft grass thump, 3 variations |
| Snap turn | tiny tick |
| Locked gate | rattle of clanks |
| Gate unlocked | clunk, then a slow creak as it swings |
| Scanner | short high beep |
| Menu | click, rising / falling two notes on open / close |
| Restart bar | ticks |
| Background | looping wind, birds calling from random directions every 3–8 s |

---

## Performance
* **Settings.** URP mobile profile tuned for Quest:
  * MSAA 4×, render scale 1.0, HDR off, no real-time shadows, no additional lights;
  * single-pass instanced stereo;
  * 72 Hz, with physics stepped at the same rate.
* **Static batching.** Everything that never moves (hedges, floors, furniture, fakes, orchard, landmarks) is combined at start with `StaticBatchingUtility.Combine` into a few meshes per material. The whole world is about **100,000 triangles**, most of it outside the maze in the orchard.
* **Not yet measured on the headset.** The frame rate and the start-up time (generating textures and sounds takes a moment) still need checking with the Quest's performance overlay.

## Controls (controllers only)
| Input | Action |
|---|---|
| Right trigger (hold, then let go) | ball mode: form and throw the teleport ball. Menu open: click |
| Right stick | drive mode: walk |
| Left stick left / right | snap turn |
| Grip (either hand) | collect an apple, pick up an item, try a gate's lock |
| X | open / close settings |
| Y (hold 1.5 s) | restart |

## Project layout
All code is in `Demo4/Assets/Orchard/Scripts`:
* `Core/`:
  * `GameManager`: timer, apples, victory, X and Y
  * `Settings`: saved settings and best time
  * `Controls`: every controller binding
  * `Layers`: physics layers and which ones collide
  * `Sounds`, `AmbientSound`: generated sounds, wind and birds
  * `Textures`, `Palette`, `Shapes`, `MeshBuilder`: painted textures, materials, primitive helpers, combined meshes
* `Maze/`:
  * `MazeLayout`: the grid and where everything goes
  * `MazeBuilder`: hedges, floors, colliders, holes, windows
  * `WorldDresser`: rooms, signs, gates, apples, fakes, items
  * `Props`: the models
  * `Gate`
  * `MapBoard`
  * `Scenery`: orchard and landmarks
  * `Spinner`: windmill sails
* `Player/`:
  * `PlayerRig`: body, teleport, turn, standing checks, seated mode
  * `BallThrower`, `TeleportBall`
  * `DriveLocomotion`
  * `SnapTurn`
  * `ComfortEffects`: fade, vignette, head-in-hedge
* `Interaction/`:
  * `HandController`: reach, highlight, grip, glove
  * `Interactable`: base for usable things
  * `Highlight`
  * `Apple`, `ItemPickup`, `Inventory`, `Keyhole`
  * `AppleScanner`
* `UI/`:
  * `Hud`
  * `SettingsMenu`, `MenuControl`, `MenuButton`, `MenuSlider`, `LaserPointer`
  * `Labels`: text helper
  * `Icons`

The scene is `Demo4/Assets/Orchard/Scenes/OrchardMaze.unity`. It holds only the player rig and a few manager objects; the maze is built from `MazeLayout` when it starts, so press Play to see it.

`Assets/Orchard/Resources` holds four template materials (URP Lit, URP Unlit, the see-through shader in `Assets/Orchard/Shaders`, and TextMeshPro's on-top text). Every other material is made from these in code.

## Deployment
* **Settings:**
  * Android, IL2CPP, ARM64, minimum API 26.
  * OpenXR with the Meta Quest feature and the Oculus Touch / Meta Quest Touch Plus controller profiles, single-pass instanced.
  * Package `com.scarletparadoxg.orchardmaze`.
* **Build:** File ▸ Build Profiles ▸ Android ▸ Build. The APK goes to `Demo4/Builds/OrchardMaze.apk`. The whole `Builds/` folder is ignored by git.
* **Install:** `adb install -r OrchardMaze.apk`, or use Meta Quest Developer Hub. It starts straight in the clearing, with no setup.

## Video
https://youtu.be/OY8dkS-j33Q

## Release
https://github.com/ugavrclass2026/portfolio-1-ScarletParadoxG/releases/tag/Demo4-v1.0

## Third-party assets
* None. All models are built from Unity primitives and code-made meshes. All textures, icons and sounds are generated in code.
* Text uses TextMeshPro's default font (LiberationSans SDF), which ships with Unity.

## Known limitations
* Untested on the headset so far:
  * the frame rate;
  * the throw boost (×1.5);
  * hand reach (12 cm);
  * the HUD's distance and height.
  They were tuned in the editor with scripted hands and may need small changes after play-testing.
* Hands are simple gloves. They do not animate or collide with anything.
* The maze, textures and sounds are generated when the scene loads, so starting and restarting pause briefly.
* Seated mode measures your height when it is switched on, at start-up and on "Recenter view". If you sit down after that, press Recenter.
* Quest runs apps at 72 Hz by default. The project caps the frame rate at 72 but does not ask for 90 Hz.
