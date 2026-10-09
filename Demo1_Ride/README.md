# Demo1: Ferris Wheel (WebXR)

A carnival Ferris wheel that runs in the browser, built with Three.js (r170) and WebXR in a single `index.html`.
You can watch the wheel from the fairground or ride in a gondola, in the browser or in a VR headset, and switch between day and night.

It demonstrates the basics of rendering and movement, with three layers of nested motion:
1. the wheel spins about its axle;
2. each gondola's pivot rotates opposite to the wheel, so the gondola stays level;
3. each gondola cabin sways gently about its pivot.

Riding is the same idea one level further down: the camera is made a child of a gondola, so it inherits all three motions without any extra code.

The visuals use physically based materials (roughness and metalness), a tiled grass texture, a concrete normal map, soft shadows, sixteen lights of three kinds, glowing bulbs and distance fog.

The scene graph that carries the motion:

```
 scene
  └─ ferrisRide ─────────────── fixed: supports and axle
      └─ wheel ──────────────── spins at +0.28 rad/s about its axle
          └─ gondolaPivot ×12 ─ sits on the rim; set to −(wheel angle) every frame
              └─ gondola ────── sways ±0.06 rad
                  └─ riderCamera ─ seat position (only gondola 1's is used)
                      └─ camera ─── attached here while riding
```

How they interact:
* The pivots are children of the wheel, so they travel round the rim with it. Only their *orientation* is cancelled, not their position.
* The sway is added below the pivot, so it is the only rotation the gondola keeps.
* The camera, once attached, gets the wheel's travel, the levelling and the sway, so the rider rises, falls and rocks with the cabin.
* Day and night change only the sun and the sky; the ride's own lights stay on, so the bulbs stand out at night.

---

## How a frame runs
`renderer.setAnimationLoop(animate)` calls `animate` once per displayed frame: from `requestAnimationFrame` in the browser, and from the XR session at the headset's refresh rate in VR. Each frame:

1. **Time step.** `dt = clock.getDelta()`, capped at **0.05 s**, so the wheel doesn't jump forward after the tab has been in the background.
2. **Wheel.** `wheel.rotation.z += 0.28 · dt`.
3. **Gondolas.** Each pivot is set to `−wheel.rotation.z`, and each gondola to the sway angle.
4. **Ground camera.** If not riding, the camera eases toward the ground viewpoint and looks at the wheel.
5. **Render.** `renderer.render(scene, camera)` updates every object's world matrix down the hierarchy and draws the frame. This is the step where the camera picks up its parents' motion.

The motion is computed in code every frame; there are no animation clips.

---

## The motion (`index.html`: MOTION, GONDOLAS)

### 1. The wheel
- `wheel` is a `THREE.Group` at the hub, 15 units above the ground (`ferrisRide` at y = 2, plus 13).
- It turns at **0.28 rad/s**, so one revolution takes 2π / 0.28 ≈ **22.4 s**.
- The rim ring, hub, spokes, bulbs and gondola pivots are all its children, so they all turn with it.

### 2. Levelling the gondolas
- Each `gondolaPivot` is placed on the rim at radius 10 (`(10 sin a, 10 cos a, 1)` for gondola angle a), one unit in front of the wheel.
- Every frame it is given the **inverse of the wheel's rotation**: `pivot.rotation.z = −wheel.rotation.z`.
- All the rotations are about parallel z axes, so the angles simply add up the hierarchy:

  **gondola angle in the world = wheel + pivot + gondola = θ + (−θ) + sway = sway**

  The wheel's rotation cancels out and the gondola hangs level wherever it is on the rim.
- The starting value `rotation.z = −angle` set when the gondolas are built is replaced on the first frame.

