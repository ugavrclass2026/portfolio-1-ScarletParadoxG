# Demo2: Batting Trainer (Meta Quest)

A single-user baseball batting trainer for Meta Quest, built in Unity 6 (6000.5) with OpenXR and URP.
A two-wheel pitching machine feeds real MLB pitch types. You swing a tracked wood bat, and the trainer tells you what happened: pitch speed, spin and break, exit velocity, launch angle, bat speed, where on the bat you hit it, and how far the ball went. Each swing gets a score, and a session total tracks your progress. Three difficulty levels make it playable for beginners without changing the physics.

The physics follows real baseball closely enough that the ball does what a player expects. Five systems hand the ball to each other:

```
 LAUNCH ─────────► FLIGHT ─────────► CONTACT ─────────► FLIGHT ─────────► SURFACE
 2-wheel machine   gravity + drag    tracked bat:       same forces,      bounce (restitution
 sets speed and    + Magnus (spin)   bounce + friction  new spin decides  + friction), rolling
 spin, aims itself                   -> new spin        carry / hook      resistance
        ▲                ▲
        └── ENVIRONMENT: air density (altitude/temperature) and wind change every flight force ──┘
```

How they interact:
* The machine's spin makes the pitch break.
* Where you hit the ball sets its new spin: undercut it and backspin makes it carry, pull it and sidespin makes it hook.
* Friction during a bounce turns a skidding ball into a rolling one.
* The weather changes every flight force, and the machine's aim takes it into account.

---

## The physics systems

### 1. Launch: two-wheel pitching machine (`PitchingMachine.cs`)
The ball is squeezed between two wheels whose rims move at u₁ and u₂:

* ball speed **v = (u₁ + u₂)/2**
* spin **ω = (u₁ − u₂)/(2R)**: the faster wheel drags its side of the ball forward

Turning the wheel head around the throwing direction changes which way the spin points, and so which way the pitch breaks. The pitch panel shows both wheel rpms.

**Aiming.** The machine "test-throws" the pitch in the trajectory simulator, which is the same physics the real ball will use. It sees where the test pitch would cross the plate, moves its aim point by the miss, and repeats. This converges within 2 mm in a few tries. Targets are 75% strikes; the rest land just off the edges, so taking pitches is trained too.

**Presets.** These are average MLB speeds. Spin and tilt were chosen so each pitch's spin-induced movement matches the MLB average for its type (Baseball Savant 2023–24). Tilt is the direction of that movement on a clock face seen from the catcher (12 = straight up).

| Pitch | mph | spin (rpm) | tilt | break: up / sideways (in) |
|---|---|---|---|---|
| Four-seam fastball | 94 | 1810 | 11:06 | +16 / −8 |
| Sinker | 93 | 1630 | 9:54 | +8 / −15 |
| Changeup | 85 | 1200 | 9:45 | +6 / −14 |
| Slider | 86 | 360 | 2:36 | +1 / +5 |
| Sweeper | 82 | 1130 | 2:51 | +1 / +15 |
| Curveball | 79 | 860 | 4:36 | −10 / +9 |
| Batting practice | 55 | 650 | 12:00 | +14 / 0 |

### 2. Flight: gravity, drag and Magnus (`AeroModel.cs`, `BallFlight.cs`, `TrajectorySimulator.cs`)
PhysX applies gravity. Every physics step, `BallFlight` adds two forces computed from the ball's velocity **relative to the air** (v − wind):

* **Drag** (the lecture-3 quadratic rule): **a = −½ ρ C_D A |v| v / m**, with C_D = 0.35, opposite the motion.
* **Magnus**: **a = ½ ρ C_L A |v|² (ω × v)ˆ / m**, pushing the ball sideways toward where the spin throws it. C_L grows with the spin factor S = Rω/v (Sawicki et al.): C_L = 1.5S for S ≤ 0.1, otherwise 0.09 + 0.6S. Spin about the direction of travel (gyro spin) gives ω × v = 0, so no force.

