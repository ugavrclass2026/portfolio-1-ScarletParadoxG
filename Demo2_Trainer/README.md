# Demo2: Batting Trainer (Meta Quest)

A single-user baseball batting trainer for Meta Quest, built in Unity 6 (6000.5) with OpenXR and URP.
A pitching machine feeds real MLB pitch types and you swing a bat held by a tracked controller. The trainer then shows pitch speed, spin and break, exit velocity, launch angle, bat speed, where on the bat you hit the ball, and how far it went. Every swing is scored, and a session total tracks your progress. Three difficulty levels make it playable for beginners.

The ball is a normal Unity **Rigidbody** simulated by **PhysX**, Unity's physics engine. PhysX moves it under gravity and handles its collisions with the ground and walls. The project's scripts add the forces and collision rules that PhysX doesn't model on its own: air drag, the Magnus (spin) force, the bat hit, friction during a bounce, and rolling resistance. Real-world formulas and values are used for those additions so the ball behaves the way a player expects.

Five systems pass the ball along:

```
 LAUNCH ─────────► FLIGHT ─────────► CONTACT ─────────► FLIGHT ─────────► SURFACE
 machine sets the  PhysX gravity +   bat hit computed   same forces;      PhysX contact +
 ball's starting   script-added      by script: sets    the new spin      script bounce rule,
 velocity + spin   drag + Magnus     new velocity+spin  decides carry     rolling resistance
        ▲                ▲
        └── ENVIRONMENT: air density and wind are inputs to the drag and Magnus forces ──┘
```

How they interact:
* The spin given at launch produces the Magnus force that makes the pitch break.
* The bat hit produces a new spin, which decides whether a drive carries or hooks.
* Friction in a bounce turns a skidding ball into a rolling one.
* The weather changes every flight force, and the machine accounts for it when it aims.

---

## How a physics step runs
Unity advances physics in **fixed steps of 1/120 s** (Project Settings ▸ Time ▸ Fixed Timestep = 0.008333). Each step:

1. **`FixedUpdate` on the scripts.**
   - `TrackedBat` predicts where the bat is at this physics time, moves its kinematic Rigidbody there, and remembers where the ball is now.
   - `BallFlight` checks for a ground bounce, then adds drag + Magnus with `Rigidbody.AddForce(..., ForceMode.Acceleration)` and applies rolling resistance.
2. **PhysX simulates the step.** It applies gravity (−9.81 m/s²) and the added forces, moves the ball (semi-implicit Euler: new velocity first, then new position), and resolves contacts with the ground, fence and net.
3. **After the step.** A coroutine in `TrackedBat` (`yield return new WaitForFixedUpdate()`) compares the ball's movement during the step with the bat's movement and, if they touched, sets the ball's new velocity and spin.