### 3. Sway
- Each gondola is rotated by **sway = 0.06 · sin(0.96 t)** rad (the code's `1.2 * 0.8`), about ±3.4° with a period of about 6.5 s.
- `t` is the clock's elapsed time, so every gondola sways by the same amount at the same moment.
- The gondola's origin, the point it swings about, is 0.1 units above the cabin's centre, so the cabin rocks about its middle.

---

## Riding (`index.html`: RIDER CAMERA, MOUNT, DISMOUNT)
- **Mount** calls `rider.add(camera)`, where `rider` is gondola 1's `riderCamera` group (0, 0.25, 0.2 in the gondola). Three.js removes the camera from its old parent, so it is now part of the ride's hierarchy.
- The camera is placed at (0, 0, −0.4) in that group and turned with `camera.rotation.set(0, 85.4, 0)`. Three.js angles are radians, so this is a yaw of about 213°, which faces out from the front of the wheel.
- From then on nothing in the code moves the camera. Rendering applies wheel → pivot → gondola → seat to it, so the rider's eye goes from about 5 to 25 units high and rocks with the sway.
- **Dismount** calls `scene.add(camera)`, puts it at the ground viewpoint (24, 8, 27) and points it at the wheel (0, 9, 0).
- **Ground view.** While not riding, each frame the camera moves a fraction **1 − 0.001^dt** of the way to the ground viewpoint and looks at the wheel. This fraction makes the easing the same at any frame rate: after one second only 0.1% of the gap is left. The camera starts at (24, 9, 28), so it settles into place as the page loads. Dismount jumps straight there.

---

## The scene (`index.html`: GROUND AND FAIRGROUND, FENCE, SUPPORT STRUCTURE, WHEEL, GONDOLAS)
The models are built from Three.js primitive shapes. Two helpers, `box()` and `cylinder()`, make a mesh that casts and receives shadows. Sizes are in scene units, which are metres in VR.

| Part | Built from | Size and position |
|---|---|---|
| Ground | plane, grass texture tiled 35 × 35 | 180 × 180 |
| Ride pad | cylinder, concrete with normal map tiled 8 × 8 | radius 17, 0.35 thick |
| Fairground path | flat ring, sand colour | radius 20 to 30 |
| Fence | 32 posts | radius 0.13, 1.4 tall, on a circle of radius 22 |
| Supports | one leaning leg each side | 0.75 × 18 × 0.75, at z = ±8, tilted 0.2 rad (11.5°) |
| Axle | cylinder | radius 0.65, 18 long, at the hub (y = 15) |
| Rim | torus, gold | radius 10.5, tube 0.28 |
| Hub | cylinder, gold | radius 1.25, 1.4 deep |
| Spokes | 12 bars, metal | 0.22 × 21 × 0.22, through the hub in 30° steps |
| Bulbs | 12 glowing spheres, each with a point light | radius 0.18, 7.8 from the hub |
| Gondolas | 12, one every 30° | blue cabin 2.3 × 1.7 × 1.6, red roof 2.55 × 0.18 × 1.85, yellow seat 1.5 × 0.28 × 0.65 |

### Materials
All materials are `MeshStandardMaterial`, Three.js's physically based material:

| Material | Used for | Settings |
|---|---|---|
| Grass | ground | `grass.jpg`, roughness 0.95 |
| Concrete | ride pad | grey, roughness 0.8, `concretenormal.jpg` normal map at 0.5 strength |
| Metal | supports, spokes | metalness 0.85, roughness 0.3 |
| Gold | rim, hub | metalness 0.95, roughness 0.25 |
| Dark | axle, fence posts | metalness 0.55, roughness 0.45 |
| Red / yellow / blue | roofs / seats / cabins | painted, roughness 0.5–0.55 |
| Light bulb | bulbs | emissive yellow, intensity 2.2, so they glow without needing light |

The normal map gives the flat pad a rough surface that catches the light, without extra geometry.

### Lighting
| Light | Type | Colour | Intensity, range | Shadows | Day | Night |
|---|---|---|---|---|---|---|
| Sun | directional, from (−30, 30, 20) | warm white | 3.2 | 2048² map covering 120 × 120 | on | **off** |
| Hub glow | point, at (0, 12, 0) | warm orange | 20, 35 | — | on | on |
| Fill | point, at (14, 5, 5) | blue | 13, 30 | — | on | on |
| Spotlight | spot, from (18, 28, 20) at (0, 8, 0), ≈26° cone | white | 45, 70 | 1024² map | on | on |
| Bulb lights ×12 | point, on the wheel (turn with it) | yellow | 30.5, 25.8 | — | on | on |

The point lights fade with the square of distance (decay 2) and the spotlight with decay 1.5. The sun and the spotlight cast **soft shadows** (`PCFSoftShadowMap`): the sun gives the main shadow of the wheel on the pad, and the spotlight adds a second one.

### Day and night (`index.html`: DAY/NIGHT)
| Mode | Sun | Sky and fog colour |
|---|---|---|
| Day (start) | on | light blue `#87b8e8` |
| Night | off | dark navy `#07111f` |

**Fog** (from 55 to 150 units) uses the same colour as the sky, so the far edge of the ground fades into it.

### Renderer
* Antialiasing on, with a hint to use the high-performance GPU.
* sRGB output, and the grass texture is marked sRGB, so colours look right.
* Pixel ratio capped at 2, so high-density screens don't render at 3× or more.
* WebXR enabled with the **`local-floor`** reference space, so the headset's floor is at y = 0 of the camera's parent.
* `VRButton` adds the ENTER VR button. There is no controller input.

---

## Controls
| Input | Action |
|---|---|
| **Mount** | ride in gondola 1 |
| **Dismount** | return to the ground view |
| **Day** | sun on, blue sky |
| **Night** | sun off, dark sky; the ride's lights stay on |
| **ENTER VR** (bottom of the page) | start the VR session |

The buttons are in the panel at the top left. There is no mouse, keyboard or controller input: the camera is fixed on the ground or on the gondola.

## Project layout
Everything is in `Demo1_Ride`:
* `index.html`: the page, its styles and the whole program, in one module script. It is split into sections by comment banners:
  * BASIC SETUP: scene, fog, camera, renderer, VR button
  * MATERIALS, LIGHTING
  * HELPERS: `box()` and `cylinder()`
  * GROUND AND FAIRGROUND, SIMPLE CARNIVAL FENCE
  * FERRIS WHEEL ROOT, SUPPORT STRUCTURE, ROTATING WHEEL, WHEEL SPOKES, GONDOLAS
  * RIDER CAMERA, MOUNT, DISMOUNT, DAY/NIGHT
  * MOTION: the per-frame `animate` loop
  * RESIZE: keeps the camera and canvas matched to the window
* `grass.jpg`: grass colour texture (512 × 512)
* `concretenormal.jpg`: concrete normal map (512 × 512)

Three.js and `VRButton` are imported from the jsDelivr CDN, so there is no build step and nothing to install.


## Video
https://www.youtube.com/watch?v=2geSljb3LGE

## Release
https://scarletparadoxg.github.io/

## Third-party assets
* Grass texture: https://www.filterforge.com/filters/10008.html
* Concrete normal map: https://www.filterforge.com/filters/586-normal.html
* Three.js r170 (MIT license), loaded from jsDelivr.
* Everything else is built in code from Three.js primitive shapes.

## Known limitations
* The application lags if hardware/graphics acceleration is turned off in the browser. Turning it on solves the issue. Every surface is lit by 16 lights and two shadow maps are drawn each frame, which is heavy without a GPU.
* There is no interaction inside VR. The buttons are part of the web page, so they can't be pressed in the headset.
* In VR, Three.js replaces the camera's position and rotation with the headset's pose, measured from the camera's parent. So:
  * when riding, your eyes are at standing height above the seat point, which is above the cabin roof, and the 213° yaw set on mount doesn't apply;
* All gondolas sway in step, by a fixed sine wave; the sway doesn't respond to the wheel's motion.