The Rigidbody's own damping is set to 0, so all air effects come from these two lines. `maxAngularVelocity` is raised from Unity's default of 7 rad/s, which would otherwise erase a 2000 rpm spin (209 rad/s).

`TrajectorySimulator` takes exactly the same steps as PhysX (semi-implicit Euler: v += a·dt, then x += v·dt, same dt), so its predictions match the real ball. The machine aims with it, and at contact it gives the "projected distance". In play, the measured carry matches the projection to within 1 ft.

### 3. Contact: the tracked bat (`TrackedBat.cs`, `BatBallCollision.cs`, `BatModel.cs`)
* **Tracked only.**
  * The bat is attached to one controller's grip pose and is a **kinematic** Rigidbody that follows the controller exactly.
  * There is no grabbing; a button switches hands.
* **Velocity from tracked poses.**
  * Each frame the grip pose is recorded.
  * Linear velocity comes from the last three positions (two frame-to-frame velocities, extrapolated to "now").
  * Angular velocity comes from the rotation change between frames (axis × angle / dt).
  * Any point on the bat then moves at **v = v_grip + ω × r**.
* **Bat model.**
  * A 34 in wood bat described by its radius along its length, used for both collision and the mesh.
  * **COR (bounciness)** is 0.50 at the sweet spot, 6 in from the tip (the BBCOR standard for wood). It falls off toward the end cap and the handle, where a real bat vibrates and stings.
  * The bat feels to the ball like a 0.65 kg mass: during the ~1 ms hit it recoils as a free body, so it acts lighter than its real 0.91 kg.
* **Collision response** (`BatBallCollision.Solve`, an impulse):
  * The approach speed reverses and shrinks by e, with both ball and bat recoiling: J = (1+e)·v_approach / (1/m + 1/M_bat).
  * Friction (μ = 0.5) opposes the ball sliding across the bat and stops once the ball rolls off it. Because friction acts at the ball's edge it changes the spin, which is how **undercut gives backspin and a pulled ball gets hook spin**.
  * Check: a 90 mph pitch hit on the sweet spot with a 70 mph swing leaves at **106 mph**. That is exactly Nathan's rule exit = q·v_pitch + (1+q)·v_bat, with q = 0.23.

  | Impact point | COR | Exit speed (90 mph pitch, 70 mph swing) |
  |---|---|---|
  | 1 in from tip | 0.15 | 60 mph |
  | 3 in from tip | 0.26 | 75 mph |
  | **6 in (sweet spot)** | **0.50** | **106 mph** |
  | 9 in | 0.46 | 101 mph |
  | 12 in | 0.33 | 84 mph |
* **Haptics.** A sweet-spot hit gives a short, soft pulse; an off-centre hit gives a longer, stronger "sting".

### 4. Surface: bounce, friction and roll (`BallFlight.cs`, `SurfaceProperties.cs`)
The infield clay and warning track sit 3 cm above the grass, so the ball never touches two surfaces at once.

| Surface | e (bounce) | μ (friction) | rolling resistance | grass drag |
|---|---|---|---|---|
| Grass | 0.45 | 0.40 | 0.18 | 0.25 /s |
| Infield clay | 0.50 | 0.55 | 0.15 | — |
| Warning track | 0.45 | 0.60 | 0.20 | — |
| Fence padding / net | 0.25 / 0.10 | 0.50 / 0.80 | — | — |

