# Demo2: Batting Trainer (Meta Quest)

A single-user baseball batting trainer for Meta Quest, built in Unity 6 (6000.5) with OpenXR and URP.
A two-wheel pitching machine feeds real MLB pitch types. You swing a tracked 34 in / 32 oz wood bat, and the trainer reports what happened: pitch speed, spin and break, time to the plate, exit velocity, launch angle, bat speed, where on the bat you hit it, and projected and measured carry. Each swing is classified with Statcast-style contact-quality buckets, and a session score tracks progress.

The demo is about the physics. Five systems interact, and every parameter is in SI units with a source:

```
 LAUNCH ──────────► FLIGHT ──────────► CONTACT ──────────► FLIGHT ──────────► SURFACE
 2-wheel machine    gravity + drag     tracked bat:        same force rules   PhysX contacts +
 sets v, spin axis  + Magnus + spin    restitution,        with the new       impact impulse
 aim solver uses    decay, relative    friction ->         spin (backspin     (e, Coulomb mu),
 the flight model   to the air         spin transfer       carries, side-     rolling resistance,
        ▲                 ▲                                spin hooks)        grass-blade drag
        └──── ENVIRONMENT: air density (altitude, temperature), wind with log profile and gusts ────┘
```

The systems feed each other. Spin from the **launch** sets the Magnus break in **flight**. The pitch's incoming spin and the bat's undercut set the outgoing spin at **contact**, and that spin decides whether a drive carries or hooks. Spin also changes how the ball checks up on the **surface**: bounce friction converts sliding into topspin. The **environment** changes every flight force, and the machine's aim solver accounts for it so pitches still find the zone.

---

## The physics systems

### 1. Launch: two-wheel pitching machine (`PitchingMachine.cs`)
The ball is pinched between two wheels with rim speeds u₁ and u₂. With no slip:

* ball speed **v = (u₁ + u₂)/2**
* spin **ω = (u₁ − u₂)/(2R)**, about the axis perpendicular to the wheel pair

The head rotates about the launch axis, which turns backspin into sidespin or topspin and so sets the direction of the break. The faster wheel sits opposite the intended break. The pitch panel shows the wheel rpm for every pitch.

**Aim solver.** The machine runs the *same* flight model the ball will feel, including mean wind and air density, at the same timestep. It Newton-iterates elevation and azimuth until the pitch crosses the front of the plate at the chosen target. Targets are random: 75% in the zone, the rest just off the edges so that taking pitches is trained too.

Presets match average MLB speed and movement (Baseball Savant 2023–24 leaderboards). A wheel machine can only impart transverse ("active") spin, so each preset's spin and tilt were solved numerically (`PhysicsValidation.TunePresets`) to reproduce the MLB average induced break:

