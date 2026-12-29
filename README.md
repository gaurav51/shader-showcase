# Shader Showcase (Unity 6 · URP)

[![Buy Me a Coffee](https://img.shields.io/badge/Buy%20Me%20a%20Coffee-support-FFDD00?logo=buymeacoffee&logoColor=black)](https://buymeacoffee.com/gauravsharma51)

A playable gallery of 45 hand-written HLSL shaders inspired by techniques used in modern games, laid out on islands in a stylised ocean, plus a second scene of particle VFX set pieces (see [VFX & particles scene](#vfx--particles-scene)) and a third, 2D scene of thirty sprite and screen shaders (see [2D shaders scene](#2d-shaders-scene)).

![Overview](Screenshots/overview.png)

| | | |
|---|---|---|
| ![Water caustics](Screenshots/water-caustics.png) | ![Toon fire](Screenshots/toon-fire.png) | ![Glass](Screenshots/glass-refraction.png) |
| ![Interior mapping](Screenshots/interior-mapping.png) | ![Ink hatching](Screenshots/ink-hatching.png) | ![Holographic foil](Screenshots/holographic-foil.png) |
| ![Black hole](Screenshots/black-hole.png) | ![Shell fur](Screenshots/shell-fur.png) | ![Volumetric fireball](Screenshots/volumetric-fireball.png) |
| ![Iridescent crystal](Screenshots/iridescent-crystal.png) | ![Summoning circle](Screenshots/infernal-summoning-circle.png) | ![Divine marble & halo](Screenshots/divine-marble-halo.png) |
| ![Underwater](Screenshots/underwater.png) | ![Volumetric cloud](Screenshots/volumetric-cloud.png) | ![Waterfall](Screenshots/waterfall.png) |
| ![Invisibility cloak](Screenshots/invisibility-cloak.png) | ![Car paint](Screenshots/car-paint.png) | ![Watercolour](Screenshots/watercolour.png) |
| ![Ghosts](Screenshots/ghosts.png) | ![Jack-o'-lanterns](Screenshots/jack-o-lanterns.png) | ![Spectral fog](Screenshots/spectral-fog.png) |
| ![Neon sign](Screenshots/neon-sign.png) | ![PS1 retro](Screenshots/ps1-retro.png) | ![Waving flag](Screenshots/waving-flag.png) |

**Open it:** Unity 6000.0.58f2 → open `Assets/Scenes/ShaderShowcase.unity` → press Play.

**Cinematic:** open `Assets/Scenes/ShaderShowcaseCinematic.unity` → press Play for a 3½-minute Timeline fly-through of every shader with title cards (letterboxed, loops). Scrub or re-time shots in **Window ▸ Sequencing ▸ Timeline**; each clip on the *Camera & Titles* track has editable pivot, yaw/pitch/distance moves, FOV and title text. Rebuild it with **Tools ▸ Shader Showcase ▸ Build Cinematic Timeline Scene**.

![Cinematic](Screenshots/cinematic.png)

| Controls | |
|---|---|
| Mouse drag / scroll | Orbit and zoom |
| Tab / arrow keys | Next / previous exhibit |
| 1–9 | Jump to exhibit |
| 0 or Space | Overview |
| T | Toggle guided tour (starts by itself after 12 s idle) |

## Exhibits

- **Centre & inner rings:** iridescent crystal, toon / cel shading, hologram, dissolve / burn, energy shield, molten lava, dimensional portal, wind grass, shell fur (hops, and you can drag it: the strands react to gravity and inertia), refractive ice, black hole, liquid metal, volumetric fireball, topographic scanner, potion flask
- **Islands:** deformable snow, desert sand, holographic foil, rain-soaked street, soap bubbles, wireframe build
- **Outer islands:** water caustics, toon fire, glass & refraction, interior mapping, electric arcs, ink hatching
- **Hell:** infernal summoning circle, heat haze, corruption
- **Heaven:** heavenly clouds, god rays, divine marble & halo
- **Far isles:** invisibility cloak (active camo), car paint, watercolour, ray-marched volumetric cloud, waterfall
- **Haunted isle:** ghosts, jack-o'-lanterns, spectral ground fog
- **Night isles:** neon sign, PS1 retro (vertex snapping, affine textures, dither), waving flag
- **Under the sea:** full-screen underwater effect (dive at the red buoy): absorption fog, caustics, light shafts, Snell's window
- **Environment:** stylised Gerstner ocean, procedural aurora night sky

## VFX & particles scene

A second scene of seventeen VFX set pieces on two rings around a moonlit arena under a nebula sky. Every effect is built from Shuriken particle systems and custom HLSL shaders (no textures), with sub-emitters, trails, collisions, particle lights, distortion and HDR bloom. The outer ring adds shader-driven set pieces: gravitational lensing, a dissolve teleport, collision-driven shield ripples, refractive liquids and procedural lightning.

![VFX overview](Screenshots/vfx-overview.png)

Inner ring:

| | | |
|---|---|---|
| ![Particle galaxy](Screenshots/vfx-galaxy.png) | ![Campfire](Screenshots/vfx-campfire.png) | ![Explosion](Screenshots/vfx-explosion.png) |
| ![Plasma core](Screenshots/vfx-plasma-core.png) | ![Holy light pillar](Screenshots/vfx-holy-pillar.png) | ![Fire tornado](Screenshots/vfx-fire-tornado.png) |
| ![Ice nova](Screenshots/vfx-ice-nova.png) | ![Meteor shower](Screenshots/vfx-meteor-shower.png) | ![Fireworks](Screenshots/vfx-fireworks.png) |

Outer ring:

| | | |
|---|---|---|
| ![Firefly glade](Screenshots/vfx-firefly-glade.png) | ![Aegis shield](Screenshots/vfx-aegis-shield.png) | ![Singularity](Screenshots/vfx-singularity.png) |
| ![Spirit fountain](Screenshots/vfx-spirit-fountain.png) | ![Lightning storm](Screenshots/vfx-lightning-storm.png) | ![Arcane teleport](Screenshots/vfx-arcane-teleport.png) |

| ![Toxic cauldron](Screenshots/vfx-toxic-cauldron.png) | ![Blade storm](Screenshots/vfx-blade-storm.png) |
|---|---|

**Open it:** open `Assets/Scenes/VfxShowcase.unity` → press Play. Same controls as above. Rebuild it with **Tools ▸ VFX Showcase ▸ Build VFX Scene**.

- **Particle galaxy:** 14,000 stars on density-wave ellipse orbits (rotated ellipses make the spiral arms), placed each frame with `SetParticles`, above a projector beam
- **Campfire:** noise-eroded teardrop flames on a black-body ramp, lit smoke with ember under-glow, twinkling embers with trails, cracked glowing ember bed
- **Explosion:** flash, fireball, rolling smoke, sparks, trailing mesh debris, ground and air shockwaves (screen-space distortion with chromatic split), scorch decal, light pulse
- **Plasma core:** domain-warped plasma orb and atmosphere shell, gyroscope rings, crystal pylons with lightning arcs, inflowing energy
- **Holy light pillar:** twisting streaked light columns, spiral ribbons, rising motes, ground ripples, rotating rune circle
- **Fire tornado:** lathe-mesh fire funnel, spiralling flames, embers and dust, scorched ground
- **Ice nova:** looping burst of refractive ice shards (mesh particles) that shatter away, frost wave, mist, glints and snowfall
- **Meteor shower:** meteors with fire and smoke trails that collide with the floor and spawn impact flashes with lights, sparks, dust, shock rings and cooling scorch marks
- **Fireworks:** rockets with glitter trails bursting into colour-inherited peonies with trails, crackle and smoke

Outer ring:

- **Firefly glade:** bioluminescent mushroom ring (two-sided cap shader with Voronoi spots, rim glow, glowing gills and per-cap breathing), night wind-grass, noise-driven fireflies carrying real particle lights, rising spores, a fairy swirl with ribbon trails and low mist
- **Aegis shield:** turrets fire bolts with world collision at a triplanar hex dome; `OnParticleCollision` feeds the exact hit points to the shader as ripples racing across the lattice, and the dome glows where it meets the floor (scene depth)
- **Singularity:** a black hole that lenses the scene behind it (per-pixel thin-lens resampling of the opaque texture: Einstein ring, mirrored image, shadow), a Keplerian accretion disk with Doppler beaming, infalling sparks, spaghettified debris and polar jets
- **Spirit fountain:** a jet and an overflowing bowl of stretched droplets that collide with refractive pools and spawn splashes and ripple rings; the liquid shader adds depth absorption, probe reflections, centre ripples and drop rings
- **Lightning storm:** forked bolts built on the fly by recursive midpoint displacement with a strike, re-strike and decay flicker, a lit storm cloud, rain that splashes into a wet puddle, and impact sparks, shock rings and scorch marks (often on the lightning rod)
- **Arcane teleport:** a robed figure dissolves from the feet up (height + noise clip with a hot edge band and matching shadow), an edge-locked ring emitter sheds motes from the cut, a beam fires and the figure knits back together
- **Toxic cauldron:** a boiling Voronoi brew, thin-film mesh bubbles that pop into droplets through death sub-emitters, heavy vapour that spills over the rim and slides along the floor, and green witch fire
- **Blade storm:** a spinning crystal sword wrapped in crescent mesh-particle slashes whose shader sweeps a white-hot head along the arc with the tail chasing it, plus spark shells, hit flares and whirling dust

Shared shader techniques: soft particles from scene depth, premultiplied alpha with an additive/alpha blend control, packed custom vertex streams (age, random), a lit PBR arena floor with travelling groove pulses, and a realtime box-projected reflection probe so the floor mirrors the effects.

## Beyond scene

Six cosmic effects floating in open space. Each is one object with one material (the shattered reality uses two), so it can be copied into any URP scene and scaled.

| | | |
|---|---|---|
| ![Supernova](Screenshots/beyond-supernova.png) | ![Shattered reality](Screenshots/beyond-shattered-reality.png) | ![Tesseract](Screenshots/beyond-tesseract.png) |
| ![Wormhole](Screenshots/beyond-wormhole.png) | ![Star dragon](Screenshots/beyond-star-dragon.png) | ![Strange attractors](Screenshots/beyond-strange-attractors.png) |

**Open it:** open `Assets/Scenes/VfxBeyond.unity` → press Play. Same controls as above. Rebuild it with **Tools ▸ VFX Showcase ▸ Build Beyond Scene**.

- **Supernova:** a star swells, collapses and detonates into a ray-marched remnant whose noise expands with the blast, with two racing shock rings; loops every 18 s
- **Shattered reality:** a Voronoi-fractured pane that is invisible until it cracks, bursts to show another universe through the hole, then runs backwards and heals
- **Tesseract:** a hypercube rotated in 4D and projected to 3D; edge glow from exact ray/segment distances, faces shaded as thin film
- **Wormhole:** light traced through an Ellis wormhole, so you see a whole other sky inside the sphere and your own bent around it
- **Star dragon:** 180,000 particles placed on the GPU from their index alone, swimming after a pearl
- **Strange attractors:** 120,000 streaks riding the real orbits of the Aizawa, Halvorsen, Lorenz and Thomas systems, morphing from one to the next

The effects need the URP depth and opaque textures switched on (they are in `PC_RPAsset`).

## Entropy scene

Physics against tweens. 1,600 real rigidbodies are tweened into a shape, physics destroys it, and the tweens pick the pieces up from wherever they fell to build the next one. Speed is heat, so fast blocks glow and cool as they slow down.

| | | |
|---|---|---|
| ![Orbit](Screenshots/entropy-orbit.png) | ![Babel](Screenshots/entropy-babel.png) | ![Bloom](Screenshots/entropy-bloom.png) |
| ![Knot](Screenshots/entropy-knot.png) | ![Heart](Screenshots/entropy-heart.png) | ![Assembly](Screenshots/entropy-assembly.png) |

**Open it:** open `Assets/Scenes/Entropy.unity` → press Play. Click to blast a hole (a finished shape heals itself), Space for the next beat, 1-5 to jump to an act, right-drag to orbit, scroll to zoom, H to hide the UI. Rebuild it with **Tools ▸ Entropy ▸ Build Scene**.

- **Orbit:** a ringed planet with Keplerian rings, shot through by a meteor in slow motion; gravity itself is a tween, so the debris hangs before it falls
- **Babel:** forty courses of loose brick and a wrecking ball on a real joint
- **Bloom:** 1,600 dominoes in lines that split twice; only the inner 32 are pushed
- **Knot:** a trefoil that a singularity winds into an accretion disc, crushes and throws back out
- **Heart:** a voxel heart that beats faster and harder until it bursts

The bar at the top shows how many blocks the tweens and the physics own at that moment. **Tools ▸ Entropy ▸ Record Reel** plays one full loop, checks that every shape closes, and writes frames to `Recordings/Entropy`.

## Vertigo scene

A third-person character controller and a course in the sky to run it on. Seventeen moves that chain into each other, legs to learn them on, then a last one to run without stopping.

| | | |
|---|---|---|
| ![Slide](Screenshots/vertigo-slide.png) | ![Dash](Screenshots/vertigo-dash.png) | ![Wall run](Screenshots/vertigo-wall-run.png) |
| ![Wall jump](Screenshots/vertigo-wall-jump.png) | ![Ledge](Screenshots/vertigo-ledge.png) | ![Grapple](Screenshots/vertigo-grapple.png) |
| ![Vault](Screenshots/vertigo-vault.png) | ![Glide](Screenshots/vertigo-glide.png) | ![Rail](Screenshots/vertigo-rail.png) |
| ![Wall climb](Screenshots/vertigo-climb.png) | ![Swing bar](Screenshots/vertigo-bar.png) | ![Zipline](Screenshots/vertigo-zipline.png) |

**Open it:** open `Assets/Scenes/Vertigo.unity` → press Play. The control list on screen follows the device in use and lights up each move as it happens. Rebuild it with **Tools ▸ Vertigo ▸ Build Scene**.

| Controls | Keyboard & mouse | Gamepad |
|---|---|---|
| Run, look | WASD, mouse | Left stick, right stick |
| Jump, double jump, wall jump | Space | A |
| Dash | Shift | X or RB |
| Slide, crouch, roll out of a landing (hold) | C or Ctrl | B or LT |
| Grapple (hold) | E or left mouse | RT |
| Slam (in the air) | Q | Y |
| Glide (hold, once the double jump is spent) | Space | A |
| Vault, rail grind, wall climb | Run at a low wall, land on a rail, jump straight at a tall wall | |
| Swing bar, zipline | Jump to it; Space lets go | Jump to it; A lets go |
| Back to checkpoint / restart | R / Backspace | Select / Start |
| Hide the UI / free the mouse | H / Esc | |

- **Run:** half a second to run speed, then a sprint that builds while you commit to a direction; turns are limited by grip, so they get wider and cost more the faster you go, and stopping takes a few steps
- **Jump:** height follows how long you hold, with no floating at the top, coyote time after a ledge and a buffer before landing (which also saves your double jump)
- **Dash:** a flat burst on the ground or in the air, refilled by floors, walls and rings; the only thing that breaks the glass
- **Slide:** half height, faster downhill, and a jump out of it carries the speed; under a low roof it keeps crawling, so you cannot get stuck
- **Wall run and wall jump:** a shallow arc along any tall wall, then a kick to the next one; no wall can be used twice in a row
- **Ledge:** catches edges up to 2.35 m above your feet and pulls you over; steer sideways to move along one hand over hand
- **Landing roll:** hold slide as you land to roll out of a fall with your speed; land a long one on your feet and you stagger
- **Wall climb:** a few steps straight up a wall, then a jump for the edge
- **Vault:** running into anything between knee and chest carries you over it if it is thin and up onto it if it is not, with no button and no lost speed
- **Slam:** straight down at 38 m/s, through glass floors; a jump in the first 0.3 s after the impact goes twice as high
- **Glide:** a small canopy that trades height for distance, and climbs in columns of rising air
- **Rail:** speed comes from the slope; a hop towards another rail is aimed so that it lands there
- **Swing bar:** a pendulum that keeps some of your speed and gains more when you push with the swing; let go on the way up to fly to the next
- **Zipline:** hangs you from a cable that the slope speeds up and the wind holds back
- **Grapple:** a rope that takes up its own slack, so a swing keeps the speed you arrive with

The runner is a skinned humanoid played by an Animator Controller, `Assets/Vertigo/Animation/Runner.controller`: one state per move, blend trees for speed, rise and swing, and parameters that `RunnerAvatar.cs` fills in from the motor. Walking, jogging, sprinting, leaping, falling, landing and stumbling are cut from motion capture; the other moves are posed in `VertigoMotion.cs`, and **Build Scene** bakes both into ordinary humanoid clips, so changes made to them by hand are lost on the next build. On top of the clips the body leans with the forces on it, two-bone IK holds planted feet to the floor and hands to the edge, bar or cable, and the head looks where the camera does. Just before a running landing one foot already reaches for the floor, in the pose the run picks up from. The clips are baked for `Models/Runner.fbx`; replace that file with another Humanoid model and rebuild to change the runner. The mesh (`DefaultMale`) and the motion capture are from the samples of Unity's Timeline package ([Unity Companion License](http://www.unity3d.com/legal/licenses/Unity_Companion_License), for use in Unity projects); the suit is painted on it by a shader. Movement runs on its own 120 Hz tick, so it plays the same at any frame rate. **Tools ▸ Vertigo ▸ Check Moves** plays every move with simulated input and asserts the result, sends a bot round the course and throws random input at the collision. **Record Run** writes the bot's run to `Recordings/Vertigo`.

## 2D shaders scene

An orthographic gallery wall of thirty 2D shaders: ten sprite effects, ten procedural FX panels and ten whole-panel scenes. Every effect reacts to the pointer (hover and click), every sprite is painted in code by the builder (no imported art), and the shaders are unlit, premultiplied-alpha and untagged so they work on a `SpriteRenderer` or a quad with both the Universal and the 2D renderer.

![2D overview](Screenshots/2d-overview.png)

| | | |
|---|---|---|
| ![Sprite outline glow](Screenshots/2d-sprite-outline-glow.png) | ![Dissolve & burn](Screenshots/2d-dissolve-burn.png) | ![Hologram glitch](Screenshots/2d-hologram-glitch.png) |
| ![Embossed gold & shine](Screenshots/2d-embossed-gold-shine.png) | ![Wind sway foliage](Screenshots/2d-wind-sway-foliage.png) | ![Holographic foil card](Screenshots/2d-holographic-foil-card.png) |
| ![Toon campfire](Screenshots/2d-toon-campfire.png) | ![Vortex portal](Screenshots/2d-vortex-portal.png) | ![Lightning strike](Screenshots/2d-lightning-strike.png) |
| ![Shockwave distortion](Screenshots/2d-shockwave-distortion.png) | ![Metaball lava lamp](Screenshots/2d-metaball-lava-lamp.png) | ![Liquid orb](Screenshots/2d-liquid-orb.png) |
| ![Moonlit lake reflection](Screenshots/2d-moonlit-lake-reflection.png) | ![Top-down ocean](Screenshots/2d-top-down-ocean.png) | ![Fog of war](Screenshots/2d-fog-of-war.png) |
| ![Retro palette dither](Screenshots/2d-retro-palette-dither.png) | ![CRT monitor](Screenshots/2d-crt-monitor.png) | ![Kaleidoscope](Screenshots/2d-kaleidoscope.png) |
| ![Impact flash](Screenshots/2d-impact-flash.png) | ![Creeping frost](Screenshots/2d-creeping-frost.png) | ![Rain on glass](Screenshots/2d-rain-on-glass.png) |
| ![Arcane sigil](Screenshots/2d-arcane-sigil.png) | ![Plasma globe](Screenshots/2d-plasma-globe.png) | ![Synthwave horizon](Screenshots/2d-synthwave-horizon.png) |
| ![Gradient map](Screenshots/2d-gradient-map.png) | ![Dash ghosts](Screenshots/2d-dash-ghosts.png) | ![Crescent slash](Screenshots/2d-crescent-slash.png) |
| ![Bullet curtain](Screenshots/2d-bullet-curtain.png) | ![Iris wipe](Screenshots/2d-iris-wipe.png) | ![Spirit glade](Screenshots/2d-spirit-glade.png) |

**Open it:** open `Assets/Scenes/Shader2DShowcase.unity` → press Play. Click a panel to fly to it; once focused, clicks go to its shader. Rebuild it with **Tools ▸ 2D Shader Showcase ▸ Build 2D Shader Scene** and refresh these screenshots with **Capture Screenshots** in the same menu.

| Controls | |
|---|---|
| Hover / click | Interact with the shader under the pointer |
| Click a panel | Focus it (click again to interact) |
| Tab / arrow keys, 1–9 | Next / previous / jump to exhibit |
| Space, 0 or Esc | Overview |
| Right or middle drag / scroll | Pan / zoom at the cursor |
| T | Toggle guided tour (starts by itself after 15 s idle) |

Sprite effects:

- **Sprite outline glow:** sixteen alpha taps find the outline band, a wider ring makes the halo and a tight one the inner rim; the rainbow flows around the sprite with a chasing highlight (hover thickens it)
- **Dissolve & burn:** fbm plus distance from an origin is cut by a sweeping threshold, with a black-body edge, a char band and embers that rise from freshly burnt pixels (click to ignite from there)
- **Hologram glitch:** hashed time slices trigger bursts of block shear, RGB split and dropouts over a scanlined hologram with a scan bar and edge glow
- **Embossed gold & shine:** the sprite is a height map; central-difference normals are lit by the pointer, reflect a banded fake environment through a gold ramp and get a glint sweep and twinkling star sparkles
- **Wind sway foliage:** a fragment-side UV shear weighted by height squared (base wave, noise gusts, per-blade flutter) that the pointer pushes aside
- **Holographic foil card:** a tilt-driven rainbow broken up by a diamond emboss, foil masked to the frame and dark art, a glare band and facet glitter
- **Impact flash:** the sprite slams to white on a timer (or wherever you click), with a chromatic split, cracks from the hit, and a shock ring; hover lights the outline
- **Creeping frost:** a noise-and-distance threshold that ices a sprite with Voronoi facets, a cold tint and a refractive lookup, then thaws it (hover melts a hole)
- **Gradient map:** luminance pushed through a status-effect ramp (curse, fire, poison, gold) with a wipe between palettes, the recolor used by action platformers
- **Dash ghosts:** the sprite lunges and squashes along an aim vector, leaving tinted afterimages, the readable dash from precision platformers

Procedural FX:

- **Toon campfire:** fbm-eroded teardrops posterised into cartoon bands, three tongues that lean toward the pointer, logs, an ember bed and sparks
- **Vortex portal:** 1/r twisted fbm, a lensed starfield, an event horizon with a photon ring and sparks falling in on log spirals
- **Lightning strike:** distance to a jagged, end-pinned noise path with three branches and a strike/re-strike envelope that lights the clouds; it arcs to the pointer and strikes where you click
- **Shockwave distortion:** gaussian-derivative ring displacement with a per-channel chromatic split over a hex mosaic
- **Metaball lava lamp:** an inverse-square blob field shaded from its gradient inside a glass capsule; the pointer adds a blob
- **Liquid orb:** a health-globe style flask whose fill and slosh run on a damped spring in C# (`Shader2DLiquidOrb`)
- **Arcane sigil:** counter-rotating rings, tick marks and hashed rune tablets, a hexagram and a beam that tracks the pointer
- **Plasma globe:** jagged filaments pinned at the electrode and the glass, one of them dragged to the pointer, over fresnel glass and inner gas
- **Crescent slash:** a thick arc with a white leading edge and a cooling red trail; a click plays a three-hit combo
- **Bullet curtain:** a spiral volley plus a stream aimed at the pointer's hitbox; a click sends a bomb ring that erases the bullets it passes

Whole-panel scenes:

- **Moonlit lake reflection:** one procedural scene function drawn twice, the second time mirrored with perspective waves, depth tint and a moon glitter path; click drops a pebble
- **Top-down ocean:** island SDF, banded depth, Voronoi caustics, rolling shore foam, open-water crests and a pointer wake
- **Fog of war:** a noisy reveal mask from a wandering torch and the pointer's lantern over a dungeon map, with layered drifting fog
- **Retro palette dither:** pixel snapping, four 4-colour palettes and 4×4 Bayer dithering, with a before/after wipe
- **CRT monitor:** barrel distortion, convergence error, scanlines, aperture grille, rolling bar, bezel and channel-change static
- **Kaleidoscope:** polar folding into a mirrored wedge filled with animated Voronoi stained glass over warped noise
- **Rain on glass:** spherical drop lenses with trails refract a picture; dry glass is a five-tap blur and the pointer wipes a clear patch
- **Synthwave horizon:** a banded sun, two neon-rimmed ridges and a perspective grid that scrolls toward the camera (hover slides the sun)
- **Iris wipe:** two scenes trade places through a circle with a pixelated edge, the room transition used across 2D games
- **Spirit glade:** tree silhouettes eat shafts of light by stepping along the ray to the lamp, with a wisp you can plant (hover carries the lamp)

## Layout

- `Assets/ShaderShowcase/Shaders/`: all shaders (plus `ShowcaseNoise.hlsl`, `ShowcaseShadow.hlsl`)
- `Assets/ShaderShowcase/Scripts/`: camera, HUD and small runtime helpers
- `Assets/ShaderShowcase/Editor/ShaderShowcaseBuilder.cs`: builds the whole scene procedurally (**Tools ▸ Shader Showcase ▸ Build Showcase Scene**)
- `Assets/ShaderShowcase/Editor/ShowcaseCinematicBuilder.cs`: builds the cinematic scene and its Timeline (custom shot track: `ShowcaseShotTrack`, `ShowcaseShotClip`, `ShowcaseCinematicRig`)
- `Assets/ShaderShowcase/Generated/`: meshes and materials produced by the builder
- `Assets/VfxShowcase/Shaders/`: VFX particle and environment shaders (shared helpers in `VfxCommon.hlsl`)
- `Assets/VfxShowcase/Scripts/`: galaxy simulation, light/material pulse, lightning (arcs and storm bolts), shield-hit and teleport helpers
- `Assets/VfxShowcase/Editor/VfxShowcaseBuilder.cs` (+ `VfxShowcaseBuilder.Outer.cs` for the outer ring): builds the VFX scene and every particle system procedurally
- `Assets/VfxShowcase/Editor/VfxShowcaseBuilder.Beyond.cs`: builds the Beyond scene, its fractured mesh and its screenshots (shaders are `Beyond*.shader`, shared helpers in `BeyondCommon.hlsl`)
- `Assets/VfxShowcase/Generated/`: meshes, materials, post-processing profile and particle light prefab produced by the builder
- `Assets/Entropy/`: the Entropy scene: easing curves (`Tween.cs`), shape layouts, the show that owns the blocks, buffer-instanced block and floor shaders, and the builder/recorder
- `Assets/Vertigo/`: the Vertigo scene: movement (`RunnerMotor.cs`), Animator Controller and clips with the code that bakes them (`VertigoMotion.cs`), IK on top (`RunnerAvatar.cs`), an optional cloth cape (`RunnerCape.cs`, switch on `Runner Body ▸ Cape` to wear it), camera, effects, input, HUD, course shaders, the builder, and the scripted checks with their course bot
- `Assets/Shader2DShowcase/Shaders/`: the 2D shaders (shared helpers in `Shader2DCommon.hlsl`: pointer uniforms, SDFs, noise, Voronoi, Bayer)
- `Assets/Shader2DShowcase/Scripts/`: orthographic gallery camera, panel pointer feed (`_Pointer`, `_Click`), HUD and the liquid-orb spring
- `Assets/Shader2DShowcase/Editor/`: `Shader2DShowcaseBuilder.cs` builds the scene, `Shader2DSpritePainter.cs` paints every sprite from SDFs, `Shader2DShowcaseCapture.cs` renders the screenshots
- `Assets/Shader2DShowcase/Generated/`: sprites, materials and the post-processing profile produced by the builder

## Support

If these shaders and effects help you or you just enjoy them, you can [buy me a coffee](https://buymeacoffee.com/gauravsharma51). It keeps new effects and breakdowns coming. ☕
