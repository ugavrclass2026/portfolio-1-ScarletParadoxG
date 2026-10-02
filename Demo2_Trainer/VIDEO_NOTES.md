# Video notes: Batting Trainer (about 4–5 min)

These are the shots and narration points, mapped to the brief. Numbers come from `VALIDATION.md` and `VALIDATION_PLAYMODE.md`.

1. **Intro (15 s).** Batting trainer on Quest: a pitching machine, a tracked bat, a scored session. Graded on physics; five interacting systems.

2. **Launch (30 s).** Show the machine with its wheels spinning, then cycle pitch types (X) so the head tilt changes.
   - Say: two-wheel machine; v = (u₁+u₂)/2 and ω = (u₁−u₂)/2R; the head tilt sets the spin axis.
   - Say: the aim solver runs the same flight model, including wind and air density.

3. **Flight (45 s).** Throw a fastball, then a curveball, then a sweeper, with the trail on. Read the pitch panel each time: plate speed, time to plate, break in inches.
   - Say: quadratic drag (lecture 3) with C_D = 0.30 + 0.029·spin; Magnus with Nathan's C_L(S); air-relative velocity; spin decay.
   - Say: the fastball takes 0.402 s and loses 8.5 mph, matching MLB. The curve breaks −10/+9 in, the MLB average.

4. **Contact (60 s).** Show a sweet-spot hit, then an end-of-bat hit, comparing COR, q and the sting. Undercut for a fly ball (backspin), roll over for a grounder (topspin).
   - Say: the bat is a kinematic body on the controller grip pose; velocity comes from tracked poses (3-point difference, ω from quaternion deltas).
   - Say: effective bat mass 1/M_eff = 1/M + b²/I from the integrated profile; COR peaks at 0.50 at the sweet spot; Coulomb friction transfers spin.
   - Say: projected distance at contact equals measured carry.

5. **Tunnelling (30 s).** Say exactly this:
   - Ball vs. ground, fence and net uses PhysX **ContinuousSpeculative**. I tested Discrete and ContinuousDynamic in play mode, and both let a 50 m/s ball sink 28 cm; speculative stopped it at the surface.
   - Ball vs. bat uses my own **swept, sub-stepped test** at no more than 9 mm per sub-step. Over 4000 random impacts at 101 mph bat and 105 mph pitch it missed nothing deeper than 0.05 mm, where a discrete check missed 92%.

6. **Surface (30 s).** Show grounders on clay vs. grass, and a ball skipping and rolling out.
   - Say: e and μ per surface. PhysX alone applied almost no friction in a bounce (0.1%), so impact bounces use a Coulomb impulse; it matches the prediction and the ball picks up topspin. Rolling resistance acts as (5/7)·C_rr·g, plus grass-blade drag.

7. **Environment (30 s).** Switch presets with Y: calm, 10 mph out, Denver. Show the flags moving and point at the ρ readout.
   - Say: ISA density; log wind profile plus gusts; the same drive goes +28 ft in Denver and +33 ft with 10 mph blowing out.

8. **Timestep (20 s).** Say: fixed step is 1/120 s. At 1/50 s a curveball lands 6.5 cm off and a drive comes up 1 m short. At 1/120 s the errors are 2.7 cm and 0.43 m, 40× below the C_D uncertainty. Bat collision is independent of the step.

9. **Training loop and audio (30 s).**
   - Show a target challenge wedge, the barrel classification, the session score and best score, the miss feedback ("late by 40 ms, ball above the bat"), and taking a ball.
   - Say: all audio is spatialised: ball whoosh with Doppler, crack at the contact point, bounces where the ball lands, machine hum, wind in the trees.