| Pitch | mph | spin (rpm, active) | tilt (catcher's view) | IVB / HB (in) |
|---|---|---|---|---|
| Four-seam | 94 | 1820 | 11:07 | +16 / −8 |
| Sinker | 93 | 1642 | 9:58 | +8 / −15 |
| Changeup | 85 | 1268 | 9:47 | +6 / −14 |
| Slider | 86 | 318 | 2:35 | +1 / +5 |
| Sweeper | 82 | 1198 | 2:50 | +1 / +15 |
| Curveball | 79 | 955 | 4:34 | −10 / +9 |
| Batting practice | 55 | 755 | 12:00 | +14 / 0 |

### 2. Flight: gravity, drag, Magnus and spin decay (`AeroModel.cs`, `BallFlight.cs`, `TrajectorySimulator.cs`)
Gravity comes from PhysX. Each fixed step, `BallFlight` adds the aerodynamic acceleration computed from the velocity **relative to the air** (v_rel = v − wind):

* **Drag** (the lecture-3 quadratic rule): a = −½ ρ C_D A |v_rel| v_rel / m, with C_D = 0.3008 + 0.0292·(spin / 1000 rpm)
* **Magnus lift**: a = ½ ρ C_L A |v_rel|² (ω⊥ × v̂)/m, with C_L = 1.120 S / (0.583 + 2.333 S) and S = Rω/v. Only spin perpendicular to the airflow lifts; gyro spin does not.
* **Spin decay**: ω(t) = ω₀ e^(−t/τ), with τ = 25 s

The Rigidbody's linear and angular damping are set to 0, so all aerodynamics is explicit. `maxAngularVelocity` is raised from Unity's default of 7 rad/s, which would otherwise clamp a 2000 rpm pitch (209 rad/s) to 67 rpm.

`TrajectorySimulator` is an offline copy of the PhysX step (semi-implicit Euler: v += a·dt, x += v·dt), plus an RK4 reference. The aim solver, the projected-distance readout at contact, and the validation harness all use it, so predictions match the live ball. Measured in play, projected and measured carry agree within 2 ft.

### 3. Contact: the tracked bat (`TrackedBat.cs`, `BatModel.cs`, `BatBallCollision.cs`)
* **Tracked implement only.** The bat is rigidly attached to one controller's OpenXR grip pose, with the barrel along the little-finger-to-thumb axis. It is a **kinematic** Rigidbody moved with `MovePosition`/`MoveRotation`. There is no grabbing, and you can switch hands with a button.
* **Velocity from tracked poses.** Every frame the grip pose goes into a short history. Linear velocity comes from a 3-point backward difference, which is 2nd-order accurate with no lag. Angular velocity comes from successive rotation deltas (q₁q₀⁻¹ → axis·angle/dt), extrapolated half a frame. A 4-sample least-squares option is available for comparison. Each fixed step, the physics pose is extrapolated from the newest sample to the physics time. The bat surface velocity at the contact point is v = v_grip + ω × r.
* **Bat model.** A 34 in / 32 oz wood bat is described by its turned profile. Mass, centre of mass (23.3 in from the knob) and moment of inertia (I_cm = 0.036 kg·m²; swing weight about the 6 in pivot = 0.211 kg·m²) are integrated numerically from that profile. The implied wood density is 614 kg/m³ (ash ≈ 600–690).
* **Collision response** (impulse model):
  * Normal: J_n = −(1+e)·m_red·(v_rel·n), with m_red = (1/m + 1/M_eff)⁻¹ and **1/M_eff = 1/M + b²/I_cm**. The bat recoils as a free body, because the hands can't act within the ~1 ms collision (Nathan 2000).
  * **COR along the barrel**: peaks at the BBCOR limit of 0.50 at the sweet spot (6 in from the tip) and falls off toward the tip and handle, where energy goes into bending vibrations.
  * **Tangential**: Coulomb friction |J_t| ≤ μJ_n with μ = 0.5, capped at the impulse that stops the contact point slipping, so the ball rolls off the bat. The resulting **spin transfer** Δω = (r × J)/I is what gives undercut balls backspin and pulled balls hook spin.
* **Haptics.** Sweet-spot hits give a short, soft pulse. Off-centre hits "sting" with a longer, stronger one.

### 4. Surface: bounce, friction and roll (`BallFlight.cs`, `SurfaceProperties.cs`)
The ground is a 1 m-thick slab of grass, with an infield-clay mesh and a warning-track mesh 3 cm above it. That gap exceeds PhysX's summed contact offsets, so the ball never touches two surfaces at once. The outfield fence is a padded wall and a net sits behind the plate.

| Surface | e (normal COR) | μ (Coulomb) | C_rr (rolling) | blade drag |
|---|---|---|---|---|
| Grass | 0.45 | 0.40 | 0.18 | 0.25 s⁻¹ (3 cm blades) |
| Infield clay | 0.50 | 0.55 | 0.15 | — |
| Warning track | 0.45 | 0.60 | 0.20 | — |
| Fence padding | 0.25 | 0.50 | — | — |
| Net | 0.10 | 0.80 | — | — |

* **PhysX** detects the contacts, prevents penetration and handles resting and rolling contact.
* **Impact bounces** (normal speed above 1 m/s) use the same impulse model as the bat, with e and μ read from the surface's PhysicsMaterial. I measured PhysX alone applying almost no friction during a one-step impact: tangential speed fell 0.1% where Coulomb friction predicts 22%. A skipping ball would never slow down or pick up topspin. With the model, a bounce matches the Coulomb prediction exactly and the ball leaves spinning (Cross, *Grip-slip behaviour of a bouncing ball*, AJP 70, 2002).
* **Rolling resistance** acts as a torque at the contact, so a rolling ball decelerates at (5/7)·C_rr·g. **Grass-blade drag** is a speed-proportional drag while the bottom of the ball is inside the 3 cm blade layer, so it also catches skipping balls between contacts. Both act on the topmost surface found by one raycast per step, so overlapping colliders can't double-count.

### 5. Environment: air and wind (`FieldEnvironment.cs`, `AeroModel.cs`)
* **Air density** comes from the ISA barometric formula plus the ideal gas law: ρ = p/(287.05 T), p = 101325(1 − 2.25577·10⁻⁵ h)^5.25588. Presets include sea level at 20 °C (1.204 kg/m³), Denver at 1609 m and 25 °C (0.975), and a cold night at 4 °C (1.27).
* **Wind** is specified at 10 m and scaled with a logarithmic boundary-layer profile, u(z) = u_ref·ln(z/z₀)/ln(10/z₀) with z₀ = 0.03 m for mown grass. A ball at its apex feels more wind than a grounder. Gusts vary speed (±30%) and direction (±20°) smoothly using Perlin noise. Flags in centre field and on the backstop show the live wind.

---

## Accuracy

### Parameters and sources
| Quantity | Value | Source |
|---|---|---|
| Ball mass, circumference | 0.145 kg, 9.125 in (R = 36.9 mm) | MLB Official Baseball Rules 3.01 (5–5.25 oz, 9–9.25 in) |
| Ball moment of inertia | 0.4 mR² | uniform-sphere approximation used by Nathan |
| C_D, C_L | as above | A. M. Nathan, trajectory calculator fits, baseball.physics.illinois.edu; cross-checked against Sawicki, Hubbard & Stronge, *AJP* 71, 1152 (2003) (C_L within ~5%) and Adair, *The Physics of Baseball* (C_D ≈ 0.35) |
| Spin decay τ | 25 s | value used in Nathan's calculator (assumed) |
| Bat | 34 in, 32 oz, 2.5 in barrel | MLB Rule 3.02; common pro model |
| Ball–bat COR | 0.50 at the sweet spot | NCAA/NFHS BBCOR standard (set to match wood) |
| Sweet spot | 6 in from the tip | Nathan, *AJP* 68, 979 (2000) |
| Ball–bat friction | μ = 0.5 | Nathan et al., *Spin of a batted baseball*, Procedia Eng. 34 (2012) |
| Pitch speeds and movement | see table above | Baseball Savant 2023–24 averages |
| Release | 54 ft from the plate, 5.85 ft high | Statcast average extension and release height |
| Bat speed (Statcast definition) | measured 6 in from the tip | Statcast bat tracking (MLB average ~72 mph) |
| Air density | ISA + ideal gas | ISA standard atmosphere |
| Surface e, μ | table above | estimates within published ranges; drop- and bounce-tested in-engine |
| C_rr, blade drag | table above | **estimates** (no published baseball-on-turf data found); roll-outs reported below |

### Fixed timestep: 1/120 s (8.33 ms)
Chosen deliberately from the timestep study in [VALIDATION.md](VALIDATION.md). That study compares the PhysX scheme against an RK4 reference at 0.1 ms:

| dt | fastball location error | curveball location error | 400 ft drive carry error |
|---|---|---|---|
| 1/50 s (Unity default) | 23 mm | 65 mm (almost a ball diameter) | −1.04 m |
| 1/90 s | 13 mm | 36 mm | −0.58 m |
| **1/120 s (used)** | **10 mm** | **27 mm** | **−0.43 m** |
| 1/240 s | 5 mm | 13 mm | −0.22 m |

The error is first order, so halving dt halves it. At 1/120 s the integration error is about 40× smaller than the model uncertainty: C_D ± 0.03 moves the same drive ±17 ft. Running at 240 Hz would cost PhysX steps for no meaningful gain.

**What would change with a different step:**
* At **1/50 s** the curveball crosses the plate ~6.5 cm from where the RK4 reference puts it, drives fall ~1 m short, and ground impacts at 40 m/s move the ball 80 cm per step, which speculative CCD catches earlier and with a bigger gap.
* The **bat collision does not depend on the step**. It is swept and sub-stepped, so the sub-step count scales with motion per step.
* The **aim solver** uses the same dt as the physics, so aim stays exact at any step.

### Tunnelling
* **Ball vs. ground, fence and net: PhysX continuous collision detection.** I tested the modes in play mode by firing a 50 m/s ball steeply into the ground ([VALIDATION_PLAYMODE.md](VALIDATION_PLAYMODE.md)). **Discrete and ContinuousDynamic both let the ball sink 28 cm into the ground** before the solver pushed it out; the 1 m slab is what saved them. **ContinuousSpeculative stopped it at the surface**, with the correct rebound, so the ball uses speculative CCD. The trade-off is that at extreme impact speeds it can rebound a few cm early (measured 8 cm at a 43 m/s vertical impact).
* **Ball vs. bat: our own swept test.** Bat and ball both move during a step: the ball along its PhysX path, the bat between two tracked poses. The step is sub-sampled so relative motion between samples is at most R/4 (9 mm), typically 60–70 sub-steps per 8.3 ms step. The first contact is then bisected (16 iterations) and the impulse is applied at that instant. Over 4000 random impacts at extreme speed (101 mph bat tip, 105 mph pitch), this found **every contact except 4 grazes shallower than 0.05 mm, with 0 false hits**. A plain overlap test at the end of each step missed **92%**.

### What I checked, and how
All of these come from code in the project: **Batting Trainer ▸ Run Physics Validation** writes `VALIDATION.md`, and the `PlayModeChecks` component writes `VALIDATION_PLAYMODE.md`.

| Check | Result | Reference |
|---|---|---|
| 94 mph fastball, time to plate | **0.402 s**, plate speed 85.5 mph (−9.0%) | ~0.40–0.42 s; −8 to 9 mph |
| Curveball break | IVB −10.0 in, HB +9.0 in | MLB avg ≈ −10 / +9 |
| Drive carry: 100 mph, 28°, 2000 rpm | **407 ft**, 5.3 s hang | Statcast ≈ 390–410 ft |
| Drive carry: 105 mph, 28°, 2200 rpm | 430 ft | ≈ 420–430 ft |
| Same drive in Denver | +28 ft (+6.9%) | "Coors effect" ≈ +5%, 20–25 ft |
| 10 mph wind blowing out | +33 ft (3.3 ft/mph) | rule of thumb 3–4 ft/mph |
| Sweet-spot exit speed (90 mph pitch, 70 mph bat) | 107.1 mph, which equals q·v_p + (1+q)·v_b with q = 0.232 | Nathan: q ≈ 0.2, 105–110 mph |
| Undercut 1 in | 26° launch, 2500 rpm backspin | fly balls 1000–3000 rpm |
| Drop test (restitution) | measured e = 0.44 / 0.49 / 0.44 vs. set 0.45 / 0.50 / 0.45 (air drag accounts for the difference) | material values |
| Oblique bounce (25 m/s, 20°) on grass | tangential 23.4 → 18.3 m/s and 3300 rpm (= Coulomb prediction); PhysX alone: 23.3 m/s, 0 rpm | Coulomb friction |
| Prediction vs. measurement in play | projected carry = measured carry ± 2 ft | same integrator |

---

## Training loop
* **Reps.** By default the machine auto-feeds: three amber beeps and the feed light, then a green "go". Each session is 20 pitches. Manual feed is on the off-hand trigger.
* **Per-pitch feedback.**
  * **Pitch panel:** pitch type, release and plate speed, spin rpm and tilt, wheel rpm, time to plate, and break (vertical/horizontal, in inches).
  * **Strike zone:** a frame at the plate. The crossing point is marked green for strikes and red for balls.
  * **Result panel:** exit velocity, launch angle, spray angle, bat speed at the sweet spot, smash factor, collision efficiency q, a *where-on-the-bat* bar showing distance from the sweet spot, COR, batted-ball backspin and sidespin, projected distance at contact, and measured carry, hang time, landing surface, roll-out and apex.
  * **Misses:** "missed by X cm, ball passed ABOVE/BELOW the bat" and "timing EARLY/LATE by N ms" (peak bat speed vs. the ball reaching the ideal contact point).
  * **Takes:** called strike, or "good take, ball" (+15 points for discipline).
* **Hit quality.** Statcast's barrel definition (EV ≥ 98 mph with the launch-angle window widening with speed) plus simplified versions of the other buckets: solid, flare/burner, under, topped, weak, foul.
* **Target challenges.** Each pitch can carry a target: barrel it, line drive up the middle, pull it into the gap, go the other way, hard-hit 95+ mph, or drive it 350+ ft. Directional targets are drawn on the field as a green wedge and are mirrored for left-handed batters. Meeting a target is worth +50.
* **Session score.** Points for contact quality, target bonus, home-run bonus and a hard-hit streak bonus. Session stats show contact %, average and max EV, barrels, hard-hit balls, longest drive and good takes. The best score persists between sessions. Landing spots stay marked on the field, colour-coded by quality, with distance labels.

## Immersive audio
Every sound is a world-positioned `AudioSource` with `spatialBlend = 1`, so it has distance attenuation and is panned relative to the head-tracked listener. The ball's air-rush also uses Doppler. All clips are synthesized at start-up (`ProceduralClips.cs`); there are no audio assets.
* **Ball approach:** a looping air-rush on the ball itself. Its loudness follows airspeed² and its pitch follows speed, so you hear the pitch come from the machine and sweep past you.
* **Impacts:**
  * the **bat crack** plays at the contact point: crisp on the sweet spot, a dull ringing "thunk" from the bat's bending modes when you miss it;
  * **bounces** where the ball lands: separate grass and clay sounds, loudness scaled by impact speed;
  * the **fence** clangs and the **backstop net** thumps;
  * the **machine** hums at a pitch that follows wheel rpm and thumps on release.
* **Ambience:** wind beds in the trees around the park, louder with stronger wind, birdsong from the trees, and the countdown beeps from the machine.

## Controls (controllers and headset only)
| Hand | Input | Action |
|---|---|---|
| Off hand | Trigger | pitch now (manual feed) / start a new session from the summary |
| Off hand | X / A | next pitch type |
| Off hand | Y / B | next weather/altitude preset |
| Off hand | Stick ◄ ► | pitch speed −/+ 2 mph |
| Off hand | Stick ▲ / ▼ | auto-feed on/off / random pitch mix |
| Off hand | Stick click | target challenges on/off |
| Bat hand | A / X | switch batting side (bat moves to the other hand, you move to the other box) |
| Bat hand | B / Y | restart session |
| Bat hand | Stick click | ball trail on/off |

There is no locomotion. You stand in the batter's box, the tracking origin is the floor, and the long-press Meta button recenters.

## Project layout
`Demo2/Assets/Trainer/Scripts`:
* `Physics/`: `BaseballSpec` (constants and sources), `AeroModel`, `TrajectorySimulator`, `BallFlight`, `BatModel`, `BatBallCollision`, `TrackedBat`, `SurfaceProperties`, `FieldEnvironment`, `WindIndicator`, `PhysicsValidation`, `PlayModeChecks`
* `Launch/PitchingMachine`
* `Training/TrainingSession`, `HitClassifier`, `FieldGeometry`
* `Audio/ProceduralClips`, `TrainerAudio`
* `UI/WorldPanel`
* `XR/TrainerInput`, `DebugSwingBot`, an editor-only bot that swings when no headset is connected, used for automated testing

`Demo2/Assets/Trainer/Editor`: `SceneBuilder` (**Batting Trainer ▸ Build Scene** generates the whole scene from code), `QuestBuild` (**Configure Quest Build**, **Build Quest APK**) and `ValidationMenu`.

## Deployment
* **Settings:** Android, IL2CPP, ARM64, Vulkan, min API 32, OpenXR with the Meta Quest feature and the Oculus Touch / Quest Touch Plus / Touch Pro controller profiles.
* **Build:** **Batting Trainer ▸ Build Quest APK** writes `Demo2/Builds/BattingTrainer.apk`.
* **Install:** `adb install -r BattingTrainer.apk`, or use Meta Quest Developer Hub.

## Video
_TODO: link._

## Release
_TODO: link to the GitHub Release with the APK._

## Third-party assets
None. All textures, meshes and sounds are generated in code.

## Known limitations
* The lift fits over-predict pitch movement slightly. To match MLB movement, the presets use active spin about 10–20% below Statcast averages.
* The ball–bat impulse treats the bat's tangential response through the same effective mass and ignores rotation of the bat about its long axis. The COR-vs-position curve is a fitted shape, not a measured one.
* Rolling resistance and grass-blade drag are estimates (5 m/s roll stops in 6.5 m on grass and 10.4 m on clay; an 89 mph grounder rolls ~300 ft).
* Audio uses Unity's built-in 3D panner rather than an HRTF spatializer plugin.