* **PhysX** catches the ball at the ground (no tunnelling, see below) and handles rolling contact.
* **Bounce.** PhysX alone applies almost no friction when a ball bounces: in a test, a 25 m/s skidding ball kept 23.3 of its 23.4 m/s along the ground. So when PhysX turns a falling ball upward at the ground, the ball replaces that result with **the same impulse model as the bat** (the ground being immovable), with e and μ from the surface's PhysicsMaterial. Now the same test ball bounces with **18.1 m/s along the ground and 3370 rpm of topspin**, exactly what Coulomb friction predicts. Walls (fence, net) keep PhysX's own bounce.
* **Rolling.** While the ball is on or just above the ground, it slows by **RollingResistance·g + GrassDrag·speed**, using the surface directly below. Typical roll-outs: about 6–7 m from 5 m/s on grass, about 10 m on clay. A hard grounder skips and rolls about 300 ft.

### 5. Environment: air and wind (`FieldEnvironment.cs`)
Each preset sets an **air density** and a steady **wind**. Densities come from the standard atmosphere and the ideal-gas law, ρ = p/(R·T):

| Preset | ρ (kg/m³) | Effect on a 100 mph, 28° drive |
|---|---|---|
| Calm, sea level, 20 °C | 1.20 | 416 ft |
| Wind blowing out, 10 mph | 1.20 | +33 ft |
| Wind blowing in, 10 mph | 1.20 | −39 ft |
| Crosswind left to right, 12 mph | 1.20 | drifts toward right field |
| Denver, 1600 m | 0.98 | +25 ft |
| Cold night, 4 °C | 1.27 | −8 ft |

Flags in centre field and on the backstop show the wind.

---

## Making it playable: difficulty and hit assist
Hitting a real 94 mph pitch in VR is very hard, so the trainer has three levels. Switch with the bat-hand stick click; Easy is the default.

| Level | Machine speed | Hit zone |
|---|---|---|
| **Easy** | 70% (fastball ≈ 66 mph) | +6 cm around the barrel |
| **Normal** | 85% (≈ 80 mph) | +3 cm |
| **Pro** | 100% (94 mph) | real bat |

* **Slower machine.** Both wheels run slower, so speed *and* spin scale down together. Each pitch keeps its full break: an Easy fastball still rises 16 in and runs 8 in. It's just slower.
* **Hit zone.** The bat counts as touching the ball when the ball comes within the barrel radius **plus the bonus**. A faint yellow tube around the barrel shows this zone.
* **Physics unchanged.** The collision is still the same impulse at the real contact direction, so how well you square the ball up still matters. A ball that only clips the edge of the zone is hit at a glancing angle, giving a pop-up or a grounder, just like a real near-miss.

| Ball passes this far above the barrel's centreline | Real bat | Easy hit zone |
|---|---|---|
| 1 cm | 106 mph, 12° line drive | 105 mph, 6° |
| 2.5 cm | 104 mph, 31° fly ball | 106 mph, 16° line drive |
| 5 cm | 89 mph, 70° pop-up | 103 mph, 33° fly ball |
| 8 cm | miss | 95 mph, 56° pop-up |

---

## Accuracy

### Sources
| Quantity | Value | Source |
|---|---|---|
| Ball mass, radius | 0.145 kg, 3.69 cm | MLB Official Baseball Rules 3.01 |
| Drag coefficient | 0.35 | Adair, *The Physics of Baseball*; Nathan, *Am. J. Phys.* 76, 119 (2008) |
| Lift coefficient | 1.5S / 0.09 + 0.6S | Sawicki, Hubbard & Stronge, *Am. J. Phys.* 71, 1152 (2003) |
| Bat | 34 in, 2.5 in barrel | MLB Rule 3.02; common pro model |
| Ball–bat COR | 0.50 at the sweet spot | NCAA/NFHS BBCOR standard (matches wood) |
| Sweet spot, effective bat mass | 6 in from tip; q ≈ 0.23 | Nathan, *Am. J. Phys.* 68, 979 (2000) |
| Ball–bat friction | 0.5 | Nathan et al., *Procedia Eng.* 34 (2012) |
| Pitch speeds and movement | table above | Baseball Savant 2023–24 averages |
| Release point | 54 ft from the plate, 5.85 ft high | Statcast averages |
| Air density | ρ = p/(R·T) | standard atmosphere |
| Surface e, μ, rolling values | tables above | estimates within published ranges, checked in the engine |

