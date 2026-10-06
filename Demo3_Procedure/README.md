# Demo3: Safe Cracker (Meta Quest)

A single-user VR puzzle game for Meta Quest, built in Unity 6 (6000.5) with OpenXR and URP.
You stand in front of a large wall safe and open six containers, each one sitting inside the last: a steel wall safe, a numpad safe, a screwed-shut wooden crate, a stone tile-puzzle box, an electronic Simon Says box and a gold lever safe. The prize in the middle is a bowl of candy. A timer above the safe runs until you reach it, and every hint you take costs one candy.

There is no locomotion. Everything you need is within arm's reach of where you start, and you interact only with the tracked controllers.

The project is a showcase of four basics, kept deliberately simple and readable:
* **Game states:** one state machine decides which container is active.
* **Interaction:** hands that highlight, grab and press.
* **Detection:** how the game notices what the hands and tools are touching.
* **Constraints:** hinges, a screw, a slider and a rotary handle.

The game moves through seven states, one per container plus the win:

```
 OpenWallSafe ──► EnterCode ──► UnscrewCrate ──► SolveTilePuzzle ──► PlaySimon ──► PullLevers ──► Won
 turn handle,     colored       4 screws out,    8 tiles cover       repeat 4       both levers   timer stops,
 pull door        code 6184     pull lid off     the 5×5 grid        rounds         at once       candy revealed
      ▲                                                                                              │
      └──────────────────────────────────── RESET reloads the scene ◄─────────────────────────────────┘
```

How they interact:
* Each container only reacts while the game is in its state, so the puzzles can only be solved in order.
* Solving a container moves the game to the next state, and that change is what clears the current hint.
* Opening one container exposes the next. The numpad code is hidden on surfaces that can only be seen once the wall safe is open.
* The hint system reads the current state to choose which hint to show and what to highlight.

---

## How a frame runs
Unity draws at **72 Hz** and advances physics in **fixed steps of 1/72 s** (Project Settings ▸ Time ▸ Fixed Timestep = 1/72), so there is one physics step per displayed frame. Each frame:

1. **`Update` on the scripts.**
   - Each `HandController` finds the closest usable object near its palm and highlights it. It then reads its trigger: a press presses a button or grabs an object, and a release lets go.
   - Each container checks `GameManager.IsCurrent(...)` before doing anything. For example, `WallSafe` reads the handle and door angles, `Screwdriver` measures the twist on a screw, and `LeverSafe` reads both lever angles.
   - `GameManager` adds the frame time to the timer, unless the game is won.
2. **`FixedUpdate`.** Each held `PhysicsGrabbable` sets its Rigidbody's velocity (free objects) or pushes it with a spring force (hinged objects) toward the hand.
3. **PhysX simulates the step.** It moves the held and loose objects, enforces the hinge limits, motors and springs, and stops everything at the walls.

---

## The game states (`GameState.cs`, `GameManager.cs`)
**What the code does.**
- `GameState` is an enum that lists the steps in play order.
- `GameManager` stores exactly **one** current state.
- Containers ask **`IsCurrent(state)`** before reacting. The numpad ignores keys, the screwdriver doesn't turn screws, the grid doesn't snap tiles and the levers aren't checked unless it is their turn.
- A container calls **`CompleteStage(state)`** when its puzzle is solved. The manager only advances if that is the current state, so a stage can never be completed twice or out of order. Because the enum is in play order, the next state is simply `State + 1`.
- Every change raises the **`StateChanged`** event. `HintSystem` listens to it to take down the current hint.
- Entering **`Won`** stops the timer (`Update` only adds time while the state is not `Won`) and shows the win message.

`SimonBox` has its own small state machine inside the `PlaySimon` state (`Phase`: Idle → ShowingPattern → WaitingForPlayer → Finished). Presses only count during `WaitingForPlayer`.

**Reset** reloads the scene with `SceneManager.LoadScene`. That puts every container, the timer, the hints and the candy back to their starting values without any per-object reset code.

---

## The containers

