# Demo3: Safe Cracker (Meta Quest)

A single-user VR puzzle game for Meta Quest, built in Unity 6 (6000.5) with OpenXR and URP.
You stand in front of a large wall safe and open six containers, each one sitting inside the last:
1. a steel wall safe
2. a numpad safe
3. a screwed-shut wooden crate
4. a stone tile-puzzle box
5. an electronic Simon Says box
6. a gold lever safe

The prize in the middle is a bowl of candy you can pick up. A timer above the safe runs until you reach it, and every hint you take costs one candy. The numpad code and the Simon sequence are random every game.

There is no locomotion. Everything you need is within arm's reach of where you start, and you use only the tracked controllers. You grab with the trigger, and you press buttons by pushing them with your fingers; hold grip to point.

The project is a showcase of four basics, kept deliberately simple and readable:
* **Game states:** one state machine decides which container is active.
* **Interaction:** hands that grab, point and push.
* **Detection:** how the game notices what the hands, fingertips and tools are touching.
* **Constraints:** hinges with latches and springs, a screw, sliders and a rotary handle.

The game moves through seven states, one per container plus the win:

```
 OpenWallSafe ──► EnterCode ──► UnscrewCrate ──► SolveTilePuzzle ──► PlaySimon ──► PullLevers ──► Won
 turn handle,     type random   snap screwdriver 8 tiles cover       repeat 4       both levers   timer stops,
 pull door open   code, pull    on, 4 screws out the 5×5 grid        rounds, pull   at once       candy revealed
                  door open     pull lid off                         face open
      ▲                                                                                              │
      └──────────────────────────────────── RESET reloads the scene ◄─────────────────────────────────┘
```

How they interact:
* Each container only reacts while the game is in its state, so the puzzles can only be solved in order.
* A container with a door counts as solved only once its door is **pulled open**. The puzzle just releases the latch.
* Opening one container exposes the next. The numpad code is written on surfaces that can only be seen once the wall safe is open.
* The hint system reads the current state to choose which hint to show and which parts to highlight.

---

## How a frame runs
Unity draws at **72 Hz** and advances physics in **fixed steps of 1/72 s** (Project Settings ▸ Time ▸ Fixed Timestep = 1/72), so there is one physics step per displayed frame. Each frame:

1. **`Update` on the scripts.**
   - Each `HandController` curls or straightens its fingers (grip), finds the closest grabbable object near its palm and highlights it, then reads its trigger (grab / let go).
   - Each `PushButton` checks how far any fingertip has pushed into it and moves its cap to match.
   - Each container checks `GameManager.IsCurrent(...)` before doing anything:
     - `WallSafe` reads the handle and door angles.
     - `Screwdriver` snaps onto screws and turns them.
     - `LeverSafe` reads both lever angles.
   - `GameManager` adds the frame time to the timer, unless the game is won.
2. **`FixedUpdate`.** Each held `PhysicsGrabbable` moves toward the hand:
   - free objects get their velocity set;
   - hinged objects (handles, levers) get pushed with a spring force.
3. **PhysX simulates the step.** It moves the held and loose objects, enforces the hinge limits and springs, and stops everything at the walls.

---

## The game states (`GameState.cs`, `GameManager.cs`)
**What the code does.**
- `GameState` is an enum that lists the steps in play order. `GameManager` stores exactly **one** current state.
- Containers ask **`IsCurrent(state)`** before reacting. The numpad ignores keys, the screwdriver won't snap onto screws, the grid won't snap tiles and the levers aren't checked unless it is their turn.
- A container calls **`CompleteStage(state)`** when it is done. The manager only advances if that is the current state, so a stage can never be completed twice or out of order. Because the enum is in play order, the next state is simply `State + 1`.
- Every change raises the **`StateChanged`** event. `HintSystem` listens to it to take down the current hint.
- Entering **`Won`** stops the timer (`Update` only adds time while the state is not `Won`) and shows the win message.

