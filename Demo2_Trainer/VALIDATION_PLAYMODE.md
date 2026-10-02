# Play-mode physics checks (PhysX surfaces)

Fixed timestep 8.33 ms. Each test uses its own ball away from the batter.

## Drop test (restitution)

| Surface | Drop (m) | Impact speed (m/s) | Rebound apex (m) | Measured e | PhysicsMaterial e |
|---|---|---|---|---|---|
| grass | 2.0 | 6.09 | 0.384 | 0.438 | 0.45 |
| infield clay | 2.0 | 6.09 | 0.472 | 0.486 | 0.50 |
| warning track | 2.0 | 6.09 | 0.384 | 0.438 | 0.45 |

## High-speed ground impact (CCD)

50 m/s at 60° below horizontal onto the grass slab (ball travels 42 cm per step; radius 3.7 cm).

| Rigidbody collision mode | Lowest centre height (cm) | Penetration (cm) | Rebound vy (m/s) |
|---|---|---|---|
| Discrete | -24.2 | 27.9 | 19.4 |
| ContinuousDynamic | -24.2 | 27.9 | 19.4 |
| ContinuousSpeculative (used) | 11.8 | 0.0 | 19.4 |

## Oblique bounce (friction during impact)

25 m/s at 20° below horizontal, no spin. Coulomb prediction: tangential loss = min(μ(1+e)v_n, (2/7)v_t) (rolling cap for I = 0.4 mR²).

| Surface | v_t in | v_t out | Coulomb v_t out | v_n out | e·v_n in | Spin out (rpm) |
|---|---|---|---|---|---|---|
| grass (PhysX contact only) | 23.34 | 23.31 | 18.13 | 4.07 | 4.04 | 0 |
| grass | 23.39 | 18.26 | 18.26 | 3.98 | 3.98 | 3317 |
| infield clay | 23.39 | 16.71 | 16.71 | 4.42 | 4.42 | 4324 |

## Roll-out (rolling resistance + blade drag)

| Surface | v0 (m/s) | Distance to stop (m) | Time (s) |
|---|---|---|---|
| grass | 5 | 6.5 | 2.9 |
| grass | 15 | 33.1 | 5.7 |
| infield clay | 5 | 10.4 | 4.0 |

## Skipping ground ball

40 m/s (89 mph) launched 6° downward from 1 m onto outfield grass with topspin: 2 bounces, stopped after 93 m (307 ft) in 8.2 s.