### 1. Wall safe (`WallSafe.cs`, `SafeHandle.cs`, `HingedDoor.cs`)
- The steel door hangs on a **`HingeJoint`** with limits 0–165°. It starts locked: its Rigidbody is kinematic, so physics cannot move it.
- The spoked handle is a **scripted rotary constraint** (`SafeHandle`). It only spins about its own axle, clamped to ±90°. While held, it turns by the angle the hand has moved around the axle (`Vector3.SignedAngle` on the hand direction, flattened onto the handle's plane).
- At 80° either way the door unlocks: the Rigidbody is made dynamic and nudged open a few degrees. The handle's script is then disabled, so touching the handle now grabs the door it is mounted on. The hand that turned the handle keeps holding, now pulling the door.
- The player must physically pull the door open, by the handle or the grip bar. At 70° the stage is complete.

### 2. Numpad safe (`NumpadSafe.cs`)
- The screen shows four blanks: green, red, yellow and blue. The matching digits are hidden on surfaces that are only visible once the wall safe is open:

  | Color | Digit | Where |
  |---|---|---|
  | Blue | 4 | inside face of the wall-safe door |
  | Yellow | 8 | top-left of the numpad-safe door |
  | Red | 1 | top of the numpad safe |
  | Green | 6 | inside right wall of the wall safe |

- The code is **6184**. Keys 0–9 fill the blanks, **C** clears and **OK** checks. A wrong code shows WRONG in red for 1.5 s, then clears so the player can try again.
- The right code shows OPEN in green and turns on the door hinge's **motor**, which swings it to 110°.

### 3. Wooden crate (`ScrewCrate.cs`, `Screw.cs`, `Screwdriver.cs`)
- The lid is held by four screws. The screwdriver lies on a ledge in front of the crate. It has a grip point, so it always sits in the fist pointing forward, the way you would hold a real one.
- **Detection.** While held, the screwdriver engages a screw when its tip is within **3 cm** of the screw head **and** it is within **40°** of the screw's axis.
- **Twist.** Each frame the script takes the screwdriver's "up" direction, flattens it onto the plane the screw turns in, and measures how far it has rotated about the screw's axis. Both directions count, so twisting the wrist back and forth works.
- Each **`Screw`** is a **scripted screw constraint**: every degree turned also backs it out along its axis (1.2 cm over the 720° needed). When it is out it gets a Rigidbody, falls, and is destroyed 1.2 s later.
- With all four out, the lid becomes grabbable. Pulling it 15 cm away completes the stage, and you can drop or throw the lid anywhere.

### 4. Stone box (`TileGrid.cs`, `PuzzleTile.cs`, `SlidingPanel.cs`)
- The front has a shallow recess with a **5 × 5 grid of 4.5 cm squares**. Eight tiles are stacked in front of it, all different shapes and 25 squares in total:

  | Tile | Squares |
  |---|---|
  | L, T, S, square | 4 each |
  | line, corner | 3 each |
  | domino | 2 |
  | single | 1 |

- **Snapping.** A tile can snap when it is within **5 cm** of the grid's surface.
  * Its rotation is rounded to the **closest of 8 grid-aligned rotations**: 4 turns, face up or face down. So it lands the way you were holding it, and flipping a tile over works.
  * Its origin square is rounded to the nearest cell.
  * Every square must land on an **empty cell inside the grid**, so tiles can't overlap or hang off the edge.
- While a tile is held near a valid spot, a see-through ghost shows where it will go. Letting go places it: the tile becomes kinematic and is attached to the front panel. Grabbing a placed tile takes it off the grid again.
- When all 25 cells are covered, the tiles are locked and the front is a **scripted slider** (`SlidingPanel`): it moves only along one straight line, 40 cm down into the floor, over 2.5 s.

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
- Pressing white plays a **fixed** sequence: red, yellow, blue, green, red, blue. Round N flashes the first N + 2 of these, so the four rounds have 3, 4, 5 and 6 flashes.
- A wrong press blinks all the buttons twice and grays them out again; press white to restart from round 1.
- Winning round 4 lights every button and turns on the face's hinge **motor**, which swings it open to the left.

### 6. Gold safe (`LeverSafe.cs`)
- Two levers sit on the front, one at each side. Each is a **`HingeJoint`** with limits 0–55° and a **spring** that pulls it back to 0, so a lever pulled on its own springs back up.
- The safe opens when **both levers are past 30° in the same frame**, so you need one hand on each.
- Instead of swinging, the door **fades away** over 1.5 s (its transparent material's alpha goes to 0) and then disappears, showing the candy bowl.

---

## Interaction (`HandController.cs`, `Interactable.cs`, `Highlight.cs`, `PushButton.cs`, `Grabbable.cs`, `PhysicsGrabbable.cs`)
- **Hands.** Each controller is moved by Unity's Input System `TrackedPoseDriver` (OpenXR grip pose) and shows a simple hand model. The trigger and haptics are read through **usage bindings** (`{TriggerButton}`, `{Haptic}`), so the same code works with Quest 2 and Quest 3 controllers. Both hands run the same script.
- **Highlighting.**
  * The closest usable object near a hand is tinted **blue**, with a tiny haptic tick.
  * Objects pointed at by a hint pulse **yellow**.
  * The tint is applied with a `MaterialPropertyBlock`, so the material assets are never changed.
  * Only **enabled** `Interactable`s highlight. Disabling the component is how locked things, such as the wall-safe door and the screwed-on lid, stay inert until their turn.
- **Buttons** (`PushButton`). A trigger press near a button fires its `onPressed` event and a short haptic pulse, and the cap sinks in and springs back out. The hand stays visible.
- **Grabbing** (`Grabbable`).
  * Holding the trigger near an object grabs it. The hand model hides until the trigger is released.
  * The object keeps the position it had in the hand. The screwdriver is the exception and snaps to its grip point.
  * Either hand can take an object out of the other hand.
- **Moving held objects** (`PhysicsGrabbable`). Held objects are moved by physics, never by setting their transform, so **walls and other colliders stop them even while held**.
  * Free objects (screwdriver, tiles, lid): each physics step, the script sets the Rigidbody's linear and angular velocity to whatever reaches the hand's pose in one step, capped at 6 m/s.
  * Hinged objects (doors, levers): the script pulls the exact point that was grabbed toward the hand with a damped spring, `a = 250·(hand − point) − 25·v_point`, applied with `AddForceAtPosition`. The joint decides how the object can move.
  * If an object gets stuck more than 40 cm from the hand (20 cm for the levers), the hand lets go.
- **Staying in the room.**
  * The room is fully enclosed by colliders, and held and loose objects use **ContinuousSpeculative** collision detection.
  * As a safety net, any physics object that leaves the room's bounds (`GameManager.playArea`) is put back where it started.

## Detection
| What | How |
|---|---|
| What a hand can use | `Physics.OverlapSphereNonAlloc` with a 6 cm radius around the palm. The collider whose surface is closest wins (`Collider.ClosestPoint`); ties go to the closer collider centre. It then walks up the hierarchy to the first **enabled** `Interactable`. |
| Wall safe | Handle angle ≥ 80° unlocks the door. Door hinge angle ≥ 70° completes the stage. |
| Screwdriver on a screw | Tip within 3 cm of the head **and** within 40° of the screw's axis. The twist is measured with `Vector3.SignedAngle` about the axis. |
| Crate lid removed | Lid more than 15 cm from where it started. |
| Tile placement | Within 5 cm of the grid's surface, rounded to a grid rotation and cell, every square on an empty cell inside the grid. The grid is full when all 25 cells have an owner. |
| Levers | Both hinge angles ≥ 30° in the same frame. |

## Constraints
| Constraint | Type | Used for | Settings |
|---|---|---|---|
| Hinge with limits | `HingeJoint` | wall-safe door | 0–165°, pulled by hand |
| Hinge with motor | `HingeJoint` | numpad-safe door, electronic-box face | 0–110°, motor 80°/s |
| Hinge with spring | `HingeJoint` | gold-safe levers | 0–55°, spring back to 0° |
| Rotary | script (`SafeHandle`) | wall-safe handle | one axis, ±90° |
| Screw | script (`Screw`) | crate screws | turning backs it out 1.2 cm over 720° |
| Slider | script (`SlidingPanel`) | stone-box front | one straight line, 40 cm down |

Every swinging door is hinged on its left and swings left, so the wall to the right of the safe always stays clear for the hint screen and buttons.

---

## Hints, timer and prize (`HintSystem.cs`, `CandyBowl.cs`, `GameManager.cs`)
* **Hints.** The **HINT** button on the wall shows a hint for the current state on the screen above it and makes that state's objects pulse yellow. Examples: the handle and door, the four code plates, the screwdriver, screws and lid, the tiles, the white button, the levers. The hint disappears as soon as the state changes.
* **Candy.** There is one hint per state, so 6 possible hints, and the bowl starts with 6 candies. The **first** time each state's hint is shown, one candy is removed; showing the same hint again is free. Taking every hint leaves the bowl empty.
* **Timer.** The board above the safe shows mm:ss from when the scene loads and stops when the game is won.
* **Win message.** `Congrats! You won using 0 hints!`, or `Congrats! …But you used X hints!` ("hint" when X is 1). It appears on the timer board and the hint screen.
* **RESET.** The second wall button reloads the scene: all containers, the timer, the hints and the candy start over.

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
  * The handle turns either way.
  * Screws count twisting in both directions.
  * Tiles snap to the nearest rotation and show a ghost first.
  * The numpad keys are 4.2 cm wide so the closest one is easy to pick.
* **No lost grip.** When the handle unlocks the door, the same hand carries straight on pulling the door.
* **Clear feedback.**
  * Blue hover tint and haptics.
  * Buttons sink when pressed.
  * WRONG / OPEN on the numpad screen.
  * Screws visibly back out.
  * Simon blinks on a mistake.

---

## What I checked
These were measured in the editor with temporary scripts that moved the hands and pressed the triggers; the scripts are not part of the project.

| Check | Result |
|---|---|
| Handle turned 88° by moving a hand around its axle | door unlocked at 80°, same hand switched to holding the door |
| Door pulled through a 90° arc | door followed to 90.0°; state → EnterCode |
| Numpad 1234 then 6184 | WRONG, blanks cleared; then OPEN, state → UnscrewCrate |
| Screwdriver on each screw, wrist ±80° for 3 s | all 4 screws out, lid grabbable |
| Lid pulled 0.5 m away | state → SolveTilePuzzle |
| All 8 tiles placed (including turned tiles) | every tile snapped; state → PlaySimon |
| Simon: wrong button, then the full sequence | grayed out after the mistake; face opened after round 4 |
| One lever pulled alone, then released | reached 38°, sprang back to 0°, state unchanged |
| Hint pressed twice in the same state | 1 hint used, 5 candies left |
| Both levers pulled together | state → Won, door faded, message shown, timer stopped |
| RESET | state OpenWallSafe, timer 00:00, 0 hints, 6 candies |

**Fixed timestep: 1/72 s.** It matches the Quest's 72 Hz display, so held objects move exactly once per displayed frame, without the lag or double steps a mismatched rate gives. Unity's default of 1/50 s would make held objects visibly stutter at 72 Hz.

---

## Controls (controllers only)
| Input | Action |
|---|---|
| Trigger near an object (hold) | grab it; release to let go |
| Trigger near a button | press it |
| Trigger near an object in the other hand | take it from that hand |
| **HINT** button (wall, right of the safe) | show a hint for the current step |
| **RESET** button | restart everything |

Both hands work the same. There is no locomotion: you stand in front of the safe (floor-level tracking), and a long press on the Meta button recenters.

## Project layout
All code is in `Demo3/Assets/SafeGame/Scripts`:
* `Core/`:
  * `GameState`: the list of states
  * `GameManager`: the state machine, timer, win message and reset
  * `HintSystem`: hints, highlighting and the candy cost
  * `CandyBowl`: shows one candy per unused hint
* `Interaction/`:
  * `HandController`: hover detection, trigger, grab and release, haptics
  * `Interactable`, `Highlight`: base class and tinting
  * `PushButton`: pressable button with a press animation
  * `Grabbable`: base for held objects
  * `PhysicsGrabbable`: velocity and spring following
  * `SafeHandle`: rotary handle
* `Containers/`:
  * `WallSafe`, `HingedDoor`
  * `NumpadSafe`
  * `ScrewCrate`, `Screw`, `Screwdriver`
  * `TileGrid`, `PuzzleTile`, `SlidingPanel`
  * `SimonBox`
  * `LeverSafe`

The scene is `Demo3/Assets/Scenes/SafeRoom.unity`. Its materials are in `Demo3/Assets/SafeGame/Materials`.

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
None. All models are built from Unity primitives with plain URP materials. Text uses TextMeshPro's default font (LiberationSans SDF), which ships with Unity.

## Known limitations
* Hands are simple open-hand models built from primitives; they don't curl around held objects.
* Hand reach (6 cm), the 720° per screw and the door/lever pull strength were tuned with scripted hand movements in the editor; they may need small adjustments after more play-testing on the headset.
* The Simon sequence and the numpad code are fixed, not randomised, so a returning player already knows them.
* Reset reloads the whole scene, which causes a brief hitch.
* Quest runs apps at 72 Hz by default. The project caps the frame rate at 72 but does not request a refresh rate through an OpenXR extension.