Other project physics settings: bounce threshold 1 m/s (slower impacts don't bounce), solver iterations 8 / velocity iterations 2.

---

## The physics systems

### 1. Launch: pitching machine (`PitchingMachine.cs`)
**What the code does.** The ball is not physically pushed out by the wheels; the wheels have no colliders.
- **Starting values.** Each pitch type defines a speed and a spin rate. `Fire()` launches the ball with `BallFlight.Launch()`, which switches the Rigidbody from kinematic to dynamic and **sets its `linearVelocity` and `angularVelocity` directly**. From that moment PhysX and the flight forces take over.
- **Where the wheel speeds come from.** A real two-wheel machine squeezes the ball between wheels whose rims move at u₁ and u₂. With no slipping, the ball leaves at **v = (u₁ + u₂)/2** with spin **ω = (u₁ − u₂)/(2R)**. The code uses these formulas *in reverse*: for the requested speed and spin it calculates the wheel speeds (u₁,₂ = v ± Rω). Those speeds are converted to rpm and used only for the pitch panel readout, the spinning wheel animation and the motor hum. The wheel head is also rotated to match the spin direction, as on a real machine.
- **Spin direction.** The spin vector is chosen so that ω × v points the way the pitch should break (`SpinFor()`). That is the direction the Magnus force will push it.

**Aiming.** Before launching, the machine "test-throws" the pitch with `TrajectorySimulator`, the same flight model and the same 1/120 s step the real ball will use. It checks where the test pitch crosses the front of the plate, shifts its aim point by the miss, and repeats until it is within 2 mm (at most 10 tries). It aims at the zone 75% of the time and just off the edges otherwise, so taking pitches is trained too.

**Pitch presets.** These are average MLB speeds. Spin and tilt were tuned so each pitch's spin-induced movement matches the MLB average for its type (Baseball Savant 2023–24). Tilt is the direction of that movement as a clock face seen from the catcher (12 = straight up).

| Pitch | mph | spin (rpm) | tilt | spin-induced break: up / sideways (in) |
|---|---|---|---|---|
| Four-seam fastball | 94 | 1810 | 11:06 | +16 / −8 |
| Sinker | 93 | 1630 | 9:54 | +8 / −15 |
| Changeup | 85 | 1200 | 9:45 | +6 / −14 |
| Slider | 86 | 360 | 2:36 | +1 / +5 |
| Sweeper | 82 | 1130 | 2:51 | +1 / +15 |
| Curveball | 79 | 860 | 4:36 | −10 / +9 |
| Batting practice | 55 | 650 | 12:00 | +14 / 0 |

The "break" is measured the way the code reports it: where the pitch crosses the plate, minus where the same throw with zero spin would cross.

### 2. Flight: gravity, drag and Magnus (`AeroModel.cs`, `BallFlight.cs`, `TrajectorySimulator.cs`)
- **Gravity** comes from PhysX (`useGravity = true`).
- **Drag and Magnus** are computed by `AeroModel.Acceleration()` every fixed step and added with `AddForce(..., ForceMode.Acceleration)`. Both use the ball's velocity relative to the air (v − wind):
  * **Drag** (the lecture-3 quadratic rule): **a = −½ ρ C_D A |v| v / m**, with C_D = 0.35, opposite the motion.
  * **Magnus**: **a = ½ ρ C_L A |v|² (ω × v)ˆ / m**, a sideways push in the direction of ω × v. C_L grows with the spin factor S = Rω/v: C_L = 1.5S for S ≤ 0.1, otherwise 0.09 + 0.6S (Sawicki et al.). Spin about the direction of travel (gyro spin) gives ω × v = 0, so no force.
- **Rigidbody settings** (`BallFlight.Configure`):
  * mass 0.145 kg and inertia 0.4mR² (a solid sphere);
  * `linearDamping` and `angularDamping` = 0, so Unity's own damping doesn't add a second, unphysical drag;
  * `maxAngularVelocity` = 1000 rad/s, because Unity's default of 7 rad/s would cap the spin at about 67 rpm.
- **Spin stays the same during flight** (no spin decay). It changes only when the ball hits the bat or the ground.

**Prediction.** `TrajectorySimulator` repeats the same calculation PhysX does for one step (gravity + drag + Magnus, then v += a·dt, x += v·dt) without touching the real ball. The machine aims with it, and at contact it gives the "projected distance". Because it uses the same forces and the same step, the measured carry matched the projection to within 1 ft in testing.

### 3. Contact: the tracked bat (`TrackedBat.cs`, `BatBallCollision.cs`, `BatModel.cs`)
**Following the controller.**
- The controllers are moved by Unity's Input System `TrackedPoseDriver` (OpenXR grip pose). The visible bat is a child of the bat-hand controller, so it is drawn exactly where the controller is. A button switches hands; there is no grabbing.
- **Velocity from tracked poses.** Every frame (`LateUpdate`) the controller's position, rotation and time are stored (last three samples).
  - Linear velocity: the two most recent frame-to-frame velocities, extrapolated to "now".
  - Angular velocity: the rotation change between frames, as axis × angle / Δt.
  - Any point on the bat moves at **v = v_grip + ω × r**.
- **Kinematic Rigidbody.** Each fixed step the script predicts the bat's pose at the physics time (latest sample + velocity × time since it) and moves a **kinematic Rigidbody** there with `MovePosition` / `MoveRotation`. This body represents the bat in the physics scene, but it is told to ignore the ball (`Physics.IgnoreCollision`). **PhysX does not compute the bat–ball hit; the script does**, as described next.

**Detecting the hit** (`BatBallCollision.FirstContact`, run after each physics step).
- In one 8.3 ms step a 94 mph pitch moves about 35 cm and the bat tip about 30 cm. Checking only their end positions would let the ball pass straight through the bat.
- So the script takes the ball's path during the step (start → end) and the bat's motion during the step (previous pose → current pose), and checks them at **sub-steps of at most about 9 mm of relative motion** (around 70 per step).
- At the first sub-step where the ball touches the bat, it **bisects** to find the moment of contact.
- The bat's thickness at each point comes from `BatModel`'s radius-along-the-bat table (a 34 in wood bat); the same table builds the bat mesh.

**Responding to the hit** (`BatBallCollision.Solve`, an impulse). At the moment of contact:
1. **Bounce along the contact normal** (the line from the bat's centreline to the ball). The approach speed reverses and is scaled by the coefficient of restitution e. The bat also recoils, as if it weighed 0.65 kg (a real bat behaves this way during the ~1 ms hit):
   **J = (1 + e) · v_approach / (1/m_ball + 1/0.65 kg)**
2. **Friction (μ = 0.5)** opposes the ball sliding across the bat surface, up to μ·J, and stops once the ball would roll. Because it acts at the edge of the ball it also **changes the spin**: undercutting the ball gives backspin, and hitting across it gives sidespin.
3. The script then **writes the result straight into the Rigidbody**: `linearVelocity`, `angularVelocity`, and a position where the ball touched the bat, moved on by the new velocity for the rest of the step. PhysX continues from there.

**Where on the bat matters.** e is 0.50 at the sweet spot, 6 in from the tip (the BBCOR value for wood bats), and falls off toward the end cap and the handle (`BatModel.Cor`). As a check, a 90 mph pitch hit on the sweet spot with a 70 mph swing leaves at **106 mph**. That is exactly Nathan's rule, exit = q·v_pitch + (1+q)·v_bat with q = 0.23, which the impulse formula reduces to for a head-on hit.

| Impact point | e | Exit speed (90 mph pitch, 70 mph swing) |
|---|---|---|
| 1 in from tip | 0.15 | 60 mph |
| 3 in from tip | 0.26 | 75 mph |
| **6 in (sweet spot)** | **0.50** | **106 mph** |
| 9 in | 0.46 | 101 mph |
| 12 in | 0.33 | 84 mph |

**Haptics.** A sweet-spot hit sends a short, soft vibration to the controller; lower e gives a longer, stronger "sting".

### 4. Surface: bounce, friction and roll (`BallFlight.cs`, `SurfaceProperties.cs`)
**The ground.**
- **One flat collider.** The whole playing surface is a single 1 m-thick box collider whose top is the plane y = 0. There are no separate clay or track colliders, so there are no edges or steps between surfaces for the ball to catch on.
- **Surfaces by position.** Which surface the ball is on is worked out from its position (`FieldGeometry.GroundAt`):
  - **infield clay:** the circles around home plate and the mound, plus the arc out to about 95 ft from the mound, minus the grass square inside the base paths;
  - **warning track:** the last 15 ft before the fence;
  - **grass:** everywhere else.
  
  The clay and track you see are flat meshes drawn from the same shapes.
- **Where the values live.**
  - Ground values (e, μ, rolling resistance, grass drag) are in code, in `GroundSurface`.
  - The fence and net are their own box colliders with a **PhysicsMaterial** (e, μ), tagged with a `SurfaceProperties` component so the audio knows what was hit.

| Surface | e (bounciness) | μ (friction) | rolling resistance | grass drag |
|---|---|---|---|---|
| Grass | 0.45 | 0.40 | 0.18 | 0.25 /s |
| Infield clay | 0.50 | 0.55 | 0.15 | — |
| Warning track | 0.45 | 0.60 | 0.20 | — |
| Fence padding | 0.25 | 0.50 | — | — |
| Net | 0.10 | 0.80 | — | — |

**What PhysX does.** It detects the contact, stops the ball at the ground (see *Tunnelling*), bounces it off the walls using their PhysicsMaterials, and applies friction while the ball rests or rolls.

**What the script changes.**
* **Ground bounces.** In testing, PhysX applied almost no friction during a one-step bounce: a 25 m/s ball skidding into the grass kept 23.3 of its 23.4 m/s along the ground and gained no spin.
  - **When it steps in:** each fixed step, `BallFlight` checks whether PhysX has just turned a falling ball upward at the ground. That means the ball is within (5 cm + speed × step) of y = 0, it is now moving up, and it was falling faster than 1 m/s in the last few steps.
  - **What it does:** the bounce is **recomputed with the same impulse rule as the bat** (the ground being immovable). It uses the e and μ of the surface at that spot and the fastest-falling recent velocity.
  - **Result:** the same test ball leaves at 18.1 m/s along the ground with 3370 rpm of topspin, which is what Coulomb friction predicts.
  - **Walls** (fence, net) keep PhysX's own bounce.
* **Rolling.** While the ball is on, or within 3 cm of, the ground, its horizontal speed is reduced each step by **(rolling resistance · g + grass drag · speed) · Δt**. A ball rolling from grass onto the clay keeps its line exactly (tested: no vertical bounce, no change of direction). Measured roll-outs:
  * from 5 m/s: 6.6 m on grass, 11.3 m on clay;
  * from 15 m/s on grass: 34 m;
  * an 89 mph grounder skips and rolls 316 ft.

**Ground rendering (`GroundLayers.cs`).** The grass, the clay and track lying on it, and the landing markers are all at almost the same height. At a distance the depth buffer can't tell such surfaces apart, and they flicker (z-fighting).
- **Fixed draw order.** These layers are drawn in a fixed order, without writing depth: grass (render queue 2900), then clay/track (2905), then landing markers (2910). Each layer simply paints over the one before.
- **After the sky.** They are drawn after the solid objects and the skybox but before transparent objects (3000). They are still depth-tested, so anything standing on the field, such as the fence or the ball, still hides the ground behind it.
- **Where it's set.** The component sets this on material instances when the scene starts. This depends on URP's depth prepass being off, which it is in the Quest (Mobile) settings.

### 5. Environment: air and wind (`FieldEnvironment.cs`)
Each preset is an **air density** and a steady **wind vector**. They are passed to `AeroModel` every step: density scales drag and Magnus, and wind is subtracted from the ball's velocity. Densities follow the ideal-gas law ρ = p/(R·T) for the standard atmosphere.

| Preset | ρ (kg/m³) | Effect on a 100 mph, 28° drive (2000 rpm backspin) |
|---|---|---|
| Calm, sea level, 20 °C | 1.20 | 416 ft |
| Wind blowing out, 10 mph | 1.20 | +33 ft |
| Wind blowing in, 10 mph | 1.20 | −39 ft |
| Crosswind left to right, 12 mph | 1.20 | drifts toward right field |
| Denver, 1600 m | 0.98 | +25 ft |
| Cold night, 4 °C | 1.27 | −8 ft |

Flags in centre field and on the backstop point downwind.

---

## Making it playable: difficulty and hit assist
Hitting a real 94 mph pitch in VR is very hard, so there are three levels. The bat-hand thumbstick click switches between them; Easy is the default.

| Level | Machine speed | Extra hit-zone radius |
|---|---|---|
| **Easy** | 70% (fastball ≈ 66 mph) | +6 cm |
| **Normal** | 85% (≈ 80 mph) | +3 cm |
| **Pro** | 100% (94 mph) | none (real bat) |

* **Slower machine.** Speed *and* spin are scaled together, as if both wheels ran slower. The pitch takes longer to arrive but keeps the same break: an Easy fastball still rises 16 in and runs 8 in.
* **Hit zone.** The hit detection treats the bat as thicker by the bonus, so a ball passing within (bat radius + bonus) of the bat's centreline counts as a hit. This applies along the whole bat; a faint yellow tube around the barrel shows the zone.
* **The collision response is unchanged.** It uses the real direction from the bat's centreline to the ball, so a ball that only clips the edge of the zone is struck at a glancing angle and becomes a pop-up or a grounder, just like a real near-miss.

The table below uses a sweet-spot hit with a 90 mph pitch and a 69 mph swing:

| Ball passes this far above the bat's centreline | Real bat | Easy hit zone (+6 cm) |
|---|---|---|
| 1 cm | 106 mph, 12° line drive | 105 mph, 6° |
| 2.5 cm | 104 mph, 31° fly ball | 106 mph, 16° line drive |
| 5 cm | 89 mph, 70° pop-up | 103 mph, 33° fly ball |
| 8 cm | miss | 95 mph, 56° pop-up |

---

## Accuracy

### Sources for the numbers
| Quantity | Value | Source |
|---|---|---|
| Ball mass, radius | 0.145 kg, 3.69 cm | MLB Official Baseball Rules 3.01 |
| Drag coefficient | 0.35 | Adair, *The Physics of Baseball*; Nathan, *Am. J. Phys.* 76, 119 (2008) |
| Lift (Magnus) coefficient | 1.5S, or 0.09 + 0.6S | Sawicki, Hubbard & Stronge, *Am. J. Phys.* 71, 1152 (2003) |
| Bat | 34 in, 2.5 in barrel | MLB Rule 3.02; common pro model |
| Ball–bat e | 0.50 at the sweet spot | NCAA/NFHS BBCOR standard (matches wood) |
| Sweet spot; effective bat mass | 6 in from tip; 0.65 kg (q ≈ 0.23) | Nathan, *Am. J. Phys.* 68, 979 (2000) |
| Ball–bat friction | 0.5 | Nathan et al., *Procedia Eng.* 34 (2012) |
| Pitch speeds and movement | table above | Baseball Savant 2023–24 averages |
| Release point | 54 ft from the plate, 5.85 ft high | Statcast averages |
| Air density | ρ = p/(R·T) | standard atmosphere |
| Surface e, μ, rolling values | tables above | estimates, checked in the engine |

### Fixed timestep: 1/120 s
The timestep matters because PhysX's integration (semi-implicit Euler) is only approximate. The table compares each step size against the same calculation run at 0.1 ms:

| Timestep | Fastball at the plate | Curveball at the plate | 400 ft drive |
|---|---|---|---|
| 1/50 s (Unity default) | 24 mm off | 65 mm off (almost a ball's width) | 1.04 m short |
| 1/90 s | 13 mm | 36 mm | 0.58 m short |
| **1/120 s (used)** | **10 mm** | **27 mm** | **0.43 m short** |
| 1/240 s | 5 mm | 13 mm | 0.21 m short |

The error halves each time the step halves. At 1/120 s it is much smaller than the uncertainty in the real drag coefficient, so a smaller step would only cost performance.

**With a different step:**
* At 1/50 s a curveball arrives about 6.5 cm from where it should, drives come up about 1 m short, and a fast ball travels further per step before the ground stops it.
* The bat collision would not change, because it is swept with its own sub-steps.
* The machine's aim stays on target at any step, because it simulates with `Time.fixedDeltaTime`.

### Tunnelling
* **Ball vs. ground, fence and net: PhysX continuous collision detection (CCD), Rigidbody mode *ContinuousSpeculative*.** I tested the modes by firing a 50 m/s ball steeply into the ground:
  * *Discrete* and *ContinuousDynamic* both let it sink 28 cm in before pushing it back out;
  * *ContinuousSpeculative* stopped it at the surface.
  
  Speculative CCD can turn a fast ball around up to one step's travel above the surface. The bounce check's (5 cm + speed × step) distance band is there to catch exactly that.
* **Ball vs. bat: the script's swept, sub-stepped test** described in the Contact section, not PhysX. Over 4000 random hits at extreme speeds (101 mph bat tip, 105 mph pitch) it found every contact except four grazes shallower than 0.05 mm. Checking only the end of each step missed 92%.

### What I checked
These were measured with temporary editor scripts during development; the scripts are not part of the project.

| Check | Result | Real-world reference |
|---|---|---|
| 94 mph fastball | reaches the plate in **0.401 s** at 85.6 mph | ~0.40–0.42 s, loses 8–9 mph |
| Curveball break | −10 in down, +9 in sideways | MLB average −10 / +9 |
| 100 mph, 28°, 2000 rpm drive | **416 ft** | Statcast ≈ 390–410 ft |
| Same drive with no spin | 340 ft | shows what the Magnus lift adds |
| Denver / 10 mph wind out | +25 ft / +33 ft | "Coors effect" ≈ +5%; 3–4 ft per mph of wind |
| Sweet-spot hit | 106 mph, equal to Nathan's formula | 105–110 mph |
| Oblique bounce on grass | equals the Coulomb-friction prediction; ball picks up topspin | — |
| Projected vs. measured carry | within 1 ft | same calculation as PhysX |

---

## Training loop (`TrainingSession.cs`, `HitClassifier.cs`)
* **Reps.** With auto-feed on, the feed light shows red, three amber beeps follow, then a higher "go" beep and the pitch. A session is 20 pitches. The trigger on the bat controller pitches immediately.
* **Pitch feedback:**
  * release speed, spin and its direction, wheel rpm;
  * if the ball reaches the plate: plate speed, measured time to the plate and break in inches (if you hit it first, the predicted values are shown);
  * a strike-zone frame at the plate, with the crossing point marked green (strike) or red (ball).
* **Hit feedback:**
  * exit velocity, launch angle and direction;
  * bat speed (measured at the sweet spot), smash factor (exit ÷ bat speed) and q;
  * a **where-on-the-bat** bar and the e at that point;
  * backspin and sidespin;
  * projected distance at contact, then measured carry, hang time, landing surface, total roll and highest point.
* **Miss feedback:** how far the ball passed from the hit zone and whether it went above or below the bat, plus "EARLY/LATE by N ms" (when your bat speed peaked vs. when the ball reached the ideal contact point, about 30 cm in front of the plate). Taking a ball outside the zone earns +15 points.
  - *Above / below* is only given when the ball actually passed alongside the bat (between knob and tip) and mostly over or under it. On an early or late swing the bat is not in the ball's path when it arrives, so the closest point is the knob or the tip, and the ball is usually lower than the hands; calling that "below" would be wrong, so only the distance and the timing are shown.
* **Hit quality:** Statcast's "barrel" definition (98+ mph with an ideal launch angle), plus solid, flare/burner, under, topped, weak and foul.
* **Targets:** each pitch can carry a challenge: barrel it, line drive up the middle, pull it into the gap, go the other way, 95+ mph, or 350+ ft. Directional ones show as a green wedge on the field. Meeting one is worth +50.
* **Score:**
  * points for contact quality, +50 targets, +25 home runs, and a bonus for consecutive 95+ mph hits;
  * session stats: contact %, average and max exit velocity, barrels, hard-hit balls, longest drive and good takes;
  * the best score is saved between sessions, and fair balls that carry over 60 ft leave a marker with their distance.
* **Saved settings:** pitch type, speed adjustment, random mix, auto-feed, targets, difficulty, weather and batting side are kept between sessions and between app launches (`PlayerPrefs`).
* **Play for me (`ShowcasePlayer.cs`):** the other controller's grip starts an 11-pitch session in which the bat swings by itself, for recording. Press the grip again to stop early.
  - **How it swings:** the script moves a stand-in for the controller. Everything after that is the normal game: velocity from poses, the swept hit and the impulse.
  - **What it shows, in order:**
    1. a sweet-spot crack;
    2. a backspin fly ball;
    3. an end-of-bat "thunk";
    4. a topped grounder;
    5. a pulled ball hooking toward the line;
    6. an opposite-field hit;
    7. a swing and miss;
    8. a take;
    9. a jammed "thunk";
    10. a barrel;
    11. the same barrel swing again with a 10 mph wind blowing out. In testing it carried 502 ft against 429 ft in calm air.
  - **Settings:** it uses the real bat (no hit-assist zone). Your pitch type, weather and difficulty are put back afterwards; other controls are ignored while it runs.

## Immersive audio (`TrainerAudio.cs`, `ProceduralClips.cs`)
Every sound is a Unity `AudioSource` placed in the world with **`spatialBlend = 1`** (fully 3D) and logarithmic distance fall-off. The `AudioListener` sits on the head-tracked camera, so sounds are panned relative to your head. All clips are generated in code.
* **Ball:** a looping whoosh attached to the ball. Volume rises with airspeed², pitch with speed, and Doppler is on full, so you hear the pitch coming at you.
* **Impacts:**
  * the crack plays at the contact point: crisp on the sweet spot, a dull ringing "thunk" off it;
  * ground bounces play where the ball lands, with grass and clay sounding different;
  * the fence clangs and the net thumps.
* **Machine:** a motor hum whose pitch follows the wheel rpm, and a thump on release.
* **Ambience:** wind in the trees around the park, louder in stronger wind, plus birds.

## Controls (controllers only)
Everything used between pitches is on the bat controller, so you can hold it with both hands and put the other controller down. Bat-controller buttons are ignored while the ball is in play, so a button squeezed during the swing changes nothing.

| Hand | Input | Action |
|---|---|---|
| Bat hand | Trigger | pitch now / start a new session after the summary |
| Bat hand | A / X | next pitch type |
| Bat hand | B / Y | next weather preset |
| Bat hand | Stick ◄ ► | pitch speed −/+ 2 mph |
| Bat hand | Stick ▲ / ▼ | auto-feed on/off / random pitch mix |
| Bat hand | Stick click | difficulty: Easy → Normal → Pro |
| Other hand | Grip | play for me (start / stop) |
| Other hand | X / A | switch batting side (the bat moves to this controller) |
| Other hand | Y / B | restart session |
| Other hand | Stick click | target challenges on/off |

There is no locomotion: you stand in the batter's box (floor-level tracking), and a long press on the Meta button recenters.

## Project layout
All code is in `Demo2/Assets/Trainer/Scripts`:
* `Physics/`:
  * `BaseballSpec`: constants and sources
  * `AeroModel`: drag and Magnus
  * `TrajectorySimulator`: flight prediction
  * `BallFlight`: the ball's Rigidbody setup, flight forces, bounce and rolling
  * `BatModel`: bat shape and e
  * `BatBallCollision`: swept hit detection and the impulse rule
  * `TrackedBat`: tracked bat, kinematic body, hit handling
  * `SurfaceProperties`, `FieldEnvironment`, `WindIndicator`
* `Launch/PitchingMachine`
* `Training/`: `TrainingSession`, `ShowcasePlayer` ("play for me"), `HitClassifier`, `FieldGeometry` (field shape and which surface is where), `GroundLayers` (ground draw order)
* `Audio/`: `ProceduralClips`, `TrainerAudio`
* `UI/WorldPanel`
* `XR/TrainerInput`

The scene is `Demo2/Assets/Scenes/BattingTrainer.unity`. Its textures, materials, physics materials and meshes are in `Demo2/Assets/Trainer/Generated`.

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
* The launch is kinematic: the ball is given its starting velocity and spin directly; the wheels don't touch it.
* Wind is steady and the same at every height; spin does not decay during flight. Both are small effects left out to keep the model simple.
* The bat's effective mass is one value (the sweet-spot value). Off-centre hits lose speed only through the lower e.
* Rolling resistance and grass drag are estimates; I found no published data for a baseball rolling on turf.
* Audio uses Unity's built-in 3D panning rather than an HRTF plugin.
