using System.Collections.Generic;
using ShaderShowcase.EditorTools;
using UnityEngine;
using UnityEngine.Rendering;
using PSS = UnityEngine.ParticleSystemVertexStream;

namespace VfxShowcase.EditorTools
{
    // Third ring: eight more set pieces on the widened arena, between the outer-ring stations'
    // sight lines (angles 0, 45, ... 315 at ThirdRadius).
    public static partial class VfxShowcaseBuilder
    {
        const float ThirdRadius = 31f;

        static void BuildThirdStations(Transform exhibits, ref int order, Material mStone, Material mMetal, Material mRock, Material mWood)
        {
            var tube = AssetDatabase_LoadMesh("OpenTube");

            BuildVolcano(StationAt(exhibits, 0f, ThirdRadius, "Volcano", ref order,
                "Flowing lava-river shader • lava bombs with trails and collision splats • ash plume",
                "The cone's shader carves meandering lava rivers in (angle, height) space and scrolls a crust texture downhill inside them, hotter near the crater, over a Voronoi crack network that glows near the flows. Lava bombs arc out on gravity with ribbon trails, hit the cone's mesh collider or the floor and burst into splats and sparks. A lit ash plume glows orange from beneath over a boiling lava lake.",
                15f, 12f, new Vector3(0, 2.6f, 0)), mRock);
            BuildStarForge(StationAt(exhibits, 45f, ThirdRadius, "Star Forge", ref order,
                "Granulation star shader • plasma prominence loops • solar wind • coronal ejections",
                "A miniature star: animated Voronoi granulation with dark intergranular lanes, supergranule waves, sunspots with fibrous penumbrae, faculae and limb darkening. Prominences are tube meshes whose additive shader drains plasma knots down both legs. Solar wind streams off the surface, coronal mass ejections burst out on a timer and two molten planetoids orbit with ribbon trails.",
                12f, 6f, new Vector3(0, 3.3f, 0)), mStone, mMetal);
            BuildJellyfish(StationAt(exhibits, 90f, ThirdRadius, "Abyssal Jellies", ref order,
                "Vertex-pulsing translucent bells • simulated tentacles • marine snow • bubbles",
                "Each jellyfish swims with a fast contraction and slow relaxation: a script drives the stroke, thrust and steering, and feeds the pulse to the bell shader, which squeezes the margin in the vertex shader and sends a light wave from crown to rim. The bell is a premultiplied translucent film with fresnel edges, radial canals and glowing gonads. Tentacles are follow-the-leader chains that trail and coil behind every stroke.",
                6.5f, -4f, new Vector3(0, 2.9f, 0)), mRock);
            BuildSakura(StationAt(exhibits, 135f, ThirdRadius, "Sakura Spirit Tree", ref order,
                "Thousands of mesh-particle blossoms • alpha-cut petal shader • wind • petals that settle",
                "The canopy is thousands of five-petal flower meshes held in place as static mesh particles. Falling petals are cupped quads cut into an egg shape with a tip notch by the shader, lit two-sided with light shining through. They tumble on 3D rotation and noise wind, land with world collision and stay put until they fade, building a carpet under the tree. Spirit motes drift around stone lanterns.",
                11f, 10f, new Vector3(0, 2.3f, 0)), mStone, mWood);
            BuildRiftPortal(StationAt(exhibits, 180f, ThirdRadius, "Rift Portal", ref order,
                "Polar-swirl portal shader • star tunnel • swirling screen distortion • suction particles",
                "The portal twists polar coordinates by 1/r so noise forms spiral arms that wind into a white core, over a tunnel of stars hashed in (log r, angle) space streaming inward. Outside the rim it resamples the scene with a swirling offset, so the world visibly drags around it. Dust and shadowy wisps spiral in on orbital and radial velocity, and sparks race round the stone ring.",
                11f, 6f, new Vector3(0, 2.9f, 0)), mStone);
            BuildOrbitalLaser(StationAt(exhibits, 225f, ThirdRadius, "Orbital Strike", ref order,
                "Scripted strike sequence • lock-on reticle • sky beam • molten-glass melt pool",
                "One clock drives a whole strike: a reticle fades in, tightens and blinks faster as it locks on while energy converges and a hairline guide beam flickers. Then a beam slams down from orbit, swells and holds with a boiling core, throwing sparks, a flash, a shockwave and dust; the ground melts white-hot into a liquid pool that cools through orange to black glass before the next strike.",
                13f, 10f, new Vector3(0, 2.8f, 0)), tube, mMetal);
            BuildAurora(StationAt(exhibits, 270f, ThirdRadius, "Aurora Shrine", ref order,
                "Folding aurora curtain shader • snowfall • frozen pond reflections • ice crystals",
                "Three ribbon meshes fold in the vertex shader with travelling waves; the fragment shader draws drifting vertical rays, a sharp wandering hem and the green-to-magenta colour shift of real aurorae, additively. Snow drifts down on noise, ice crystals refract the scene around a frozen pond that mirrors the whole sky through the realtime probe, and rune stones glow in the cold.",
                13f, -2f, new Vector3(0, 3.4f, 0)), mStone);
            BuildHoloGlobe(StationAt(exhibits, 315f, ThirdRadius, "Holo Globe", ref order,
                "Dot-matrix hologram planet • scanlines and glitch • orbiting satellites with trails",
                "A holographic planet projected from a pedestal: continents are fbm drawn as a dot matrix on a latitude/longitude grid that keeps its spacing towards the poles, with graticule lines, blinking city lights, scanlines, a sweeping scan band and vertex glitch slices. Satellites orbit on tilted rings trailing ribbons, a tactical ring circles the equator and data motes stream up the projector beam.",
                10f, 8f, new Vector3(0, 2.9f, 0)), mMetal, tube);
        }

        // ---------------------------------------------------------------- helpers

        static TrailRenderer AddTrail(GameObject go, Material mat, float time, float width, Color color)
        {
            var tr = go.AddComponent<TrailRenderer>();
            tr.sharedMaterial = mat;
            tr.time = time;
            tr.minVertexDistance = 0.05f;
            tr.widthCurve = Curve(0f, 1f, 1f, 0f);
            tr.widthMultiplier = width;
            tr.startColor = color;
            tr.endColor = new Color(color.r, color.g, color.b, 0f);
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.alignment = LineAlignment.View;
            return tr;
        }