`SimonBox` has its own small state machine inside the `PlaySimon` state (`Phase`: Idle → ShowingPattern → WaitingForPlayer → Finished). Presses only count during `WaitingForPlayer`.

**Reset** reloads the scene with `SceneManager.LoadScene`. That restores every container, the timer, the hints and the candy without any per-object reset code, and picks a new code and a new Simon sequence.

---

## The containers

### Doors, latches and handles (`HingedDoor.cs`)
The wall safe, the numpad safe and the electronic box all have a door on a **`HingeJoint`**, hinged on the left and swinging left.
- **The hinge's upper limit is the latch.** While locked it is **1°**, so tugging the handle barely moves the door, and it rattles against the latch. Solving the container raises the limit (165° for the wall safe, 110° for the others), and the player pulls the door open.
- **Doors can only be grabbed by their handles.** The door panel has no `Grabbable`, so touching the surface does nothing. Each handle is a `PhysicsGrabbable` on a child object that moves the door's Rigidbody (see Interaction).
- While the door swings it plays a hinge squeak, picked at random from three recordings (`squeakSounds`), one at a time through an `AudioSource` on the door. The latch clunks open when it unlocks.

### 1. Wall safe (`WallSafe.cs`, `SafeHandle.cs`)
- It has two handles: a spoked wheel and a grip bar on the right edge.
- The spoked wheel is a **scripted rotary constraint** (`SafeHandle`). It only spins about its own axle, up to two full turns (±720°). Each frame it turns by however far the hand has moved around the axle (`Vector3.SignedAngle` on the hand direction, flattened onto the wheel's plane), with a ratchet click every 15°. Because it adds up these small steps, the player can let go, grab another spoke and keep turning.
- Before unlocking, the grip bar can only rattle the door against the latch.
- After **two full turns** (720°) either way, the latch opens. The wheel stops turning and becomes a second pull handle (its `SafeHandle` is disabled and a `PhysicsGrabbable` on the same object is enabled). The hand that turned it keeps holding, now pulling the door.
- **Done when** the door is pulled past 70°.

### 2. Numpad safe (`NumpadSafe.cs`)
- When the scene loads, **a random digit is picked for each of the four colored blanks** and written on the matching hidden label:

  | Color | Where the number is hidden |
  |---|---|
  | Blue | inside face of the wall-safe door |
  | Green | inside right wall of the wall safe |
  | Red | top of the numpad safe |
  | Yellow | top-left of the numpad-safe door |

- The screen's blanks are green, red, yellow, blue.
- Keys 0–9 fill the blanks, **C** clears and **OK** checks.
- **Wrong code:** a buzz, and WRONG in red for 1.5 s, then the blanks clear.
- **Right code:** a two-note chime, OPEN in green, and the latch opens.
- **Done when** the door is pulled past 60° by its handle.

### 3. Wooden crate (`ScrewCrate.cs`, `Screw.cs`, `Screwdriver.cs`)
The lid is held by four screws, and the screwdriver lies on a ledge in front of the crate. It has a grip point, so it always sits in the fist pointing forward, the way you would hold a real one. Three ribs run along its handle, one of them yellow, so you can see it turn.

- **Snapping on.** While held, the screwdriver snaps onto a screw when its tip is within **4 cm** of the head **and** it is within **45°** of the screw's axis.
  * From then on, the script places it exactly on the screw's axis with its tip on the head. Its Rigidbody is kinematic and it stops following the hand, so only your wrist's twist moves it.
  * While snapped it also ignores collisions (`detectCollisions = false`), so it can't knock into the crate or safe walls. Its knock sound stays muted for 0.3 s after it unsnaps, while it swings back to the hand.
  * It unsnaps if you pull back 8 cm, move 15 cm sideways, tilt more than 55°, or let go.
- **Turning.** Each frame the script measures how far the hand's "up" direction has rotated about the screw's axis. The screwdriver turns **1.5×** that amount, so a screw comes out with about 480° of wrist twisting in the unscrewing direction instead of 720°.
  * **It works like a ratchet.** The first clear twist (10°) after snapping on picks the unscrewing direction for that screw. Twisting that way turns the screw; twisting back is a free return stroke (the screwdriver turns back, the screw doesn't). So the natural motion is a repeated twist one way.
  * To use the other direction, lift the screwdriver off and snap it on again.
  * There is a ratchet click (sound and haptic) every 30° of turning.
- **Screw.** Each `Screw` is a **scripted screw constraint**: every degree turned also backs it out along its axis (1.2 cm over 720°). When it is out it tinks, gets a Rigidbody, falls, and is destroyed 1.2 s later.
- **Lid.** With all four screws out, the lid becomes grabbable. **Done when** it is pulled 15 cm away; you can drop or throw it anywhere.

### 4. Stone box (`TileGrid.cs`, `PuzzleTile.cs`, `SlidingPanel.cs`)
- The front has a shallow recess with a **5 × 5 grid of 4.5 cm squares**. Eight tiles are stacked in front of it, all different shapes and 25 squares in total:

  | Tile | Squares |
  |---|---|
  | L, T, S, square | 4 each |
  | line, corner | 3 each |
  | domino | 2 |
  | single | 1 |

- **Snapping.** A tile can snap when it is within **5 cm** of the grid's surface.
  * Its rotation is rounded to the **closest of 8 grid-aligned rotations**: 4 turns, face up or face down. So it lands the way you were holding it.
  * Its origin square is rounded to the nearest cell.
  * Every square must land on an **empty cell inside the grid**, so tiles can't overlap or hang off the edge.
- While a tile is held near a valid spot, a see-through ghost shows where it will go. Letting go places it (with a stone clack): the tile becomes kinematic and is attached to the front panel. Grabbing a placed tile takes it off the grid again.
- **Done when** all 25 cells are covered. The tiles are then locked, and the front is a **scripted slider** (`SlidingPanel`): it grinds 40 cm straight down into the floor over 2.5 s.
- Placed tiles have Rigidbody **interpolation switched off**. Interpolation smooths a body using its own physics position and ignores movement of its parent, which made the tiles lag behind the sliding panel.

One solution, bottom row first (O = square, I = line, C = corner, D = domino, 1 = single):
```
row 4:  C C S 1 D
row 3:  C T S S D
row 2:  T T T S L
row 1:  O O L L L
row 0:  O O I I I
```

### 5. Electronic box (`SimonBox.cs`)
- There is a white button in the middle and red, blue, yellow and green buttons around it. The colored ones start grayed out.
- When the scene loads, **a random sequence of 6 colors is picked**, never the same color twice in a row.
- Pushing white starts the game: round N flashes the first N + 2 colors, so the four rounds have 3, 4, 5 and 6 flashes. Each color has its own tone.
- A wrong push buzzes, blinks all the buttons twice and grays them out again; push white to restart from round 1.
- Winning round 4 lights every button, chimes and opens the latch. **Done when** the face is pulled past 60° by its handle.

### 6. Gold safe (`LeverSafe.cs`)
- Two levers sit on the front, one at each side, pivoting at the safe's mid-height and starting **straight up**.
- Each is a **`HingeJoint`** with limits 0–175°, so it can swing toward you and **all the way down**. Its **spring** pulls it back upright, so a lever pulled on its own swings back.
- A lever counts as pulled at **160°** (pointing down), with a clunk.
- **Done when** both levers are pulled in the same frame, so you need one hand on each.
- Instead of swinging, the door **fades away** over 1.5 s (its transparent material's alpha goes to 0) with a chime and a short win jingle, showing the candy bowl.
- The candies are grabbable: you can take them out of the bowl.

---

## Interaction (`HandController.cs`, `Grabbable.cs`, `PhysicsGrabbable.cs`, `PushButton.cs`, `Highlight.cs`)
- **Hands.** Each controller is moved by Unity's Input System `TrackedPoseDriver` (OpenXR grip pose) and shows a simple hand with jointed fingers. The trigger, grip and haptics are read through **usage bindings** (`{TriggerButton}`, `{GripButton}`, `{Haptic}`), so the same code works with Quest 2 and Quest 3 controllers. Both hands run the same script.
- **Pointing (grip).** Holding grip curls the middle, ring and little fingers and the thumb in toward the palm (each finger's knuckle rotates 100°), leaving the index finger pointing out.
- **Pushing buttons** (`PushButton`). Buttons are pushed physically, not with the trigger.
  * Each frame a button converts each fingertip into its own local space. If the fingertip is over the cap and past its front face, the cap moves in by that much: a scripted slider, up to 1–1.5 cm.
  * At 70% of the way in it fires `onPressed`, clicks and sends a short haptic pulse. It springs back out at 8 cm/s.
  * **One press per push.** After firing, a button re-arms only once no finger has pushed it for 0.05 s. Buttons also start out un-armed. Without that, RESET fired over and over: it reloads the scene, and the new button found the finger still in it (or the hand not yet tracked for a frame) and pressed itself again.
  * When pointing, only the index fingertip pushes. With an open hand, the index and middle fingertips both push. The ring and little fingers are left out because they sit a whole numpad row lower and would press the wrong key. The hand model stays visible.
  * Buttons are only highlighted by hints, never on hover.
- **Grabbing** (`Grabbable`).
  * Holding the trigger near a grabbable object grabs the closest one, which is tinted **blue** with a small haptic tick. The hand model hides until the trigger is released.
  * The object keeps the position it had in the hand. The screwdriver is the exception and snaps to its grip point.
  * Either hand can take an object out of the other hand.
- **Moving held objects** (`PhysicsGrabbable`). Held objects are moved by physics, never by setting their transform, so **walls and other colliders stop them even while held**.
  * Free objects (screwdriver, tiles, lid, candy): each physics step, the script sets the Rigidbody's linear and angular velocity to whatever reaches the hand's pose in one step, capped at 6 m/s.
  * Hinged objects (door handles, levers): the script pulls the exact point that was grabbed toward the hand with a damped spring, `a = 250·(hand − point) − 25·v_point`, applied with `AddForceAtPosition`. A handle is a child of its door and moves the door's Rigidbody (`GetComponentInParent<Rigidbody>()`); the hinge decides how it can move.
  * If an object gets stuck more than 40 cm from the hand (20 cm for the levers), the hand lets go.
- **Gravity while held.**
  * Gravity is switched off while an object is held and restored when it is let go.
  * The normal gravity setting is remembered once at start. Reading it at grab time went wrong when an object was taken from the other hand, because gravity was already off then.
  * On release the body is explicitly woken. An object held still against a wall can be put to sleep by the physics engine, and turning gravity back on does not wake a sleeping body, so before this fix it floated in mid-air.
- **Staying in the room.** The room is fully enclosed by colliders, and loose objects use **ContinuousSpeculative** collision detection. As a safety net, any loose object that leaves the room's bounds (`GameManager.playArea`) is put back where it started.

## Detection
| What | How |
|---|---|
| What a hand can grab | `Physics.OverlapSphereNonAlloc` with a 6 cm radius around the palm. The collider whose surface is closest wins (`Collider.ClosestPoint`); ties go to the closer collider centre. It then walks up the hierarchy to the first **enabled** `Grabbable`, so door panels (which have none) are never grabbed. |
| A button being pushed | Each fingertip (radius 9 mm) converted into the button's local space: over the cap (within its half-width) and past the cap's front face. Depth ≥ 70% of travel = pressed. |
| Wall safe | Wheel turned ≥ 720° (two full turns) releases the latch. Door hinge angle ≥ 70° completes the stage. |
| Numpad safe / electronic box | Correct code / Simon win releases the latch. Door angle ≥ 60° completes the stage. |
| Screwdriver snapping on | Tip within 4 cm of a screw head **and** within 45° of its axis. Twist measured with `Vector3.SignedAngle` about the axis; only twists in the chosen direction turn the screw. |
| Crate lid removed | Lid more than 15 cm from where it started. |
| Tile placement | Within 5 cm of the grid's surface, rounded to a grid rotation and cell, every square on an empty cell inside the grid. The grid is full when all 25 cells have an owner. |
| Levers | Both hinge angles ≥ 160° (pulled all the way down) in the same frame. |

## Constraints
| Constraint | Type | Used for | Settings |
|---|---|---|---|
| Hinge with a latch | `HingeJoint` limits | all three doors | 0–1° while locked, then 0–165° / 0–110° |
| Hinge with a spring | `HingeJoint` | gold-safe levers | 0–175° (up to down), spring back to upright |
| Rotary | script (`SafeHandle`) | wall-safe wheel | one axis, ±720° (two turns) |
| Ratchet | script (`Screwdriver`) | screwdriver on a screw | only the chosen direction turns the screw |
| Screw | script (`Screw`) | crate screws | turning backs it out 1.2 cm over 720° |
| Axis lock | script (`Screwdriver`) | screwdriver on a screw | stays on the screw's axis, only twists |
| Slider | script (`SlidingPanel`) | stone-box front | one straight line, 40 cm down |
| Slider | script (`PushButton`) | every button cap | one axis, 1–1.5 cm of travel, springs back |

---

## Hints, timer and prize (`HintSystem.cs`, `CandyBowl.cs`, `GameManager.cs`)
* **Hints.** Pushing **HINT** shows a hint for the current state on the screen above it, and the parts that matter pulse **yellow**:

  | State | Highlighted parts |
  |---|---|
  | Wall safe | wheel, grip bar |
  | Numpad safe | the four code plates, door handle |
  | Crate | screwdriver, screws, lid |
  | Stone box | tiles, grid |
  | Electronic box | white button, face handle |
  | Gold safe | levers |

  The highlight fades out after **4 seconds**; pushing HINT again highlights them again. The text stays until that step is done.
* **Candy.** There is one hint per state, so 6 possible hints, and the bowl starts with 6 candies. Only the **first** time each state's hint is shown removes a candy; showing it again is free. Taking every hint leaves the bowl empty.
* **Timer.** The board above the safe shows mm:ss from when the scene loads and stops when the game is won.
* **Win message.** `Congrats! You won using 0 hints!`, or `Congrats! …But you used X hints!` ("hint" when X is 1). It appears on the timer board and the hint screen.
* **RESET.** The second wall button reloads the scene: all containers, the timer, the hints and the candy start over, with a new code and Simon sequence.

## Sound (`Sounds.cs`, `ImpactSound.cs`)
Almost every sound is generated in code when the game starts, from sine waves, square waves, filtered noise and simple fades. The exception is the door hinge squeak: three recorded clips in `Assets/SafeGame/Audio` (imported as mono so they can be placed in 3D), played by `HingedDoor`. Sounds are played at the object in 3D (`AudioSource.PlayClipAtPoint`, or the door's own `AudioSource`), so they come from the right place.

| Event | Sound |
|---|---|
| Button pushed | click |
| Code right / wrong | two rising notes / low buzz |
| Hint | two-note chime |
| Latch released | heavy clunk |
| Locked door tugged | rattle |
| Door swinging | hinge squeak (one of three recordings) |
| Wheel turning, screwdriver snapping on and turning | ratchet ticks |
| Screw falling out | metallic tink |
| Tile placed | stone clack |
| Stone front sliding | low grinding rumble |
| Simon flashes / mistake / win | a tone per color / buzz / chime |
| Lever pulled | clunk |
| Gold door opening | chime and a four-note win jingle |
| Candy picked up | pop |
| Lid, screwdriver, tiles or candy hitting something | thud, tink or clack, louder for faster hits (`ImpactSound`) |

## Making it playable
* **Everything in reach.** The six containers are nested but their fronts are stepped back only a little at a time, so the deepest one stays reachable from the starting spot. The innermost levers are about 0.75 m in front of the starting head position, which needs a small lean.

  | Container | Front (m from the safe face) | Size (w × h) |
  |---|---|---|
  | Wall safe door | −0.06 | 0.92 × 0.87 m |
  | Numpad safe door | 0.015 | 0.70 × 0.60 m |
  | Crate lid | 0.19 | 0.56 × 0.46 m (screwdriver on a 10 cm ledge in front) |
  | Stone box grid | 0.31 | 0.44 × 0.38 m (tiles on a 10 cm ledge in front) |
  | Electronic box face | 0.35 | 0.34 × 0.30 m |
  | Gold safe | 0.45 | 0.29 × 0.20 m (levers 23 cm apart) |

* **Forgiving inputs.**
  * The wheel turns either way.
  * The screwdriver snaps on from 4 cm, turns 1.5× the wrist, and works like a ratchet in whichever direction you start.
  * Tiles snap to the nearest rotation and show a ghost first.
  * Numpad keys are 4.2 cm wide.
* **No lost grip.** When the wheel releases the latch, the same hand carries straight on pulling the door.
* **Clear feedback.**
  * Blue grab highlight and haptics.
  * Buttons sink under your finger.
  * Locked doors rattle.
  * WRONG / OPEN on the numpad.
  * Screws visibly back out.
  * Simon blinks on a mistake.
  * A sound for every event.

---

## What I checked
These were measured in the editor with temporary scripts that moved the hands, fingertips and triggers; the scripts are not part of the project. Grip-to-point can't be pressed without a headset, so pointing itself was checked visually only.

| Check | Result |
|---|---|
| HINT pushed with a fingertip | cap went in 15 mm, hint shown, 1 candy used |
| Hint highlight on the wheel | yellow at 1 s, back to normal by 5.5 s, text still shown |
| Wall-safe grip bar tugged while locked | door stopped at the 1° latch (1.00°) |
| Wheel turned in 170° strokes, re-gripping a spoke each time | still latched at −169°, −339°, −508°, −678°; latch released at −720° on the fifth stroke, same hand switched to pulling the door |
| Wall-safe door pulled to 100° | a hinge squeak played while it swung (hinge_creak2) → EnterCode |
| Numpad door handle tugged while locked | stopped at the latch |
| Fast taps 1, 1, 7, 7 (about 4.5 per second) | typed "1177" |
| Numpad, random code read from the labels | wrong code: WRONG and cleared; right code: OPEN; door then pulled by its handle to 85° → UnscrewCrate |
| Open hand pushing numpad keys (before the fix) | ring/little fingers pressed the key below; fixed by using only index + middle fingertips |
| Screwdriver brought within 3 cm, tilted 18° | snapped on with its tip exactly on the head (0.000 m) |
| Wrist twisting back and forth ±70° on a screw | ratchet: screw out after ~486° of wrist in the chosen direction (the return strokes don't count) |
| After picking a direction, 400° of twisting the other way | screw moved 0.00 mm |
| Lifted off, snapped on again, twisted the other way | that direction now unscrews it; all 4 screws out, lid freed |
| Screwdriver snapped on, then pulled off | collisions off while snapped, back on after; the yellow rib turned 90° for a 60° wrist twist |
| Screwdriver held still against a wall for 2.5 s, then let go | fell (before the fix it could float) |
| Screwdriver taken from the other hand, then let go | fell, gravity on |
| Tiles placed, front sliding | tiles stayed on the panel with 0.00 mm drift (before the fix they lagged) |
| Electronic-box face tugged while locked | stopped at the latch |
| Random Simon sequence learned by watching the lights | 4 rounds passed, no color repeated twice in a row; face pulled to 82° → PullLevers |
| One lever pulled from upright all the way down, then let go | reached 172° (knob 6 cm below the pivot), sprang back to 0°, state unchanged |
| Both levers pulled together | not won at horizontal (77°); won at 172° → Won, message "Congrats! You won using 0 hints!" |
| Candy grabbed and carried 40 cm, then dropped | followed the hand, fell to the floor below |
| RESET pushed and the finger kept in it for 3 s (as a tracked hand would), then pushed again | exactly one reload per push (before the fix: 7 reloads in 3 s); state OpenWallSafe, timer 00:00 |

**Fixed timestep: 1/72 s.** It matches the Quest's 72 Hz display, so held objects move exactly once per displayed frame, without the lag or double steps a mismatched rate gives. Unity's default of 1/50 s would make held objects visibly stutter at 72 Hz.

---

## Controls (controllers only)
| Input | Action |
|---|---|
| Trigger near an object (hold) | grab it; release to let go |
| Trigger near an object in the other hand | take it from that hand |
| Grip (hold) | point the index finger |
| Push a button with a fingertip | press it (easiest while pointing) |
| **HINT** button (wall, right of the safe) | show a hint for the current step |
| **RESET** button | restart everything |

Both hands work the same. There is no locomotion: you stand in front of the safe (floor-level tracking).

## Project layout
All code is in `Demo3/Assets/SafeGame/Scripts`:
* `Core/`:
  * `GameState`: the list of states
  * `GameManager`: the state machine, timer, win message and reset
  * `HintSystem`: hints, fading highlights and the candy cost
  * `CandyBowl`: one candy per unused hint, with a pop when picked up
  * `Sounds`: the generated sound effects
  * `ImpactSound`: knocks when objects hit things
* `Interaction/`:
  * `HandController`: grab detection, trigger, grip pointing, fingertips, haptics
  * `Grabbable`: base for held objects
  * `PhysicsGrabbable`: velocity and spring following, gravity handling
  * `SafeHandle`: rotary wheel
  * `PushButton`: physically pushed button
  * `Highlight`: blue grab tint and fading yellow hint
* `Containers/`:
  * `HingedDoor`: hinge latch, squeak, rattle
  * `WallSafe`
  * `NumpadSafe`
  * `ScrewCrate`, `Screw`, `Screwdriver`
  * `TileGrid`, `PuzzleTile`, `SlidingPanel`
  * `SimonBox`
  * `LeverSafe`

The scene is `Demo3/Assets/Scenes/SafeRoom.unity`. Its materials are in `Demo3/Assets/SafeGame/Materials` and the hinge squeak recordings in `Demo3/Assets/SafeGame/Audio`.

## Deployment
* **Settings:**
  * Android, IL2CPP, ARM64, minimum API 26.
  * OpenXR with the Meta Quest feature and the Oculus Touch / Meta Quest Touch Plus controller profiles.
  * Package `com.scarletparadoxg.safecracker`.
  * Physics: fixed timestep 1/72 s, solver iterations 12.
* **Build:** File ▸ Build Profiles ▸ Android ▸ Build. The APK goes to `Demo3/Builds/SafeCracker.apk`. Unity also puts its Burst debug and IL2CPP backup folders in `Builds/`; the whole folder is ignored by git.
* **Install:** `adb install -r SafeCracker.apk`, or use Meta Quest Developer Hub.

## Video
_TODO: link._

## Release
_TODO: link to the GitHub Release with the APK._

## Third-party assets
* Hinge squeak sound effects (`hinge_creak.mp3`, `hinge_creak2.mp3`, `hinge_creak3.mp3`): https://www.youtube.com/watch?v=cXZG4ogKPkE
* Everything else is made in the project: models from Unity primitives with plain URP materials, and all other sounds generated in code.
* Text uses TextMeshPro's default font (LiberationSans SDF), which ships with Unity.

## Known limitations
* Hands are simple models built from primitives. The fingers curl for pointing, but they don't wrap around held objects, and the hand doesn't collide with buttons; it can pass through a button after pushing it fully in.
* Hand reach (6 cm), the screwdriver snap distances and the door/lever pull strength were tuned with scripted hand movements in the editor; they may need small adjustments after more play-testing on the headset.
* Generated sounds are simple: the stone grinding and rattles are approximations.
* Reset reloads the whole scene, which causes a brief hitch.
* Quest runs apps at 72 Hz by default. The project caps the frame rate at 72 but does not request a refresh rate through an OpenXR extension.