### Fixed timestep: 1/120 s
How far each timestep's result lands from a reference run at 0.1 ms:

| Timestep | Fastball at the plate | Curveball at the plate | 400 ft drive |
|---|---|---|---|
| 1/50 s (Unity default) | 24 mm | 65 mm (almost a ball's width) | 1.04 m short |
| 1/90 s | 13 mm | 36 mm | 0.58 m short |
| **1/120 s (used)** | **10 mm** | **27 mm** | **0.43 m short** |
| 1/240 s | 5 mm | 13 mm | 0.21 m short |

The error halves each time the step halves. At 1/120 s it is far smaller than the uncertainty in the drag coefficient itself, so a smaller step would cost performance for nothing visible. **With a different step:** at 1/50 s a curveball arrives about 6.5 cm off and drives come up about 1 m short. The bat collision would be unaffected, because it is swept (below). The machine's aim stays exact at any step, since it simulates with the same dt.

### Tunnelling
* **Ball vs. ground, fence and net: PhysX continuous collision detection, mode *ContinuousSpeculative*.** I tested it by firing a 50 m/s ball steeply into the ground. *Discrete* and *ContinuousDynamic* both let the ball sink 28 cm in before being pushed back out. *ContinuousSpeculative* stopped it at the surface.
* **Ball vs. bat: a swept test.** In one 8.3 ms step a pitch moves about 35 cm and the bat tip about 30 cm, so checking only where they end up would let the ball pass through the bat. Instead, `BatBallCollision` splits the step into sub-steps of at most about 9 mm of relative motion (about 70 per step), finds the first one where they touch, and bisects to the exact moment.
  * Over 4000 random hits at extreme speeds (101 mph bat tip, 105 mph pitch), it found every contact except four grazes shallower than 0.05 mm.
  * Checking only the end of each step missed 92% of them.

### What I checked
These were measured with editor test scripts during development; the scripts are not part of the project.

| Check | Result | Real-world reference |
|---|---|---|
| 94 mph fastball | reaches the plate in **0.401 s** at 85.6 mph | ~0.40–0.42 s, loses 8–9 mph |
| Curveball break | −10 in down, +9 in sideways | MLB average −10 / +9 |
| 100 mph, 28°, 2000 rpm drive | **416 ft** | Statcast ≈ 390–410 ft |
| Same drive without spin | 340 ft | shows what Magnus lift adds |
| Denver / 10 mph wind out | +25 ft / +33 ft | "Coors effect" ≈ +5%; 3–4 ft per mph of wind |
| Sweet-spot hit | 106 mph = Nathan's formula | 105–110 mph |
| Oblique bounce on grass | Coulomb prediction, with topspin | — |
| Projected vs. measured carry | within 1 ft | same integrator |

---

## Training loop (`TrainingSession.cs`, `HitClassifier.cs`)
* **Reps.** The machine auto-feeds: three beeps and a feed light, then the pitch. A session is 20 pitches. Manual feed is on the off-hand trigger.
* **Pitch feedback:** speed at release and at the plate, spin and its direction, wheel rpm, time to the plate, break in inches, and the strike zone with the crossing point marked green (strike) or red (ball).
* **Hit feedback:**
  * exit velocity, launch angle and direction;
  * bat speed, smash factor, collision efficiency q;
  * a **where-on-the-bat** bar (distance from the sweet spot) and COR;
  * backspin and sidespin;
  * projected distance at contact, then measured carry, hang time, landing surface and roll.
* **Miss feedback:** "missed by X cm, ball passed ABOVE/BELOW the bat" and "EARLY/LATE by N ms". Taking a ball earns +15 points for discipline.
* **Hit quality:** Statcast's "barrel" (98+ mph with an ideal launch angle), plus solid, flare/burner, under, topped, weak and foul.
* **Targets:** each pitch can carry a challenge: barrel it, line drive up the middle, pull it into the gap, go the other way, 95+ mph, or 350+ ft. Directional targets show as a green wedge on the field. Meeting one is worth +50.
* **Score:** points for contact quality, targets, home runs and a hard-hit streak. Session stats show contact %, average and max exit velocity, barrels, longest drive and good takes. The best score is saved. Landing spots stay marked on the field.

## Immersive audio (`TrainerAudio.cs`, `ProceduralClips.cs`)
Every sound is a 3D `AudioSource` placed in the world: fully spatial, with distance fall-off, panned relative to your head. All sounds are synthesized in code.
* **Ball:** a whoosh attached to the ball. It gets louder and higher as the ball speeds up, with Doppler, so you hear the pitch come at you.
* **Impacts:** the crack plays at the contact point (crisp on the sweet spot, a dull ringing "thunk" off it); bounces play where the ball lands (grass and clay sound different); the fence clangs and the net thumps.
* **Machine:** a motor hum that follows wheel speed, and a thump on release.
* **Ambience:** wind in the trees around the park, louder with stronger wind, and birds.

## Controls (controllers only)
| Hand | Input | Action |
|---|---|---|
| Off hand | Trigger | pitch now / start a new session |
| Off hand | X / A | next pitch type |
| Off hand | Y / B | next weather preset |
| Off hand | Stick ◄ ► | pitch speed −/+ 2 mph |
| Off hand | Stick ▲ / ▼ | auto-feed on/off / random pitch mix |
| Off hand | Stick click | target challenges on/off |
| Bat hand | A / X | switch batting side |
| Bat hand | B / Y | restart session |
| Bat hand | Stick click | difficulty: Easy → Normal → Pro |

There is no locomotion: you stand in the batter's box, and a long press on the Meta button recenters.

## Project layout
All code is in `Demo2/Assets/Trainer/Scripts`:
* `Physics/`:
  * `BaseballSpec`: constants and sources
  * `AeroModel`: drag and Magnus
  * `TrajectorySimulator`: flight prediction
  * `BallFlight`: the live ball, bounces and rolling
  * `BatModel`: bat shape and COR
  * `BatBallCollision`: swept detection and the impulse model
  * `TrackedBat`: the tracked implement
  * `SurfaceProperties`, `FieldEnvironment`, `WindIndicator`
* `Launch/PitchingMachine`
* `Training/`: `TrainingSession`, `HitClassifier`, `FieldGeometry`
* `Audio/`: `ProceduralClips`, `TrainerAudio`
* `UI/WorldPanel`
* `XR/TrainerInput`

The scene is `Demo2/Assets/Scenes/BattingTrainer.unity`. Its generated textures, materials and meshes are in `Demo2/Assets/Trainer/Generated`.

## Deployment
* **Settings:** Android, IL2CPP, ARM64, Vulkan, minimum API 32, OpenXR with the Meta Quest feature and the Touch / Touch Plus / Touch Pro controller profiles.
* **Build:** File ▸ Build Profiles ▸ Android ▸ Build. The APK goes to `Demo2/Builds/BattingTrainer.apk`.
* **Install:** `adb install -r BattingTrainer.apk`, or use Meta Quest Developer Hub.

## Video
_TODO: link._

## Release
_TODO: link to the GitHub Release with the APK._

## Third-party assets
None. All textures, meshes and sounds are generated in code.

## Known limitations
* Wind is uniform with height and steady (no gusts); spin does not decay during flight. Both are small effects that were removed to keep the model readable.
* The bat's effective mass is a single value, the sweet-spot value. Off-centre hits lose speed through the COR falloff only.
* Rolling resistance and grass drag are estimates; I found no published data for a baseball rolling on turf.
* Audio uses Unity's built-in 3D panning rather than an HRTF plugin.