        static void RepeatBurst(ParticleSystem ps, int min, int max, float interval, float firstAt = 0f)
        {
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(firstAt, (short)min, (short)max, 0, interval) });
        }

        static void SizeOverLife(ParticleSystem ps, AnimationCurve c)
        {
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, c);
        }

        static void MeshParticles(ParticleSystem ps, Mesh mesh)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = mesh;
            r.alignment = ParticleSystemRenderSpace.World;
            r.SetActiveVertexStreams(MeshStreams);
        }

        /// <summary>
        /// Tube along paths using parallel-transport frames, so it never twists or collapses whatever
        /// direction the path takes. uv.x runs around the tube, uv.y counts path points (0..n-1).
        /// </summary>
        static Mesh SmoothTube(List<List<Vector3>> paths, float radius, int sides)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            foreach (var path in paths)
            {
                int start = v.Count;
                Vector3 prevT = (path[1] - path[0]).normalized;
                Vector3 normal = Vector3.Cross(prevT, Mathf.Abs(prevT.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
                for (int i = 0; i < path.Count; i++)
                {
                    Vector3 t = i == 0 ? prevT : i == path.Count - 1 ? (path[i] - path[i - 1]).normalized : (path[i + 1] - path[i - 1]).normalized;
                    // Rotate the frame by the minimal rotation that maps the previous tangent to this one.
                    normal = Quaternion.FromToRotation(prevT, t) * normal;
                    normal = Vector3.ProjectOnPlane(normal, t).normalized;
                    Vector3 binormal = Vector3.Cross(t, normal);
                    prevT = t;
                    for (int k = 0; k <= sides; k++)
                    {
                        float a = (float)k / sides * Mathf.PI * 2f;
                        Vector3 dir = normal * Mathf.Cos(a) + binormal * Mathf.Sin(a);
                        v.Add(path[i] + dir * radius); n.Add(dir); uv.Add(new Vector2((float)k / sides, i));
                    }
                }
                int row = sides + 1;
                for (int i = 0; i < path.Count - 1; i++)
                for (int k = 0; k < sides; k++)
                {
                    int a = start + i * row + k, b = a + 1, c = a + row, d = c + 1;
                    tris.AddRange(new[] { a, b, c, b, d, c });
                }
            }
            var m = new Mesh { name = "Tube", indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Cupped petal quad, pivot in the middle, uv (0..1, 0 base .. 1 tip).</summary>
        static Mesh PetalMesh()
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            const int nx = 4, ny = 6;
            for (int j = 0; j <= ny; j++)
            for (int i = 0; i <= nx; i++)
            {
                float u = (float)i / nx, w = (float)j / ny;
                float x = u - 0.5f, y = w - 0.5f;
                v.Add(new Vector3(x * 0.8f, y, 0.22f * x * x * 4f * 0.5f + 0.12f * w * w));
                uv.Add(new Vector2(u, w));
            }
            for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                int a = j * (nx + 1) + i, b = a + 1, c = a + nx + 1, d = c + 1;
                tris.AddRange(new[] { a, c, b, b, c, d });
            }
            var m = new Mesh { name = "Petal" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>Five cupped petals around a centre: one cherry blossom. Each petal has full 0..1 uvs.</summary>
        static Mesh BlossomMesh()
        {
            var petal = PetalMesh();
            var pv = petal.vertices; var puv = petal.uv; var pt = petal.triangles;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int k = 0; k < 5; k++)
            {
                var rot = Quaternion.Euler(0, 0, k * 72f) * Quaternion.Euler(-28f, 0, 0);
                int start = v.Count;
                for (int i = 0; i < pv.Length; i++)
                {
                    Vector3 p = pv[i] + new Vector3(0, 0.5f, 0);       // base at the centre
                    v.Add(rot * (p * 0.5f));
                    uv.Add(puv[i]);
                }
                foreach (int t in pt) tris.Add(start + t);
            }
            var m = new Mesh { name = "Blossom" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>Curved ribbon for the aurora: arc of the given radius/sweep, uv.x along, uv.y up.</summary>
        static Mesh CurtainMesh(float radius, float sweepDeg, float height, int segsX, int segsY)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int j = 0; j <= segsY; j++)
            for (int i = 0; i <= segsX; i++)
            {
                float u = (float)i / segsX, w = (float)j / segsY;
                float a = (u - 0.5f) * sweepDeg * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                // Lean the curtain back a little as it rises.
                v.Add(dir * (radius + w * height * 0.15f) + Vector3.up * (w * height));
                n.Add(-dir);
                uv.Add(new Vector2(u, w));
            }
            for (int j = 0; j < segsY; j++)
            for (int i = 0; i < segsX; i++)
            {
                int a = j * (segsX + 1) + i, b = a + 1, c = a + segsX + 1, d = c + 1;
                tris.AddRange(new[] { a, c, b, b, c, d });
            }
            var m = new Mesh { name = "AuroraCurtain" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tris, 0);
            m.bounds = new Bounds(new Vector3(0, height * 0.5f, radius), new Vector3(radius * 3f, height + 3f, radius * 3f));
            return m;
        }

        // ---------------------------------------------------------------- Volcano

        static void BuildVolcano(Transform st, Material mRock)
        {
            const float H = 3.3f, rim = 1.15f;
            var cone = SaveAsset(MeshGen.Lathe(t => Mathf.Lerp(4.3f, rim, Mathf.Pow(t, 0.62f)), H, 40, 128), MeshDir + "/VolcanoCone.asset");
            var mCone = M("VfxShowcase/VolcanoRock", "VolcanoRock");
            var coneGo = Spawn("Volcano Cone", cone, mCone, st, Vector3.zero, Vector3.one);
            coneGo.AddComponent<MeshCollider>().sharedMesh = cone;

            var mLake = M("VfxShowcase/LiquidSurface", "LavaLake", m =>
            {
                m.SetColor("_ShallowColor", new Color(1f, 0.3f, 0.04f)); m.SetColor("_DeepColor", new Color(0.25f, 0.02f, 0f)); m.SetFloat("_Depth", 0.3f);
                m.SetColor("_Emission", new Color(3.2f, 0.75f, 0.08f)); m.SetColor("_FoamColor", new Color(0.08f, 0.03f, 0.02f));
                m.SetFloat("_Boil", 1f); m.SetFloat("_BoilScale", 2.4f); m.SetFloat("_Swell", 0.4f); m.SetFloat("_Refraction", 0f); m.SetFloat("_Smoothness", 0.4f);
                m.SetFloat("_Rain", 0f); m.SetFloat("_ShoreFoam", 0f);
            });
            NoShadows(Spawn("Lava Lake", s_Disc, mLake, st, new Vector3(0, H - 0.12f, 0), new Vector3(rim * 1.07f, 1f, rim * 1.07f)));

            var rnd = new System.Random(31);
            float R() => (float)rnd.NextDouble();
            for (int i = 0; i < 14; i++)
            {
                float a = R() * Mathf.PI * 2f, rad = 4.4f + R() * 1.4f, s = 0.25f + R() * 0.5f;
                Spawn("Boulder", s_Sphere, mRock, st, new Vector3(Mathf.Cos(a) * rad, s * 0.25f, Mathf.Sin(a) * rad), new Vector3(s * 1.3f, s * 0.8f, s));
            }

            var mBomb = M("VfxShowcase/ParticleGlow", "LavaBomb", m => { m.SetColor("_Color", new Color(3.2f, 1f, 0.15f)); m.SetFloat("_WhiteCore", 1.2f); });
            var mBombTrail = M("VfxShowcase/EnergyTrail", "LavaBombTrail", m => { m.SetColor("_Color", new Color(2.2f, 0.45f, 0.05f)); m.SetFloat("_NoiseAmount", 0.5f); });
            var mSpark = M("VfxShowcase/ParticleGlow", "LavaSpark", m => { m.SetColor("_Color", new Color(3f, 1.3f, 0.3f)); });
            var mSplat = M("VfxShowcase/ParticleGlow", "LavaSplat", m => { m.SetColor("_Color", new Color(2.5f, 0.6f, 0.08f)); m.SetFloat("_CoreSharpness", 3f); m.SetFloat("_Halo", 1.2f); });

            var bombs = PS("Lava Bombs", st, new Vector3(0, H - 0.1f, 0), mBomb);
            {
                var main = bombs.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 3.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 10f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
                main.gravityModifier = 1f;
                main.maxParticles = 120;
                RepeatBurst(bombs, 6, 13, 1.7f);
                Cone(bombs, 24f, 0.6f);
                Trails(bombs, mBombTrail, 1f, 0.6f, 0.7f);
                Collide(bombs, 0f, 1f);
                var col = bombs.collision; col.lifetimeLoss = 1f; col.radiusScale = 0.4f; col.enableDynamicColliders = false;

                var splat = SubPS("Lava Splat", bombs.transform, mSplat);
                {
                    var sm = splat.main; sm.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.7f); sm.startSpeed = 0f; sm.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
                    Burst(splat, 0f, 1);
                    var ssh = splat.shape; ssh.enabled = false;
                    FadeInOut(splat, Color.white, new Color(1f, 0.4f, 0.2f), 0f, 0.2f);
                }
                var splatSparks = SubPS("Splat Sparks", bombs.transform, mSpark);
                {
                    var sm = splatSparks.main; sm.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1f); sm.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f);
                    sm.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f); sm.gravityModifier = 1.2f;
                    Burst(splatSparks, 0f, 12);
                    var ssh = splatSparks.shape; ssh.shapeType = ParticleSystemShapeType.Hemisphere; ssh.radius = 0.1f;
                    Stretch(splatSparks, 0.06f);
                    FadeInOut(splatSparks, Color.white, new Color(1f, 0.3f, 0.1f), 0f, 0.4f);
                }
                var subs = bombs.subEmitters; subs.enabled = true;
                subs.AddSubEmitter(splat, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing);
                subs.AddSubEmitter(splatSparks, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing);
                var bm = bombs.main; bm.playOnAwake = true;
            }

            var fountain = PS("Lava Fountain", st, new Vector3(0, H - 0.1f, 0), mSpark);
            {
                var main = fountain.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 5.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.15f);
                main.gravityModifier = 1f;
                main.maxParticles = 300;
                var em = fountain.emission; em.rateOverTime = 110f;
                Cone(fountain, 12f, 0.5f);
                Stretch(fountain, 0.05f);
                Gradient(fountain, new[] { (0f, new Color(1f, 0.9f, 0.6f)), (0.5f, new Color(1f, 0.5f, 0.15f)), (1f, new Color(0.6f, 0.1f, 0.02f)) }, new[] { (0f, 1f), (0.8f, 1f), (1f, 0f) });
            }

            var mAsh = M("VfxShowcase/ParticleSmoke", "AshPlume", m =>
            {
                m.SetColor("_Color", new Color(0.12f, 0.1f, 0.1f, 0.95f)); m.SetColor("_GlowColor", new Color(2.4f, 0.55f, 0.08f)); m.SetFloat("_GlowAgeFade", 0.4f);
                m.SetFloat("_Density", 1.6f); m.SetFloat("_NoiseScale", 1.8f); m.SetFloat("_Erosion", 0.45f); m.SetFloat("_SoftDistance", 1.2f);
            });
            var ash = PS("Ash Plume", st, new Vector3(0, H + 0.2f, 0), mAsh);
            {
                var main = ash.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 1.8f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.maxParticles = 120;
                main.prewarm = true;
                var em = ash.emission; em.rateOverTime = 9f;
                Cone(ash, 10f, 0.7f);
                Drag(ash, 0.25f);
                Velocity(ash, new Vector3(0.35f, 0f, 0f));
                SizeOverLife(ash, Curve(0f, 1f, 1f, 4f));
                var rol = ash.rotationOverLifetime; rol.enabled = true; rol.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
                var noise = ash.noise; noise.enabled = true; noise.strength = 0.4f; noise.frequency = 0.25f;
                FadeInOut(ash, Color.white, Color.white, 0.08f, 0.6f, 0.95f);
                ash.GetComponent<ParticleSystemRenderer>().maxParticleSize = 3f;
            }

            var embers = PS("Volcano Embers", st, new Vector3(0, H, 0), mSpark);
            {
                var main = embers.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
                main.prewarm = true;
                var em = embers.emission; em.rateOverTime = 45f;
                Cone(embers, 30f, 0.9f);
                Velocity(embers, new Vector3(0.3f, 0.6f, 0f));
                var noise = embers.noise; noise.enabled = true; noise.strength = 0.8f; noise.frequency = 0.6f;
                FadeInOut(embers, Color.white, new Color(1f, 0.3f, 0.1f), 0.05f, 0.6f);
            }
            AddPointLight(st, new Vector3(0, H + 0.8f, 0), new Color(1f, 0.45f, 0.12f), 16f, 7f, flicker: true);
        }

        // ---------------------------------------------------------------- Star forge

        static void BuildStarForge(Transform st, Material mStone, Material mMetal)
        {
            const float Y = 3.3f, SunR = 1.3f;
            Spawn("Forge Plinth", s_Plinth, mStone, st, Vector3.zero, new Vector3(1.6f, 0.4f, 1.6f));
            var mCircle = M("VfxShowcase/MagicCircle", "ForgeCircle", m =>
            {
                m.SetColor("_Color", new Color(2.6f, 1.1f, 0.25f)); m.SetColor("_AccentColor", new Color(3f, 2f, 0.6f)); m.SetFloat("_StarPoints", 8f); m.SetFloat("_RotateSpeed", 0.08f); m.SetFloat("_Intensity", 0.7f);
            });
            var circle = Spawn("Forge Circle", s_Quad, mCircle, st, new Vector3(0, 0.02f, 0), Vector3.one * 7f);
            circle.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            NoShadows(circle);
            // Three cradle arms leaning in towards the star.
            var mTip = Emissive(new Color(3f, 1.4f, 0.4f), "ForgeTip");
            for (int i = 0; i < 3; i++)
            {
                float a = i / 3f * 360f + 30f;
                var arm = new GameObject("Cradle Arm").transform;
                arm.SetParent(st, false);
                arm.localRotation = Quaternion.Euler(0, a, 0);
                var pole = Spawn("Arm", s_Cylinder, mMetal, arm, new Vector3(0, 1.45f, 1.9f), new Vector3(0.14f, 2.9f, 0.14f));
                pole.transform.localRotation = Quaternion.Euler(-14f, 0, 0);
                Spawn("Arm Tip", s_Gem, mTip, arm, new Vector3(0, 2.95f, 1.55f), new Vector3(0.18f, 0.35f, 0.18f)).transform.localRotation = Quaternion.Euler(-40f, 0, 0);
            }

            var mStar = M("VfxShowcase/StarSurface", "StarSurface", m =>
            {
                m.SetColor("_HotColor", new Color(2.6f, 1.6f, 0.6f)); m.SetColor("_CoolColor", new Color(1.3f, 0.36f, 0.06f)); m.SetColor("_RimColor", new Color(2f, 0.9f, 0.25f));
            });
            var sun = Spawn("Star", s_Sphere, mStar, st, new Vector3(0, Y, 0), Vector3.one * SunR * 2f);
            NoShadows(sun);

            // Prominence loops (one tube mesh, several arcs).
            const int Pts = 49;
            var paths = new List<List<Vector3>>();
            var rnd = new System.Random(8);
            float R() => (float)rnd.NextDouble();
            for (int k = 0; k < 6; k++)
            {
                Vector3 n = Random3(R).normalized;
                Vector3 t1 = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                t1 = Quaternion.AngleAxis(R() * 360f, n) * t1;
                float sep = Mathf.Lerp(0.25f, 0.5f, R());
                float h = Mathf.Lerp(0.5f, 1.2f, R());
                Vector3 f1 = n * Mathf.Cos(sep) + t1 * Mathf.Sin(sep);
                Vector3 f2 = n * Mathf.Cos(sep) - t1 * Mathf.Sin(sep);
                Vector3 bulge = Vector3.Cross(n, t1) * Mathf.Lerp(-0.25f, 0.25f, R());
                var path = new List<Vector3>();
                for (int i = 0; i < Pts; i++)
                {
                    float u = (float)i / (Pts - 1);
                    Vector3 dir = Vector3.Slerp(f1, f2, u).normalized + bulge * Mathf.Sin(u * Mathf.PI);
                    path.Add(dir.normalized * (SunR * 0.97f + h * Mathf.Sin(u * Mathf.PI)));
                }
                paths.Add(path);
            }
            var loops = SaveAsset(SmoothTube(paths, 0.09f, 10), MeshDir + "/Prominences.asset");
            var mArc = M("VfxShowcase/PlasmaArc", "Prominence", m => { m.SetFloat("_Segments", Pts - 1); });
            var promRoot = new GameObject("Prominences").transform;
            promRoot.SetParent(st, false);
            promRoot.localPosition = new Vector3(0, Y, 0);
            AddSpinner(promRoot.gameObject, new Vector3(0, 6f, 0), 0f);
            NoShadows(Spawn("Prominence Loops", loops, mArc, promRoot, Vector3.zero, Vector3.one));
            var wide = SaveAsset(SmoothTube(paths.GetRange(0, 3), 0.2f, 10), MeshDir + "/ProminenceGlow.asset");
            var mArcGlow = M("VfxShowcase/PlasmaArc", "ProminenceGlow", m =>
            {
                m.SetFloat("_Segments", Pts - 1); m.SetColor("_Color", new Color(1.4f, 0.35f, 0.06f)); m.SetColor("_CoreColor", new Color(0, 0, 0)); m.SetFloat("_FacingPower", 2.5f);
            });
            NoShadows(Spawn("Prominence Glow", wide, mArcGlow, promRoot, Vector3.zero, Vector3.one));

            var mCorona = M("VfxShowcase/ParticleGlow", "Corona", m =>
            {
                m.SetColor("_Color", new Color(0.45f, 0.17f, 0.04f)); m.SetFloat("_CoreSharpness", 2.2f); m.SetFloat("_CoreBoost", 0f); m.SetFloat("_Halo", 1.1f);
                m.SetFloat("_HaloFalloff", 2.6f); m.SetFloat("_WhiteCore", 0f); m.SetFloat("_SoftDistance", 0.01f);
            });
            var corona = PS("Corona", st, new Vector3(0, Y, 0), mCorona);
            {
                var main = corona.main;
                main.startLifetime = 3f; main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(6.5f, 8f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.maxParticles = 6; main.prewarm = true;
                var em = corona.emission; em.rateOverTime = 1.6f;
                var sh = corona.shape; sh.enabled = false;
                FadeInOut(corona, Color.white, Color.white, 0.3f, 0.7f, 0.7f);
                corona.GetComponent<ParticleSystemRenderer>().maxParticleSize = 3f;
            }

            var mWind = M("VfxShowcase/ParticleGlow", "SolarWind", m => { m.SetColor("_Color", new Color(3f, 1.6f, 0.45f)); });
            var wind = PS("Solar Wind", st, new Vector3(0, Y, 0), mWind);
            {
                var main = wind.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
                main.maxParticles = 500; main.prewarm = true;
                var em = wind.emission; em.rateOverTime = 120f;
                var sh = wind.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = SunR * 1.02f; sh.radiusThickness = 0f;
                Stretch(wind, 0.15f);
                FadeInOut(wind, Color.white, new Color(1f, 0.4f, 0.1f), 0.05f, 0.4f);
            }

            var mCme = M("VfxShowcase/ParticleGlow", "CoronalEjection", m => { m.SetColor("_Color", new Color(3.2f, 1.2f, 0.25f)); m.SetFloat("_WhiteCore", 0.8f); });
            var mCmeTrail = M("VfxShowcase/EnergyTrail", "CoronalTrail", m => { m.SetColor("_Color", new Color(2.4f, 0.8f, 0.15f)); m.SetFloat("_NoiseAmount", 0.4f); });
            var cmeRoot = new GameObject("Ejection Pivot").transform;
            cmeRoot.SetParent(st, false);
            cmeRoot.localPosition = new Vector3(0, Y, 0);
            AddSpinner(cmeRoot.gameObject, new Vector3(13f, 47f, 0), 0f);
            var cme = PS("Coronal Ejection", cmeRoot, new Vector3(0, SunR, 0), mCme);
            {
                var main = cme.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
                main.maxParticles = 200;
                RepeatBurst(cme, 30, 50, 2.6f, 0.5f);
                Cone(cme, 28f, 0.15f);
                var sh = cme.shape; sh.rotation = new Vector3(-90f, 0, 0);
                Drag(cme, 0.9f);
                Trails(cme, mCmeTrail, 0.6f, 0.35f, 0.8f);
                FadeInOut(cme, Color.white, new Color(1f, 0.3f, 0.05f), 0f, 0.5f);
            }

            // Two molten planetoids on tilted orbits with ribbon trails.
            var mPlanet = M("VfxShowcase/StarSurface", "MoltenPlanet", m =>
            {
                m.SetColor("_HotColor", new Color(2.6f, 0.9f, 0.2f)); m.SetColor("_CoolColor", new Color(0.12f, 0.04f, 0.03f)); m.SetColor("_SpotColor", new Color(0.02f, 0.01f, 0.01f));
                m.SetColor("_RimColor", new Color(0.8f, 0.25f, 0.05f)); m.SetFloat("_GranuleScale", 4f); m.SetFloat("_BoilSpeed", 0.3f); m.SetFloat("_SpotAmount", 0.9f);
            });
            var mPlanetTrail = M("VfxShowcase/EnergyTrail", "PlanetTrail", m => { m.SetColor("_Color", new Color(1.8f, 0.6f, 0.15f)); m.SetFloat("_NoiseAmount", 0.2f); });
            for (int i = 0; i < 2; i++)
            {
                var orbit = new GameObject("Orbit " + (i + 1)).transform;
                orbit.SetParent(st, false);
                orbit.localPosition = new Vector3(0, Y, 0);
                orbit.localRotation = Quaternion.Euler(i == 0 ? 18f : -24f, i * 70f, i == 0 ? 6f : -10f);
                var spinPivot = new GameObject("Spin").transform;
                spinPivot.SetParent(orbit, false);
                AddSpinner(spinPivot.gameObject, new Vector3(0, i == 0 ? 40f : -28f, 0), 0f);
                var p = Spawn("Planetoid", s_Sphere, mPlanet, spinPivot, new Vector3(i == 0 ? 2.4f : 3f, 0, 0), Vector3.one * (i == 0 ? 0.28f : 0.38f));
                NoShadows(p);
                AddTrail(p, mPlanetTrail, 1.6f, i == 0 ? 0.18f : 0.24f, Color.white);
            }
            AddPointLight(st, new Vector3(0, Y, 0), new Color(1f, 0.62f, 0.25f), 18f, 9f);
        }

        static Vector3 Random3(System.Func<float> R) => new Vector3(R() * 2f - 1f, R() * 2f - 1f, R() * 2f - 1f) + new Vector3(0, 0.0001f, 0);

        // ---------------------------------------------------------------- Abyssal jellies

        static void BuildJellyfish(Transform st, Material mRock)
        {
            var mFloor = M("VfxShowcase/MagicCircle", "AbyssCircle", m =>
            {
                m.SetColor("_Color", new Color(0.15f, 0.6f, 1.4f)); m.SetColor("_AccentColor", new Color(0.6f, 0.3f, 1.6f)); m.SetFloat("_RotateSpeed", 0.04f); m.SetFloat("_Intensity", 0.45f); m.SetFloat("_StarPoints", 5f);
            });
            var circle = Spawn("Abyss Circle", s_Quad, mFloor, st, new Vector3(0, 0.02f, 0), Vector3.one * 7.5f);
            circle.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            NoShadows(circle);
            var rnd = new System.Random(77);
            float R() => (float)rnd.NextDouble();
            for (int i = 0; i < 9; i++)
            {
                float a = R() * Mathf.PI * 2f, rad = 3.6f + R() * 0.9f, s = 0.3f + R() * 0.6f;
                Spawn("Seabed Rock", s_Sphere, mRock, st, new Vector3(Mathf.Cos(a) * rad, s * 0.2f, Mathf.Sin(a) * rad), new Vector3(s * 1.2f, s * 0.9f, s));
            }

            var bell = SaveAsset(MeshGen.Lathe(t => 0.42f * Mathf.Sqrt(Mathf.Max(0f, 1f - t * t)) * (1f + 0.14f * (1f - t) * (1f - t)) + 0.0f, 0.45f, 18, 56), MeshDir + "/JellyBell.asset");
            var mJellyA = M("VfxShowcase/Jellyfish", "JellyViolet");
            var mJellyB = M("VfxShowcase/Jellyfish", "JellyAmber", m =>
            {
                m.SetColor("_BellColor", new Color(1.1f, 0.45f, 0.35f)); m.SetColor("_RimGlow", new Color(2.6f, 0.9f, 0.4f)); m.SetColor("_OrganColor", new Color(2.8f, 1.6f, 0.4f));
            });
            var mTentA = M("VfxShowcase/EnergyTrail", "JellyTentacleViolet", m => { m.SetColor("_Color", new Color(0.7f, 0.5f, 2.2f)); m.SetFloat("_NoiseAmount", 0.5f); m.SetFloat("_HeadFade", 0.001f); });
            var mTentB = M("VfxShowcase/EnergyTrail", "JellyTentacleAmber", m => { m.SetColor("_Color", new Color(2.2f, 0.8f, 0.4f)); m.SetFloat("_NoiseAmount", 0.5f); m.SetFloat("_HeadFade", 0.001f); });

            var swarm = st.gameObject.AddComponent<VfxShowcase.VfxJellyfish>();
            var list = new List<VfxShowcase.VfxJellyfish.Jelly>();
            for (int i = 0; i < 7; i++)
            {
                bool amber = i % 3 == 2;
                float a = i / 7f * Mathf.PI * 2f + R() * 0.4f, rad = 0.6f + R() * 2f;
                float s = Mathf.Lerp(0.8f, 1.5f, R());
                var b = Spawn("Jelly Bell", bell, amber ? mJellyB : mJellyA, st, new Vector3(Mathf.Cos(a) * rad, 1.6f + R() * 2.4f, Mathf.Sin(a) * rad), Vector3.one * s);
                NoShadows(b);
                b.transform.localRotation = Quaternion.Euler((R() - 0.5f) * 30f, R() * 360f, (R() - 0.5f) * 30f);
                var tents = new LineRenderer[7];
                for (int k = 0; k < tents.Length; k++)
                {
                    var lr = new GameObject("Tentacle").AddComponent<LineRenderer>();
                    lr.transform.SetParent(st, false);
                    lr.sharedMaterial = amber ? mTentB : mTentA;
                    lr.textureMode = LineTextureMode.Stretch;
                    lr.alignment = LineAlignment.View;
                    lr.shadowCastingMode = ShadowCastingMode.Off;
                    lr.receiveShadows = false;
                    bool oral = k == tents.Length - 1;   // one thicker frilly oral arm
                    lr.widthCurve = oral ? Curve(0f, 1f, 0.6f, 0.7f, 1f, 0.05f) : Curve(0f, 1f, 1f, 0.1f);
                    lr.widthMultiplier = (oral ? 0.11f : 0.035f) * s;
                    lr.startColor = new Color(1f, 1f, 1f, 0.9f);
                    lr.endColor = new Color(1f, 1f, 1f, 0.1f);
                    lr.positionCount = 2;
                    tents[k] = lr;
                }
                list.Add(new VfxShowcase.VfxJellyfish.Jelly
                {
                    bell = b.transform, bellRenderer = b.GetComponent<Renderer>(), tentacles = tents,
                    period = Mathf.Lerp(1.8f, 2.8f, R()), phase = R(), strokeSpeed = Mathf.Lerp(0.7f, 1.1f, R()),
                    tentacleLength = Mathf.Lerp(1.2f, 2.2f, R()) * s, rimRadius = 0.42f * s,
                });
            }
            swarm.jellies = list.ToArray();
            swarm.heightRange = new Vector2(1.3f, 3.6f);
            swarm.roamRadius = 2.8f;

            var mSnow = M("VfxShowcase/ParticleGlow", "MarineSnow", m => { m.SetColor("_Color", new Color(0.6f, 0.9f, 1.4f)); m.SetFloat("_Twinkle", 0.5f); m.SetFloat("_WhiteCore", 0.3f); });
            var snow = PS("Marine Snow", st, new Vector3(0, 6f, 0), mSnow);
            {
                var main = snow.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 14f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
                main.maxParticles = 600; main.prewarm = true;
                var em = snow.emission; em.rateOverTime = 45f;
                var sh = snow.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(8f, 0.5f, 8f);
                Velocity(snow, new Vector3(0, -0.45f, 0));
                var noise = snow.noise; noise.enabled = true; noise.strength = 0.25f; noise.frequency = 0.4f;
                FadeInOut(snow, Color.white, Color.white, 0.1f, 0.85f);
            }

            var mBubble = M("VfxShowcase/Bubble", "AbyssBubble", m => { m.SetColor("_Tint", new Color(0.6f, 0.85f, 1.2f)); });
            var bubbles = PS("Vent Bubbles", st, new Vector3(-2.2f, 0.1f, 1.2f), mBubble);
            {
                var main = bubbles.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 4f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 1.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
                main.maxParticles = 200;
                var em = bubbles.emission; em.rateOverTime = 14f;
                Cone(bubbles, 6f, 0.15f);
                var noise = bubbles.noise; noise.enabled = true; noise.strength = 0.3f; noise.frequency = 1.2f;
                FadeInOut(bubbles, Color.white, Color.white, 0.05f, 0.85f);
                MeshParticles(bubbles, s_Sphere);
            }
            AddPointLight(st, new Vector3(0, 2.6f, 0), new Color(0.4f, 0.45f, 1f), 9f, 2.2f);
            AddPointLight(st, new Vector3(1.4f, 1.2f, -0.6f), new Color(1f, 0.5f, 0.3f), 5f, 1.2f);
        }

        // ---------------------------------------------------------------- Sakura spirit tree

        static void BuildSakura(Transform st, Material mStone, Material mWood)
        {
            var mBark = SaveAsset(LitMat(new Color(0.11f, 0.07f, 0.06f), 0f, 0.25f), MatDir + "/SakuraBark.mat");
            // Trunk and branches as tubes along hand-placed curves.
            List<Vector3> Curve3(params Vector3[] p)
            {
                var l = new List<Vector3>();
                for (int i = 0; i < p.Length - 1; i++)
                    for (int s = 0; s < 6; s++)
                    {
                        float u = s / 6f;
                        Vector3 a = p[Mathf.Max(i - 1, 0)], b = p[i], c = p[i + 1], d = p[Mathf.Min(i + 2, p.Length - 1)];
                        l.Add(0.5f * ((2f * b) + (-a + c) * u + (2f * a - 5f * b + 4f * c - d) * u * u + (-a + 3f * b - 3f * c + d) * u * u * u));
                    }
                l.Add(p[p.Length - 1]);
                return l;
            }
            var trunk = new List<List<Vector3>> { Curve3(new Vector3(0, -0.1f, 0), new Vector3(0.1f, 1f, 0.05f), new Vector3(-0.1f, 1.8f, 0.1f), new Vector3(0.15f, 2.4f, 0f)) };
            var bigBranches = new List<List<Vector3>>
            {
                Curve3(new Vector3(0.1f, 1.9f, 0.05f), new Vector3(0.9f, 2.4f, 0.3f), new Vector3(1.7f, 2.8f, 0.5f)),
                Curve3(new Vector3(-0.05f, 1.7f, 0.1f), new Vector3(-0.9f, 2.3f, -0.2f), new Vector3(-1.8f, 2.6f, -0.5f)),
                Curve3(new Vector3(0.15f, 2.3f, 0f), new Vector3(0.2f, 3.0f, -0.6f), new Vector3(0.4f, 3.5f, -1.2f)),
                Curve3(new Vector3(0.1f, 2.3f, 0.05f), new Vector3(-0.3f, 3.0f, 0.7f), new Vector3(-0.6f, 3.4f, 1.3f)),
            };
            var twigs = new List<List<Vector3>>
            {
                Curve3(new Vector3(1.2f, 2.6f, 0.4f), new Vector3(1.6f, 3.2f, 0.9f), new Vector3(1.9f, 3.5f, 1.1f)),
                Curve3(new Vector3(-1.3f, 2.45f, -0.35f), new Vector3(-1.7f, 3.1f, 0.2f), new Vector3(-1.9f, 3.4f, 0.4f)),
                Curve3(new Vector3(0.3f, 3.2f, -0.9f), new Vector3(1.1f, 3.6f, -1.3f), new Vector3(1.4f, 3.8f, -1.5f)),
                Curve3(new Vector3(-0.4f, 3.2f, 1.0f), new Vector3(-1.1f, 3.7f, 0.9f), new Vector3(-1.5f, 3.9f, 0.8f)),
                Curve3(new Vector3(1.5f, 2.7f, 0.45f), new Vector3(2.2f, 2.6f, 0.1f), new Vector3(2.6f, 2.8f, -0.2f)),
            };
            Spawn("Trunk", SaveAsset(SmoothTube(trunk, 0.24f, 14), MeshDir + "/SakuraTrunk.asset"), mBark, st, Vector3.zero, Vector3.one);
            Spawn("Branches", SaveAsset(SmoothTube(bigBranches, 0.1f, 10), MeshDir + "/SakuraBranches.asset"), mBark, st, Vector3.zero, Vector3.one);
            Spawn("Twigs", SaveAsset(SmoothTube(twigs, 0.05f, 8), MeshDir + "/SakuraTwigs.asset"), mBark, st, Vector3.zero, Vector3.one);

            var petalMesh = SaveAsset(PetalMesh(), MeshDir + "/Petal.asset");
            var blossomMesh = SaveAsset(BlossomMesh(), MeshDir + "/Blossom.asset");
            var mPetal = M("VfxShowcase/Petal", "SakuraPetal");

            // Canopy clumps: static blossom mesh particles in shells.
            var clumps = new[]
            {
                (new Vector3(1.7f, 3.0f, 0.6f), 1.15f), (new Vector3(-1.8f, 2.85f, -0.3f), 1.1f), (new Vector3(0.5f, 3.75f, -1.2f), 1.15f),
                (new Vector3(-0.6f, 3.7f, 1.2f), 1.1f), (new Vector3(0.1f, 3.4f, 0.1f), 1.2f), (new Vector3(2.4f, 2.9f, -0.2f), 0.8f),
                (new Vector3(-1.6f, 3.5f, 0.5f), 0.85f), (new Vector3(1.4f, 3.8f, 0.9f), 0.8f),
            };
            for (int c = 0; c < clumps.Length; c++)
            {
                var clump = PS("Blossom Clump", st, clumps[c].Item1, mPetal);
                var main = clump.main;
                main.loop = true; main.duration = 1f;
                main.startLifetime = 100000f; main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.34f);
                main.startRotation3D = true;
                main.startRotationX = new ParticleSystem.MinMaxCurve(0f, 6.28f); main.startRotationY = new ParticleSystem.MinMaxCurve(0f, 6.28f); main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f), new Color(1f, 0.82f, 0.9f));
                main.maxParticles = 420; main.prewarm = true;
                Burst(clump, 0f, 420);
                var sh = clump.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = clumps[c].Item2; sh.radiusThickness = 0.45f; sh.scale = new Vector3(1f, 0.7f, 1f);
                MeshParticles(clump, blossomMesh);
                var r = clump.GetComponent<ParticleSystemRenderer>(); r.shadowCastingMode = ShadowCastingMode.On; r.receiveShadows = true;
            }

            // Falling petals that tumble, land and stay until they fade.
            var falling = PS("Falling Petals", st, new Vector3(0, 3.3f, 0), mPetal);
            {
                var main = falling.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 14f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.12f);
                main.startRotation3D = true;
                main.startRotationX = new ParticleSystem.MinMaxCurve(0f, 6.28f); main.startRotationY = new ParticleSystem.MinMaxCurve(0f, 6.28f); main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                main.gravityModifier = 0.025f;
                main.maxParticles = 500; main.prewarm = true;
                var em = falling.emission; em.rateOverTime = 32f;
                var sh = falling.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 2.2f; sh.scale = new Vector3(1.3f, 0.5f, 1f);
                Velocity(falling, new Vector3(0.22f, -0.12f, 0.05f));
                var noise = falling.noise; noise.enabled = true; noise.strength = 0.45f; noise.frequency = 0.35f; noise.scrollSpeed = 0.15f; noise.octaveCount = 2;
                var rol = falling.rotationOverLifetime; rol.enabled = true; rol.separateAxes = true;
                rol.x = new ParticleSystem.MinMaxCurve(-3f, 3f); rol.y = new ParticleSystem.MinMaxCurve(-2f, 2f); rol.z = new ParticleSystem.MinMaxCurve(-3f, 3f);
                Collide(falling, 0f, 1f);
                var col = falling.collision; col.lifetimeLoss = 0f; col.radiusScale = 0.2f; col.quality = ParticleSystemCollisionQuality.Medium;
                FadeInOut(falling, Color.white, new Color(1f, 0.85f, 0.9f), 0.04f, 0.85f);
                MeshParticles(falling, petalMesh);
            }

            // Carpet of fallen petals.
            var carpet = PS("Petal Carpet", st, new Vector3(0, 0.03f, 0), mPetal);
            {
                var main = carpet.main;
                main.loop = true; main.duration = 1f;
                main.startLifetime = 100000f; main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.12f);
                main.startRotation3D = true;
                main.startRotationX = new ParticleSystem.MinMaxCurve(1.45f, 1.7f); main.startRotationY = new ParticleSystem.MinMaxCurve(0f, 6.28f); main.startRotationZ = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.95f, 0.9f, 0.92f), new Color(0.9f, 0.7f, 0.8f));
                main.maxParticles = 1400; main.prewarm = true;
                Burst(carpet, 0f, 1400);
                var sh = carpet.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 3.4f; sh.rotation = new Vector3(-90f, 0, 0);
                MeshParticles(carpet, petalMesh);
            }

            // Stone lanterns.
            var mLanternGlow = Emissive(new Color(3f, 1.6f, 0.8f), "LanternGlow");
            for (int i = 0; i < 2; i++)
            {
                var p = new Vector3(i == 0 ? 2.9f : -2.7f, 0, i == 0 ? 1.4f : 1.7f);
                Spawn("Lantern Base", s_Cylinder, mStone, st, p + new Vector3(0, 0.35f, 0), new Vector3(0.35f, 0.7f, 0.35f));
                Spawn("Lantern Light", s_Cube, mLanternGlow, st, p + new Vector3(0, 0.88f, 0), new Vector3(0.32f, 0.3f, 0.32f));
                Spawn("Lantern Roof", s_Cylinder, mStone, st, p + new Vector3(0, 1.1f, 0), new Vector3(0.7f, 0.12f, 0.7f));
                AddPointLight(st, p + new Vector3(0, 0.9f, 0), new Color(1f, 0.65f, 0.35f), 4.5f, 2f, flicker: true);
            }

            var mMote = M("VfxShowcase/ParticleGlow", "SakuraMote", m => { m.SetColor("_Color", new Color(2.6f, 1.3f, 1.8f)); m.SetFloat("_Twinkle", 0.8f); m.SetFloat("_Flare", 0.6f); });
            var motes = PS("Spirit Motes", st, new Vector3(0, 1.6f, 0), mMote);
            {
                var main = motes.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
                main.prewarm = true;
                var em = motes.emission; em.rateOverTime = 9f;
                var sh = motes.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 3.2f; sh.scale = new Vector3(1f, 0.5f, 1f);
                var noise = motes.noise; noise.enabled = true; noise.strength = 0.4f; noise.frequency = 0.3f;
                FadeInOut(motes, Color.white, Color.white, 0.15f, 0.8f);
            }
            AddPointLight(st, new Vector3(0, 2.2f, 0.6f), new Color(1f, 0.6f, 0.75f), 7f, 2.2f);
        }

        // ---------------------------------------------------------------- Rift portal

        static void BuildRiftPortal(Transform st, Material mStone)
        {
            const float Y = 2.9f, RingR = 2.4f;
            var ringMesh = SaveAsset(MeshGen.Torus(1f, 0.085f, 128, 16), MeshDir + "/PortalRing.asset");
            var portal = new GameObject("Portal").transform;
            portal.SetParent(st, false);
            portal.localPosition = new Vector3(0, Y, 0);

            var ring = Spawn("Portal Ring", ringMesh, mStone, portal, Vector3.zero, Vector3.one * RingR);
            var mRune = Emissive(new Color(1.6f, 0.6f, 3.4f), "PortalRune");
            var runeOrbit = new GameObject("Rune Orbit").transform;
            runeOrbit.SetParent(portal, false);
            AddSpinner(runeOrbit.gameObject, new Vector3(0, 0, 14f), 0f);
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f;
                var g = Spawn("Rune Stone", s_Gem, mRune, runeOrbit, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * (RingR + 0.45f), new Vector3(0.14f, 0.32f, 0.14f));
                g.transform.localRotation = Quaternion.Euler(0, 0, a * Mathf.Rad2Deg - 90f);
            }
            // Two stone feet the ring rests on.
            for (int s = -1; s <= 1; s += 2)
                Spawn("Ring Foot", s_Cube, mStone, st, new Vector3(s * 1.2f, 0.3f, 0), new Vector3(0.6f, 0.6f, 0.7f)).transform.localRotation = Quaternion.Euler(0, 0, s * 20f);

            var mPortal = M("VfxShowcase/VortexPortal", "RiftPortal");
            NoShadows(Spawn("Portal Surface", s_Quad, mPortal, portal, Vector3.zero, Vector3.one * (RingR * 2f / 0.72f)));

            var mCircle = M("VfxShowcase/MagicCircle", "RiftCircle", m =>
            {
                m.SetColor("_Color", new Color(1.1f, 0.35f, 2.6f)); m.SetColor("_AccentColor", new Color(0.4f, 1.4f, 2.6f)); m.SetFloat("_RotateSpeed", -0.15f); m.SetFloat("_Intensity", 0.6f);
            });
            var circle = Spawn("Rift Circle", s_Quad, mCircle, st, new Vector3(0, 0.02f, 0.6f), Vector3.one * 6.5f);
            circle.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            NoShadows(circle);

            var mDust = M("VfxShowcase/ParticleGlow", "RiftDust", m => { m.SetColor("_Color", new Color(1.4f, 0.6f, 3f)); m.SetFloat("_WhiteCore", 0.5f); });
            var suck = PS("Suction Dust", portal, Vector3.zero, mDust);
            {
                var main = suck.main;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
                main.maxParticles = 700; main.prewarm = true;
                var em = suck.emission; em.rateOverTime = 220f;
                var sh = suck.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 5.5f; sh.radiusThickness = 0.4f; sh.scale = new Vector3(1f, 1f, 0.5f);
                var vol = suck.velocityOverLifetime; vol.space = ParticleSystemSimulationSpace.Local;
                vol.x = new ParticleSystem.MinMaxCurve(0f); vol.y = new ParticleSystem.MinMaxCurve(0f); vol.z = new ParticleSystem.MinMaxCurve(0f);
                vol.orbitalX = new ParticleSystem.MinMaxCurve(0f); vol.orbitalY = new ParticleSystem.MinMaxCurve(0f); vol.orbitalZ = new ParticleSystem.MinMaxCurve(1.6f);
                vol.radial = new ParticleSystem.MinMaxCurve(-2.4f);
                vol.enabled = true;
                Stretch(suck, 0.12f);
                FadeInOut(suck, new Color(0.6f, 0.8f, 1f), Color.white, 0.2f, 0.8f);
            }
            var mWisp = M("VfxShowcase/ParticleSmoke", "RiftWisp", m =>
            {
                m.SetColor("_Color", new Color(0.08f, 0.03f, 0.14f, 0.8f)); m.SetColor("_GlowColor", new Color(0.6f, 0.15f, 1.4f)); m.SetFloat("_GlowAgeFade", 1f); m.SetFloat("_Emission", 0.2f);
            });
            var wisps = PS("Void Wisps", portal, Vector3.zero, mWisp);
            {
                var main = wisps.main;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 4f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.maxParticles = 60; main.prewarm = true;
                var em = wisps.emission; em.rateOverTime = 12f;
                var sh = wisps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 4.2f; sh.radiusThickness = 0.3f;
                var vol = wisps.velocityOverLifetime; vol.space = ParticleSystemSimulationSpace.Local;
                vol.x = new ParticleSystem.MinMaxCurve(0f); vol.y = new ParticleSystem.MinMaxCurve(0f); vol.z = new ParticleSystem.MinMaxCurve(0f);
                vol.orbitalX = new ParticleSystem.MinMaxCurve(0f); vol.orbitalY = new ParticleSystem.MinMaxCurve(0f); vol.orbitalZ = new ParticleSystem.MinMaxCurve(1.1f);
                vol.radial = new ParticleSystem.MinMaxCurve(-1.1f);
                vol.enabled = true;
                SizeOverLife(wisps, Curve(0f, 1f, 1f, 0.3f));
                var rol = wisps.rotationOverLifetime; rol.enabled = true; rol.z = new ParticleSystem.MinMaxCurve(1f, 2f);
                FadeInOut(wisps, Color.white, Color.white, 0.2f, 0.7f, 0.8f);
                wisps.GetComponent<ParticleSystemRenderer>().maxParticleSize = 2f;
            }
            var mRimSpark = M("VfxShowcase/ParticleGlow", "RiftRimSpark", m => { m.SetColor("_Color", new Color(2.4f, 1.6f, 4f)); m.SetFloat("_WhiteCore", 1.2f); });
            var rimSparks = PS("Rim Sparks", portal, Vector3.zero, mRimSpark);
            {
                var main = rimSparks.main;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
                main.maxParticles = 300;
                var em = rimSparks.emission; em.rateOverTime = 160f;
                var sh = rimSparks.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = RingR * 0.98f; sh.radiusThickness = 0f;
                var vol = rimSparks.velocityOverLifetime; vol.space = ParticleSystemSimulationSpace.Local;
                vol.x = new ParticleSystem.MinMaxCurve(0f); vol.y = new ParticleSystem.MinMaxCurve(0f); vol.z = new ParticleSystem.MinMaxCurve(0f);
                vol.orbitalX = new ParticleSystem.MinMaxCurve(0f); vol.orbitalY = new ParticleSystem.MinMaxCurve(0f); vol.orbitalZ = new ParticleSystem.MinMaxCurve(5f);
                vol.enabled = true;
                Stretch(rimSparks, 0.06f);
                FadeInOut(rimSparks, Color.white, new Color(0.6f, 0.5f, 1f), 0f, 0.4f);
            }
            AddPointLight(portal, new Vector3(0, 0, 0.8f), new Color(0.65f, 0.35f, 1f), 12f, 5f, flicker: true);
        }

        // ---------------------------------------------------------------- Orbital strike

        static void BuildOrbitalLaser(Transform st, Mesh tube, Material mMetal)
        {
            const float BeamH = 60f;
            var mReticle = M("VfxShowcase/MagicCircle", "StrikeReticle", m =>
            {
                m.SetColor("_Color", new Color(3f, 0.35f, 0.2f)); m.SetColor("_AccentColor", new Color(3.5f, 1.6f, 0.5f)); m.SetFloat("_StarPoints", 4f); m.SetFloat("_RuneCount", 12f);
                m.SetFloat("_RotateSpeed", 0.6f); m.SetFloat("_Intensity", 1f); m.SetFloat("_LineWidth", 0.008f);
            });
            var reticle = Spawn("Lock-on Reticle", s_Quad, mReticle, st, new Vector3(0, 0.04f, 0), Vector3.one * 5f);
            reticle.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            NoShadows(reticle);

            var mMelt = M("VfxShowcase/LiquidSurface", "MeltPool", m =>
            {
                m.SetColor("_ShallowColor", new Color(0.05f, 0.04f, 0.05f)); m.SetColor("_DeepColor", new Color(0.01f, 0.01f, 0.012f)); m.SetFloat("_Depth", 0.3f);
                m.SetColor("_Emission", new Color(0f, 0f, 0f)); m.SetColor("_FoamColor", new Color(0.05f, 0.02f, 0.02f));
                m.SetFloat("_Boil", 1f); m.SetFloat("_BoilScale", 3f); m.SetFloat("_Swell", 0.3f); m.SetFloat("_Refraction", 0f); m.SetFloat("_Smoothness", 0.95f);
                m.SetFloat("_Rain", 0f); m.SetFloat("_ShoreFoam", 0f); m.SetFloat("_RaggedEdge", 1f);
            });
            var melt = Spawn("Melt Pool", s_Disc, mMelt, st, new Vector3(0, 0.015f, 0), new Vector3(1.5f, 1f, 1.5f));
            NoShadows(melt);

            var mBeam = M("VfxShowcase/EnergyColumn", "StrikeBeam", m =>
            {
                m.SetColor("_ColorA", new Color(2.4f, 0.35f, 0.15f)); m.SetColor("_ColorB", new Color(4f, 2f, 1f));
                m.SetFloat("_Intensity", 1f); m.SetFloat("_ScrollSpeed", -6f); m.SetFloat("_FacingPower", 1.2f); m.SetFloat("_Twist", 0.4f);
                m.SetVector("_StreakScale", new Vector4(4f, 0.05f, 0, 0)); m.SetFloat("_Contrast", 2.5f); m.SetFloat("_BottomFade", 0.001f); m.SetFloat("_TopFade", 0.4f);
            });
            var mCore = M("VfxShowcase/EnergyColumn", "StrikeBeamCore", m =>
            {
                m.SetColor("_ColorA", new Color(4f, 3.2f, 2.6f)); m.SetColor("_ColorB", new Color(6f, 6f, 6f));
                m.SetFloat("_Intensity", 1f); m.SetFloat("_ScrollSpeed", -9f); m.SetFloat("_FacingPower", 0.6f);
                m.SetVector("_StreakScale", new Vector4(2f, 0.04f, 0, 0)); m.SetFloat("_Contrast", 1.5f); m.SetFloat("_BottomFade", 0.001f); m.SetFloat("_TopFade", 0.4f);
            });
            var mGuide = M("VfxShowcase/EnergyColumn", "StrikeGuide", m =>
            {
                m.SetColor("_ColorA", new Color(3f, 0.3f, 0.2f)); m.SetColor("_ColorB", new Color(4f, 0.8f, 0.5f));
                m.SetFloat("_Intensity", 1f); m.SetFloat("_ScrollSpeed", -3f); m.SetFloat("_BottomFade", 0.001f); m.SetFloat("_TopFade", 0.5f);
            });
            Transform Beam(string n, Material mat)
            {
                var g = Spawn(n, tube, mat, st, Vector3.zero, new Vector3(0.001f, BeamH, 0.001f));
                NoShadows(g);
                var r = g.GetComponent<MeshRenderer>(); r.enabled = false;
                return g.transform;
            }
            var guide = Beam("Guide Beam", mGuide);
            var beam = Beam("Strike Beam", mBeam);
            var core = Beam("Strike Beam Core", mCore);

            // Warning beacons around the zone.
            var mBeacon = Emissive(new Color(3f, 0.25f, 0.15f), "StrikeBeacon");
            for (int i = 0; i < 4; i++)
            {
                float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                var p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 4.3f;
                Spawn("Beacon Post", s_Cylinder, mMetal, st, p + new Vector3(0, 0.45f, 0), new Vector3(0.16f, 0.9f, 0.16f));
                Spawn("Beacon Light", s_Sphere, mBeacon, st, p + new Vector3(0, 0.98f, 0), Vector3.one * 0.16f);
            }

            var mCharge = M("VfxShowcase/ParticleGlow", "StrikeCharge", m => { m.SetColor("_Color", new Color(3f, 0.6f, 0.3f)); m.SetFloat("_WhiteCore", 0.8f); });
            var charge = PS("Charge Motes", st, new Vector3(0, 0.3f, 0), mCharge);
            {
                var main = charge.main;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.3f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
                main.maxParticles = 400;
                var em = charge.emission; em.rateOverTime = 180f;
                var sh = charge.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 4.2f; sh.radiusThickness = 0.2f;
                var vol = charge.velocityOverLifetime; vol.space = ParticleSystemSimulationSpace.Local;
                vol.x = new ParticleSystem.MinMaxCurve(0f); vol.y = new ParticleSystem.MinMaxCurve(0f); vol.z = new ParticleSystem.MinMaxCurve(0f);
                vol.orbitalX = new ParticleSystem.MinMaxCurve(0f); vol.orbitalY = new ParticleSystem.MinMaxCurve(1.2f); vol.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
                vol.radial = new ParticleSystem.MinMaxCurve(-3.8f);
                vol.enabled = true;
                Stretch(charge, 0.08f);
                FadeInOut(charge, Color.white, Color.white, 0.2f, 0.8f);
            }

            var mSpark = M("VfxShowcase/ParticleGlow", "StrikeImpactSpark", m => { m.SetColor("_Color", new Color(3.5f, 1.6f, 0.6f)); m.SetFloat("_WhiteCore", 1.2f); });
            var mSparkTrail = M("VfxShowcase/EnergyTrail", "StrikeSparkTrail", m => { m.SetColor("_Color", new Color(2.6f, 0.9f, 0.3f)); });
            var mFlash = M("VfxShowcase/ParticleGlow", "StrikeImpactFlash", m => { m.SetColor("_Color", new Color(4f, 2.4f, 1.6f)); m.SetFloat("_Flare", 1.5f); m.SetFloat("_Halo", 1.4f); m.SetFloat("_CoreSharpness", 4f); });
            var mWave = M("VfxShowcase/Shockwave", "StrikeShockwave", m => { m.SetColor("_RimColor", new Color(2.6f, 1f, 0.4f)); m.SetFloat("_Strength", 0.07f); });
            var mDust = M("VfxShowcase/ParticleSmoke", "StrikeDust", m =>
            {
                m.SetColor("_Color", new Color(0.18f, 0.14f, 0.13f, 0.9f)); m.SetColor("_GlowColor", new Color(2f, 0.5f, 0.1f)); m.SetFloat("_GlowAgeFade", 0.25f);
            });

            var impact = PS("Impact Sparks", st, new Vector3(0, 0.1f, 0), mSpark);
            {
                var main = impact.main;
                main.loop = false; main.playOnAwake = false; main.duration = 1f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 12f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
                main.gravityModifier = 1.1f;
                main.maxParticles = 200;
                Burst(impact, 0f, 110);
                var sh = impact.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 0.4f;
                Collide(impact, 0.35f, 0.3f);
                Trails(impact, mSparkTrail, 0.5f, 0.25f, 0.6f);
                FadeInOut(impact, Color.white, new Color(1f, 0.4f, 0.1f), 0f, 0.5f);
            }
            var flash = SubPS("Impact Flash", impact.transform, mFlash);
            {
                var main = flash.main; main.startLifetime = 0.25f; main.startSpeed = 0f; main.startSize = 6f;
                Burst(flash, 0f, 1);
                var sh = flash.shape; sh.enabled = false;
                flash.transform.localPosition = new Vector3(0, 0.8f, 0);
                FadeInOut(flash, Color.white, Color.white, 0f, 0.1f);
                flash.GetComponent<ParticleSystemRenderer>().maxParticleSize = 3f;
                var fm = flash.main; fm.playOnAwake = false;
            }
            var wave = SubPS("Impact Shockwave", impact.transform, mWave);
            {
                var main = wave.main; main.startLifetime = 0.8f; main.startSpeed = 0f; main.startSize = 13f;
                Burst(wave, 0f, 1);
                var sh = wave.shape; sh.enabled = false;
                wave.transform.localPosition = new Vector3(0, 0.05f, 0);
                SizeOverLife(wave, EaseOut(0.06f, 1f));
                var r = wave.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.HorizontalBillboard; r.maxParticleSize = 6f;
            }
            var dust = SubPS("Impact Dust", impact.transform, mDust);
            {
                var main = dust.main; main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3f); main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 6f);
                main.startSize = new ParticleSystem.MinMaxCurve(1f, 1.6f); main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                Burst(dust, 0f, 24);
                var sh = dust.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.5f; sh.rotation = new Vector3(-90f, 0, 0);
                Drag(dust, 2.2f);
                SizeOverLife(dust, Curve(0f, 0.6f, 1f, 2.2f));
                FadeInOut(dust, Color.white, Color.white, 0.05f, 0.5f, 0.85f);
                dust.GetComponent<ParticleSystemRenderer>().maxParticleSize = 2f;
            }
            { var im = impact.main; im.playOnAwake = false; }

            var sustainSparks = PS("Beam Sparks", st, new Vector3(0, 0.1f, 0), mSpark);
            {
                var main = sustainSparks.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
                main.gravityModifier = 1.2f;
                main.maxParticles = 500;
                var em = sustainSparks.emission; em.rateOverTime = 320f; em.enabled = false;
                Cone(sustainSparks, 55f, 0.5f);
                Stretch(sustainSparks, 0.05f);
                FadeInOut(sustainSparks, Color.white, new Color(1f, 0.35f, 0.1f), 0f, 0.5f);
            }
            var mSmoke = M("VfxShowcase/ParticleSmoke", "StrikeSmoke", m =>
            {
                m.SetColor("_Color", new Color(0.1f, 0.08f, 0.08f, 0.45f)); m.SetColor("_GlowColor", new Color(2.4f, 0.6f, 0.15f)); m.SetFloat("_GlowAgeFade", 0.3f);
            });
            var smoke = PS("Strike Smoke", st, new Vector3(0, 0.3f, 0), mSmoke);
            {
                var main = smoke.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 4.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 2.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.maxParticles = 120;
                var em = smoke.emission; em.rateOverTime = 14f; em.enabled = false;
                Cone(smoke, 70f, 1.2f);
                SizeOverLife(smoke, Curve(0f, 0.8f, 1f, 3f));
                var noise = smoke.noise; noise.enabled = true; noise.strength = 0.4f; noise.frequency = 0.3f;
                FadeInOut(smoke, Color.white, Color.white, 0.08f, 0.55f, 0.85f);
                smoke.GetComponent<ParticleSystemRenderer>().maxParticleSize = 2f;
            }

            var light = AddPointLight(st, new Vector3(0, 1.4f, 0), new Color(1f, 0.55f, 0.35f), 20f, 0f);
            var strike = st.gameObject.AddComponent<VfxShowcase.VfxLaserStrike>();
            strike.reticle = reticle.GetComponent<Renderer>();
            strike.guideBeam = guide; strike.beam = beam; strike.beamCore = core;
            strike.beamWidth = 1.1f; strike.coreWidth = 0.35f;
            strike.melt = melt.GetComponent<Renderer>();
            strike.flash = light; strike.flashIntensity = 40f;
            strike.charge = charge; strike.impact = impact;
            strike.sustain = new[] { sustainSparks, smoke };
        }

        // ---------------------------------------------------------------- Aurora shrine

        static void BuildAurora(Transform st, Material mStone)
        {
            var mIce = M("VfxShowcase/LiquidSurface", "FrozenPond", m =>
            {
                m.SetColor("_ShallowColor", new Color(0.5f, 0.75f, 0.9f)); m.SetColor("_DeepColor", new Color(0.02f, 0.06f, 0.1f)); m.SetFloat("_Depth", 0.6f);
                m.SetFloat("_Rain", 0f); m.SetFloat("_Swell", 0f); m.SetFloat("_CenterRipples", 0f); m.SetFloat("_Boil", 0f); m.SetFloat("_Refraction", 0.005f);
                m.SetFloat("_Smoothness", 0.98f); m.SetFloat("_NormalStrength", 0.15f); m.SetColor("_FoamColor", new Color(0.8f, 0.9f, 1f)); m.SetFloat("_ShoreFoam", 0.6f);
            });
            NoShadows(Spawn("Frozen Pond", s_Disc, mIce, st, new Vector3(0, 0.02f, 0), new Vector3(3.6f, 1f, 3.6f)));

            var mCrystal = M("VfxShowcase/IceShard", "AuroraCrystal", m => { m.SetFloat("_Static", 1f); m.SetColor("_RimColor", new Color(0.5f, 1.6f, 1.4f)); });
            var rnd = new System.Random(19);
            float R() => (float)rnd.NextDouble();
            for (int i = 0; i < 16; i++)
            {
                float a = R() * Mathf.PI * 2f, rad = 3.7f + R() * 0.8f, s = 0.3f + R() * 0.6f;
                var c = Spawn("Ice Crystal", s_Gem, mCrystal, st, new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad), new Vector3(s * 0.8f, s * 1.8f, s * 0.8f));
                c.transform.localRotation = Quaternion.Euler((R() - 0.5f) * 40f, R() * 360f, (R() - 0.5f) * 40f);
            }
            var mRune = Emissive(new Color(0.3f, 2.4f, 1.4f), "AuroraRune");
            for (int i = 0; i < 5; i++)
            {
                float a = (i / 5f * 360f + 90f) * Mathf.Deg2Rad;
                var p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 4.9f;
                Spawn("Standing Stone", s_Cube, mStone, st, p + new Vector3(0, 0.9f, 0), new Vector3(0.55f, 1.8f, 0.35f)).transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90f, 0);
                Spawn("Stone Rune", s_Cube, mRune, st, p + new Vector3(0, 1.3f, 0) - p.normalized * 0.18f, new Vector3(0.12f, 0.5f, 0.04f)).transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90f, 0);
            }

            var mA = M("VfxShowcase/AuroraCurtain", "AuroraGreen");
            var mB = M("VfxShowcase/AuroraCurtain", "AuroraViolet", m =>
            {
                m.SetColor("_LowColor", new Color(0.6f, 0.6f, 2.4f)); m.SetColor("_MidColor", new Color(0.8f, 0.3f, 1.8f)); m.SetColor("_HighColor", new Color(1.6f, 0.2f, 0.8f));
                m.SetFloat("_Intensity", 0.7f); m.SetFloat("_FoldSpeed", 0.25f); m.SetFloat("_RayScale", 45f);
            });
            var mC = M("VfxShowcase/AuroraCurtain", "AuroraTeal", m =>
            {
                m.SetColor("_LowColor", new Color(0.2f, 2.2f, 1.6f)); m.SetColor("_HighColor", new Color(0.4f, 0.5f, 1.8f)); m.SetFloat("_Intensity", 0.6f); m.SetFloat("_FoldFreq", 2f);
            });
            // Curtains arc behind the shrine (local -Z is towards the arena centre, away from the viewer).
            void Curtain(string n, Material mat, float radius, float sweep, float height, float y, float yaw)
            {
                var mesh = SaveAsset(CurtainMesh(radius, sweep, height, 160, 28), MeshDir + "/" + n + ".asset");
                var g = Spawn(n, mesh, mat, st, new Vector3(0, y, 0), Vector3.one);
                g.transform.localRotation = Quaternion.Euler(0, 180f + yaw, 0);
                NoShadows(g);
            }
            Curtain("Aurora Curtain A", mA, 5.5f, 120f, 6f, 2.2f, 0f);
            Curtain("Aurora Curtain B", mB, 7.5f, 100f, 7f, 3.2f, 15f);
            Curtain("Aurora Curtain C", mC, 4.2f, 90f, 4.5f, 1.6f, -25f);

            var mSnow = M("VfxShowcase/ParticleGlow", "AuroraSnow", m => { m.SetColor("_Color", new Color(1.1f, 1.3f, 1.5f)); m.SetFloat("_Twinkle", 0.6f); m.SetFloat("_WhiteCore", 0.5f); m.SetFloat("_Halo", 0.3f); });
            var snow = PS("Snowfall", st, new Vector3(0, 8f, 0), mSnow);
            {
                var main = snow.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 13f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
                main.maxParticles = 900; main.prewarm = true;
                var em = snow.emission; em.rateOverTime = 80f;
                var sh = snow.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(11f, 0.5f, 11f);
                Velocity(snow, new Vector3(0.12f, -0.7f, 0f));
                var noise = snow.noise; noise.enabled = true; noise.strength = 0.35f; noise.frequency = 0.35f;
                FadeInOut(snow, Color.white, Color.white, 0.08f, 0.9f);
            }
            AddPointLight(st, new Vector3(0, 4f, -2.5f), new Color(0.3f, 1f, 0.7f), 12f, 2.5f);
        }

        // ---------------------------------------------------------------- Holo globe

        static void BuildHoloGlobe(Transform st, Material mMetal, Mesh tube)
        {
            const float Y = 3f, GlobeR = 1.25f;
            Spawn("Projector Base", s_Plinth, mMetal, st, Vector3.zero, new Vector3(1.3f, 0.55f, 1.3f));
            var mRingGlow = Emissive(new Color(0.3f, 1.8f, 3f), "HoloRing");
            Spawn("Projector Ring", s_ThinRingOuter, mRingGlow, st, new Vector3(0, 0.56f, 0), Vector3.one * 0.95f);
            Spawn("Projector Lens", s_Cylinder, mRingGlow, st, new Vector3(0, 0.6f, 0), new Vector3(0.5f, 0.06f, 0.5f));

            var cone = SaveAsset(MeshGen.Lathe(t => Mathf.Lerp(0.25f, 1.15f, t), 1f, 8, 48), MeshDir + "/ProjectorCone.asset");
            var mCone = M("VfxShowcase/EnergyColumn", "HoloBeam", m =>
            {
                m.SetColor("_ColorA", new Color(0.1f, 0.6f, 1.1f)); m.SetColor("_ColorB", new Color(0.4f, 1.4f, 2.4f));
                m.SetFloat("_Intensity", 0.35f); m.SetFloat("_ScrollSpeed", 1.4f); m.SetFloat("_FacingPower", 2f);
                m.SetVector("_StreakScale", new Vector4(6f, 0.4f, 0, 0)); m.SetFloat("_TopFade", 0.6f);
            });
            NoShadows(Spawn("Projector Beam", cone, mCone, st, new Vector3(0, 0.62f, 0), new Vector3(1f, Y - GlobeR * 0.6f - 0.62f, 1f)));

            var mGlobe = M("VfxShowcase/HoloGlobe", "HoloGlobe", m =>
            {
                m.SetColor("_Color", new Color(0.06f, 0.4f, 0.8f)); m.SetColor("_LandColor", new Color(0.25f, 1.2f, 1.6f));
                m.SetColor("_CityColor", new Color(2.2f, 1.4f, 0.5f)); m.SetColor("_ScanColor", new Color(0.5f, 1.6f, 2.2f));
            });
            NoShadows(Spawn("Holo Globe", s_Sphere, mGlobe, st, new Vector3(0, Y, 0), Vector3.one * GlobeR * 2f));

            var mHud = M("VfxShowcase/MagicCircle", "HoloTacticalRing", m =>
            {
                m.SetColor("_Color", new Color(0.2f, 1.2f, 2.4f)); m.SetColor("_AccentColor", new Color(1.6f, 2.4f, 3f)); m.SetFloat("_StarPoints", 3f); m.SetFloat("_RuneCount", 36f);
                m.SetFloat("_RotateSpeed", 0.25f); m.SetFloat("_Intensity", 0.55f);
            });
            var hud = Spawn("Tactical Ring", s_Quad, mHud, st, new Vector3(0, Y, 0), Vector3.one * 4.4f);
            hud.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            NoShadows(hud);

            var mSat = Emissive(new Color(1.6f, 2.6f, 3.2f), "Satellite");
            var mSatTrail = M("VfxShowcase/EnergyTrail", "SatelliteTrail", m => { m.SetColor("_Color", new Color(0.3f, 1.5f, 2.6f)); m.SetFloat("_NoiseAmount", 0.1f); });
            var mOrbitLine = Emissive(new Color(0.12f, 0.5f, 0.9f), "OrbitLine");
            for (int i = 0; i < 3; i++)
            {
                var orbit = new GameObject("Satellite Orbit").transform;
                orbit.SetParent(st, false);
                orbit.localPosition = new Vector3(0, Y, 0);
                orbit.localRotation = Quaternion.Euler(new[] { 25f, -40f, 65f }[i], i * 60f, new[] { 10f, -5f, 20f }[i]);
                float rad = new[] { 1.75f, 2.05f, 2.35f }[i];
                Spawn("Orbit Line", s_ThinRingOuter, mOrbitLine, orbit, Vector3.zero, Vector3.one * rad);
                var spin = new GameObject("Spin").transform;
                spin.SetParent(orbit, false);
                AddSpinner(spin.gameObject, new Vector3(0, new[] { 55f, -42f, 34f }[i], 0), 0f);
                var sat = Spawn("Satellite", s_Cube, mSat, spin, new Vector3(rad, 0, 0), new Vector3(0.1f, 0.06f, 0.16f));
                NoShadows(sat);
                AddTrail(sat, mSatTrail, 1.1f, 0.06f, Color.white);
            }

            var mData = M("VfxShowcase/ParticleGlow", "HoloData", m => { m.SetColor("_Color", new Color(0.5f, 1.8f, 3f)); m.SetFloat("_CoreSharpness", 30f); m.SetFloat("_Twinkle", 0.9f); m.SetFloat("_TwinkleSpeed", 14f); });
            var data = PS("Data Stream", st, new Vector3(0, 0.65f, 0), mData);
            {
                var main = data.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 1.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
                main.maxParticles = 300; main.prewarm = true;
                var em = data.emission; em.rateOverTime = 90f;
                Cone(data, 18f, 0.25f);
                FadeInOut(data, Color.white, Color.white, 0.1f, 0.6f);
            }
            var scan = PS("Scan Ring Motes", st, new Vector3(0, 0.1f, 0), mData);
            {
                var main = scan.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.05f);
                main.maxParticles = 300; main.prewarm = true;
                var em = scan.emission; em.rateOverTime = 70f;
                var sh = scan.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 2.8f; sh.radiusThickness = 0f; sh.rotation = new Vector3(-90f, 0, 0);
                Velocity(scan, new Vector3(0, 0.6f, 0));
                FadeInOut(scan, Color.white, Color.white, 0.2f, 0.6f);
            }
            AddPointLight(st, new Vector3(0, Y, 0.5f), new Color(0.35f, 0.8f, 1f), 9f, 2.5f);
        }
    }
}
