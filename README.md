# Shader Showcase (Unity 6 · URP)

A playable gallery of 45 hand-written HLSL shaders inspired by techniques used in modern games, laid out on islands in a stylised ocean.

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

## Layout

- `Assets/ShaderShowcase/Shaders/`: all shaders (plus `ShowcaseNoise.hlsl`, `ShowcaseShadow.hlsl`)
- `Assets/ShaderShowcase/Scripts/`: camera, HUD and small runtime helpers
- `Assets/ShaderShowcase/Editor/ShaderShowcaseBuilder.cs`: builds the whole scene procedurally (**Tools ▸ Shader Showcase ▸ Build Showcase Scene**)
- `Assets/ShaderShowcase/Editor/ShowcaseCinematicBuilder.cs`: builds the cinematic scene and its Timeline (custom shot track: `ShowcaseShotTrack`, `ShowcaseShotClip`, `ShowcaseCinematicRig`)
- `Assets/ShaderShowcase/Generated/`: meshes and materials produced by the builder
