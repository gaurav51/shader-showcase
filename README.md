# Shader Showcase (Unity 6 · URP)

[![Buy Me a Coffee](https://img.shields.io/badge/Buy%20Me%20a%20Coffee-support-FFDD00?logo=buymeacoffee&logoColor=black)](https://buymeacoffee.com/gauravsharma51)

A playable gallery of 45 hand-written HLSL shaders inspired by techniques used in modern games, laid out on islands in a stylised ocean, plus a second scene of particle VFX set pieces (see [VFX & particles scene](#vfx--particles-scene)) and a third, 2D scene of eighteen sprite and screen shaders (see [2D shaders scene](#2d-shaders-scene)).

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

## 2D shaders scene

An orthographic gallery wall of eighteen 2D shaders: six sprite effects, six procedural FX panels and six whole-panel scenes. Every effect reacts to the pointer (hover and click), every sprite is painted in code by the builder (no imported art), and the shaders are unlit, premultiplied-alpha and untagged so they work on a `SpriteRenderer` or a quad with both the Universal and the 2D renderer.

![2D overview](Screenshots/2d-overview.png)

| | | |
|---|---|---|
| ![Sprite outline glow](Screenshots/2d-sprite-outline-glow.png) | ![Dissolve & burn](Screenshots/2d-dissolve-burn.png) | ![Hologram glitch](Screenshots/2d-hologram-glitch.png) |
| ![Embossed gold & shine](Screenshots/2d-embossed-gold-shine.png) | ![Wind sway foliage](Screenshots/2d-wind-sway-foliage.png) | ![Holographic foil card](Screenshots/2d-holographic-foil-card.png) |
| ![Toon campfire](Screenshots/2d-toon-campfire.png) | ![Vortex portal](Screenshots/2d-vortex-portal.png) | ![Lightning strike](Screenshots/2d-lightning-strike.png) |
| ![Shockwave distortion](Screenshots/2d-shockwave-distortion.png) | ![Metaball lava lamp](Screenshots/2d-metaball-lava-lamp.png) | ![Liquid orb](Screenshots/2d-liquid-orb.png) |
| ![Moonlit lake reflection](Screenshots/2d-moonlit-lake-reflection.png) | ![Top-down ocean](Screenshots/2d-top-down-ocean.png) | ![Fog of war](Screenshots/2d-fog-of-war.png) |
| ![Retro palette dither](Screenshots/2d-retro-palette-dither.png) | ![CRT monitor](Screenshots/2d-crt-monitor.png) | ![Kaleidoscope](Screenshots/2d-kaleidoscope.png) |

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

Procedural FX:

- **Toon campfire:** fbm-eroded teardrops posterised into cartoon bands, three tongues that lean toward the pointer, logs, an ember bed and sparks
- **Vortex portal:** 1/r twisted fbm, a lensed starfield, an event horizon with a photon ring and sparks falling in on log spirals
- **Lightning strike:** distance to a jagged, end-pinned noise path with three branches and a strike/re-strike envelope that lights the clouds; it arcs to the pointer and strikes where you click
- **Shockwave distortion:** gaussian-derivative ring displacement with a per-channel chromatic split over a hex mosaic
- **Metaball lava lamp:** an inverse-square blob field shaded from its gradient inside a glass capsule; the pointer adds a blob
- **Liquid orb:** a health-globe style flask whose fill and slosh run on a damped spring in C# (`Shader2DLiquidOrb`)

Whole-panel scenes:

- **Moonlit lake reflection:** one procedural scene function drawn twice, the second time mirrored with perspective waves, depth tint and a moon glitter path; click drops a pebble
- **Top-down ocean:** island SDF, banded depth, Voronoi caustics, rolling shore foam, open-water crests and a pointer wake
- **Fog of war:** a noisy reveal mask from a wandering torch and the pointer's lantern over a dungeon map, with layered drifting fog
- **Retro palette dither:** pixel snapping, four 4-colour palettes and 4×4 Bayer dithering, with a before/after wipe
- **CRT monitor:** barrel distortion, convergence error, scanlines, aperture grille, rolling bar, bezel and channel-change static
- **Kaleidoscope:** polar folding into a mirrored wedge filled with animated Voronoi stained glass over warped noise

## Layout

- `Assets/ShaderShowcase/Shaders/`: all shaders (plus `ShowcaseNoise.hlsl`, `ShowcaseShadow.hlsl`)
- `Assets/ShaderShowcase/Scripts/`: camera, HUD and small runtime helpers
- `Assets/ShaderShowcase/Editor/ShaderShowcaseBuilder.cs`: builds the whole scene procedurally (**Tools ▸ Shader Showcase ▸ Build Showcase Scene**)
- `Assets/ShaderShowcase/Editor/ShowcaseCinematicBuilder.cs`: builds the cinematic scene and its Timeline (custom shot track: `ShowcaseShotTrack`, `ShowcaseShotClip`, `ShowcaseCinematicRig`)
- `Assets/ShaderShowcase/Generated/`: meshes and materials produced by the builder
- `Assets/VfxShowcase/Shaders/`: VFX particle and environment shaders (shared helpers in `VfxCommon.hlsl`)
- `Assets/VfxShowcase/Scripts/`: galaxy simulation, light/material pulse, lightning (arcs and storm bolts), shield-hit and teleport helpers
- `Assets/VfxShowcase/Editor/VfxShowcaseBuilder.cs` (+ `VfxShowcaseBuilder.Outer.cs` for the outer ring): builds the VFX scene and every particle system procedurally
- `Assets/VfxShowcase/Generated/`: meshes, materials, post-processing profile and particle light prefab produced by the builder
- `Assets/Shader2DShowcase/Shaders/`: the 2D shaders (shared helpers in `Shader2DCommon.hlsl`: pointer uniforms, SDFs, noise, Voronoi, Bayer)
- `Assets/Shader2DShowcase/Scripts/`: orthographic gallery camera, panel pointer feed (`_Pointer`, `_Click`), HUD and the liquid-orb spring
- `Assets/Shader2DShowcase/Editor/`: `Shader2DShowcaseBuilder.cs` builds the scene, `Shader2DSpritePainter.cs` paints every sprite from SDFs, `Shader2DShowcaseCapture.cs` renders the screenshots
- `Assets/Shader2DShowcase/Generated/`: sprites, materials and the post-processing profile produced by the builder

## Support

If these shaders and effects help you or you just enjoy them, you can [buy me a coffee](https://buymeacoffee.com/gauravsharma51). It keeps new effects and breakdowns coming. ☕
