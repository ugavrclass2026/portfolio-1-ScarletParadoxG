# Video notes: Batting Trainer (about 4–5 min)

These are the shots and narration points, mapped to the brief. The numbers are the ones in README.md.

1. **Intro (15 s).** Batting trainer on Quest: a pitching machine, a tracked bat, a scored session. Five interacting physics systems.

2. **Launch (30 s).** Show the machine with its wheels spinning, then cycle pitch types (X) so the head turns.
   - Say: the launch is kinematic. The ball's Rigidbody is given its starting velocity and spin directly. The wheel speeds shown are worked out backwards from the two-wheel rule v = (u₁+u₂)/2, ω = (u₁−u₂)/2R, and the head turns to match the spin direction.
   - Say: the machine test-throws each pitch in the same simulator (same forces, same 1/120 s step) and corrects its aim.

3. **Flight (45 s).** Throw a fastball, a curveball and a sweeper, with the trail visible. Read the pitch panel each time.
   - Say: quadratic drag (lecture 3), C_D = 0.35; Magnus along ω × v with C_L from Sawicki; both use velocity relative to the air.
   - Say: the fastball reaches the plate in 0.40 s and loses about 8 mph; the curve breaks −10/+9 in, the MLB average.

4. **Contact (60 s).** Show a sweet-spot hit vs. an end-of-bat hit (compare COR and the sting), an undercut fly ball (backspin) and a topped grounder.
   - Say: a kinematic Rigidbody follows the controller; its velocity comes from tracked poses (3-point difference, ω from rotation change). The hit itself isn't a PhysX collision: a script sweeps the bat's and ball's motion after each physics step and writes the impulse result into the ball's Rigidbody.
   - Say: the impulse uses restitution 0.50 at the sweet spot and a 0.65 kg effective bat mass, giving 106 mph for a 90 mph pitch and 70 mph swing, which is Nathan's formula. Friction gives the spin.
   - Say: projected distance at contact = measured carry.

5. **Difficulty (20 s).** Click the bat-hand stick: Easy → Normal → Pro, and show the hit-zone tube shrinking.
   - Say: slower wheels keep the same break; the hit zone is bigger, but a ball that only clips it is still a pop-up or a grounder.

6. **Tunnelling (30 s).** Say exactly this:
   - Ball vs. ground uses PhysX **ContinuousSpeculative**. In testing, Discrete and ContinuousDynamic let a 50 m/s ball sink 28 cm; speculative stopped it at the surface.
   - Ball vs. bat is a **swept test**, about 70 sub-steps of no more than 9 mm per 8.3 ms step, with bisection. A plain end-of-step check missed 92% of contacts.

7. **Surface (30 s).** Show grounders on clay vs. grass and a ball rolling out.
   - Say: e and μ per surface. PhysX alone barely applies friction in a bounce, so the ball uses the same impulse model as the bat, and it picks up topspin. Rolling resistance plus grass drag slows it.

8. **Environment (30 s).** Switch presets (Y): calm, wind out, Denver. Show the flags.
   - Say: density from ρ = p/(RT); the same drive goes +25 ft in Denver and +33 ft with 10 mph blowing out.

9. **Timestep (20 s).** Say: 1/120 s. At 1/50 s a curveball is 6.5 cm off and a drive 1 m short; at 1/120 s it's 2.7 cm and 0.43 m. The bat collision doesn't depend on the step.

10. **Training loop and audio (30 s).** Show a target wedge, a barrel, the score and best score, a miss with timing feedback, and taking a ball. Say that every sound is a 3D source: whoosh with Doppler, crack at the bat, bounces where the ball lands, machine hum, wind in the trees.
