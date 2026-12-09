# Shader Showcase (Unity 6 · URP)

[![Buy Me a Coffee](https://img.shields.io/badge/Buy%20Me%20a%20Coffee-support-FFDD00?logo=buymeacoffee&logoColor=black)](https://buymeacoffee.com/gauravsharma51)

A playable gallery of 45 hand-written HLSL shaders inspired by techniques used in modern games, laid out on islands in a stylised ocean, plus a second scene of seventeen particle VFX set pieces (see [VFX & particles scene](#vfx--particles-scene)).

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

## Support

If these shaders and effects help you or you just enjoy them, you can [buy me a coffee](https://buymeacoffee.com/gauravsharma51). It keeps new effects and breakdowns coming. ☕
