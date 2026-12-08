using System.Collections.Generic;
using ShaderShowcase.EditorTools;
using UnityEngine;
using UnityEngine.Rendering;
using PSS = UnityEngine.ParticleSystemVertexStream;

namespace VfxShowcase.EditorTools
{
    /// <summary>The outer ring of eight stations, placed in the gaps between the inner ring.</summary>
    public static partial class VfxShowcaseBuilder
    {
        static Mesh s_Disc, s_Plinth, s_ThinRingOuter;

        static void BuildOuterStations(Transform exhibits, ref int order, Material mStone, Material mMetal, Material mRock, Material mWood)
        {
            s_Disc = SaveAsset(MeshGen.Annulus(0f, 1f, 128, 16), MeshDir + "/Disc.asset");
            s_Plinth = SaveAsset(MeshGen.Lathe(t => t < 0.9f ? Mathf.Lerp(1f, 0.88f, t / 0.9f) : 0.88f * (1f - (t - 0.9f) / 0.1f), 1f, 10, 64), MeshDir + "/Plinth.asset");
            s_ThinRingOuter = SaveAsset(MeshGen.Torus(1f, 0.02f, 160, 8, flat: true), MeshDir + "/OuterThinRing.asset");
            var tube = AssetDatabase_LoadMesh("OpenTube");

            BuildFireflyGlade(StationAt(exhibits, 112.5f, OuterRadius, "Firefly Glade", ref order,
                "Noise-driven fireflies with particle lights • spores • fairy swirl with trails • ground mist",
                "A fairy ring of glowing mushrooms in a mossy glade. Fireflies wander on curl-like noise and blink with per-particle twinkle; a share of them carry real point lights that wash over the caps. Spores drift up from the ring, golden wisps spiral up the centre on orbital velocity with ribbon trails, and lit mist pools low over the moss.",
                9f, 18f, new Vector3(0, 1f, 0)), mRock);
            BuildAegisShield(StationAt(exhibits, 157.5f, OuterRadius, "Aegis Shield", ref order,
                "Hex energy dome • real particle collisions drive shader ripples • impact sparks",
                "Three turrets fire bolts at a hexagonal energy dome. The bolts are particles with world collision; the dome's collider receives OnParticleCollision, reads the exact intersection points and feeds them to its shader as ripples that race across the hex lattice. The dome glows where it meets the floor (scene depth) and impacts throw sparks and flashes.",
                12f, 14f, new Vector3(0, 1.8f, 0)), mStone, mMetal);
            BuildSingularity(StationAt(exhibits, 202.5f, OuterRadius, "Singularity", ref order,
                "Gravitational lensing • Keplerian accretion disk • Doppler beaming • relativistic jets",
                "A black hole bends the scene behind it: a billboard solves the thin-lens equation per pixel and resamples the opaque texture, producing an Einstein ring and a mirrored image around the shadow. The accretion disk shader shears noise with Keplerian speed and beams the approaching side brighter and bluer. Sparks spiral in, debris is torn apart and twin jets fire from the poles.",
                12f, 10f, new Vector3(0, 3.4f, 0)));
            BuildSpiritFountain(StationAt(exhibits, 247.5f, OuterRadius, "Spirit Fountain", ref order,
                "Collision splashes • ripple sub-emitters • refractive pools with probe reflections",
                "A jet and an overflowing bowl are thousands of stretched droplets with world collision against the water surfaces; each impact can spawn a splash and a refracting ripple ring. The pools refract the basin with depth-based absorption, reflect the arena through the real-time box-projected probe and carry centre ripples and drop rings. Spirit wisps spiral up out of the water.",
                9.5f, 14f, new Vector3(0, 1.8f, 0)), mStone);
            BuildLightningStorm(StationAt(exhibits, 292.5f, OuterRadius, "Lightning Storm", ref order,
                "Procedural forked lightning • lit storm cloud • rain with splashes • wet puddle",
                "Bolts are built on the fly by recursive midpoint displacement, fork into branches and flicker through a strike, re-strike and decay envelope. Each strike lights the cloud from inside, flashes a real light on the ground and fires sparks, a shock ring and a scorch mark where it lands, often on the lightning rod. Rain streaks collide with the floor and splash into a puddle covered in drop rings.",
                13f, 4f, new Vector3(0, 4.8f, 0)), mMetal);
            BuildTeleport(StationAt(exhibits, 337.5f, OuterRadius, "Arcane Teleport", ref order,
                "Height + noise dissolve • edge-locked particle emitter • beam and arrival burst",
                "A robed figure dissolves from the feet up: the shader clips a noisy height field against a progress value and burns a hot band along the cut, with the shadow dissolving too. A ring emitter rides the cut at the figure's radius and only emits while the front moves, so motes stream off exactly where it comes apart. A beam fires, then the figure knits back together from the head down.",
                7.5f, 8f, new Vector3(0, 1.4f, 0)), mStone, tube);
            BuildCauldron(StationAt(exhibits, 22.5f, OuterRadius, "Toxic Cauldron", ref order,
                "Boiling Voronoi liquid • thin-film bubbles that pop • sinking vapour • witch fire",
                "The brew is a liquid shader with Voronoi cells that bulge and foam at their borders. Bubbles are mesh particles with a thin-film shader that grow and pop into glowing droplets through death sub-emitters. Heavy vapour spills over the rim, sinks and slides along the floor using collision, while green witch fire licks the pot.",
                6.5f, 20f, new Vector3(0, 1.2f, 0)), mMetal, mRock, mWood);
            BuildBladeStorm(StationAt(exhibits, 67.5f, OuterRadius, "Blade Storm", ref order,
                "Crescent mesh-particle slashes • sweeping arc shader • sparks and hit flashes",
                "A crystal sword spins over a rune circle while slashes rip around it. Each slash is a mesh particle on a crescent mesh at a random 3D angle; its shader sweeps the head along the arc and lets the tail chase it, thick mid-swing and razor-thin at the tips, with a white-hot edge and streaks dragged along the swing. Sparks and flare-flashes pop off a shell around the blade.",
                9f, 14f, new Vector3(0, 1.9f, 0)), mStone, mMetal);
        }

        static Mesh AssetDatabase_LoadMesh(string name)
        {
            return UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "/" + name + ".asset");
        }

        // ---------------------------------------------------------------- Firefly glade

        static void BuildFireflyGlade(Transform st, Material mRock)
        {
            var mMoss = SaveAsset(LitMat(new Color(0.03f, 0.075f, 0.045f), 0f, 0.3f), MatDir + "/Moss.mat");
            var mStem = SaveAsset(LitMat(new Color(0.5f, 0.48f, 0.44f), 0f, 0.3f, new Color(0.03f, 0.07f, 0.08f)), MatDir + "/MushroomStem.mat");
            var mCapA = M("VfxShowcase/GlowCap", "MushroomCapTeal", m =>
            {
                m.SetColor("_CapColor", new Color(0.05f, 0.09f, 0.1f)); m.SetColor("_SpotColor", new Color(0.25f, 2.2f, 2f));
                m.SetColor("_RimGlow", new Color(0.03f, 0.45f, 0.42f)); m.SetColor("_GillColor", new Color(0.15f, 1.3f, 1.2f));
            });
            var mCapB = M("VfxShowcase/GlowCap", "MushroomCapViolet", m =>
            {
                m.SetColor("_CapColor", new Color(0.09f, 0.05f, 0.1f)); m.SetColor("_SpotColor", new Color(1.9f, 0.45f, 2.4f));
                m.SetColor("_RimGlow", new Color(0.4f, 0.07f, 0.52f)); m.SetColor("_GillColor", new Color(1.1f, 0.3f, 1.5f));
                m.SetFloat("_SpotScale", 8.5f);
            });
            var cap = SaveAsset(MeshGen.Lathe(t => 0.5f * Mathf.Sqrt(Mathf.Max(0f, 1f - t * t)) + 0.04f * (1f - t), 0.38f, 14, 40), MeshDir + "/MushroomCap.asset");
            var stem = SaveAsset(MeshGen.Lathe(t => 0.075f + 0.035f * (1f - t) * (1f - t), 0.55f, 6, 16), MeshDir + "/MushroomStem.asset");

            var mound = Spawn("Moss Mound", s_Sphere, mMoss, st, new Vector3(0, -0.1f, 0), new Vector3(8.5f, 0.3f, 8.5f));
            mound.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Night grass over the mound: the wind-grass shader with a dark teal palette and a
            // cyan back-light so the fireflies and caps catch the blade tips.
            var grassMesh = SaveAsset(MeshGen.GrassPatch(3.9f, 15000, 21), MeshDir + "/GladeGrass.asset");
            var mGrass = M("ShaderShowcase/WindGrass", "GladeGrass", m =>
            {
                m.SetColor("_RootColor", new Color(0.01f, 0.04f, 0.035f)); m.SetColor("_TipColor", new Color(0.12f, 0.42f, 0.33f));
                m.SetColor("_TipColor2", new Color(0.16f, 0.32f, 0.16f)); m.SetColor("_TranslucencyColor", new Color(0.15f, 0.8f, 0.7f));
                m.SetFloat("_WindStrength", 0.22f); m.SetFloat("_WindSpeed", 0.8f);
            });
            var grass = Spawn("Glade Grass", grassMesh, mGrass, st, new Vector3(0, 0.02f, 0), new Vector3(1f, 0.85f, 1f));
            grass.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            var rnd = new System.Random(5);
            float R() => (float)rnd.NextDouble();
            void Mushroom(Vector3 pos, float s, Material capMat)
            {
                var root = new GameObject("Mushroom").transform;
                root.SetParent(st, false);
                root.localPosition = pos;
                root.localRotation = Quaternion.Euler((R() - 0.5f) * 14f, R() * 360f, (R() - 0.5f) * 14f);
                Spawn("Stem", stem, mStem, root, Vector3.zero, Vector3.one * s);
                Spawn("Cap", cap, capMat, root, new Vector3(0, 0.5f * s, 0), new Vector3(s, s * Mathf.Lerp(0.8f, 1.1f, R()), s));
            }
            for (int i = 0; i < 15; i++)
            {
                float a = i / 15f * Mathf.PI * 2f + R() * 0.25f;
                float rad = 2.7f + (R() - 0.5f) * 0.5f;
                Mushroom(new Vector3(Mathf.Cos(a) * rad, 0.05f, Mathf.Sin(a) * rad), Mathf.Lerp(0.55f, 1.25f, R()), i % 3 == 0 ? mCapB : mCapA);
            }
            Mushroom(new Vector3(0, 0.1f, 0), 2.3f, mCapA);
            Mushroom(new Vector3(0.75f, 0.08f, 0.35f), 0.9f, mCapB);
            Mushroom(new Vector3(-0.6f, 0.08f, 0.55f), 0.7f, mCapA);
            for (int i = 0; i < 7; i++)
            {
                float a = R() * Mathf.PI * 2f; float rad = 3.6f + R() * 0.8f; float s = 0.2f + R() * 0.35f;
                Spawn("Stone", s_Sphere, mRock, st, new Vector3(Mathf.Cos(a) * rad, s * 0.2f, Mathf.Sin(a) * rad), new Vector3(s * 1.4f, s * 0.8f, s * 1.1f));
            }

            var mFly = M("VfxShowcase/ParticleGlow", "Firefly", m =>
            {
                m.SetColor("_Color", new Color(2.4f, 2.6f, 0.7f)); m.SetFloat("_Twinkle", 1f); m.SetFloat("_TwinkleSpeed", 2.4f); m.SetFloat("_WhiteCore", 0.7f); m.SetFloat("_Halo", 1f);
            });
            var flies = PS("Fireflies", st, new Vector3(0, 1.3f, 0), mFly);
            {
                var main = flies.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 11f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.14f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 1f, 0.35f), new Color(1f, 0.8f, 0.3f));
                main.maxParticles = 260;
                main.prewarm = true;
                var em = flies.emission; em.rateOverTime = 24f;
                var sh = flies.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 3.8f; sh.scale = new Vector3(1f, 0.45f, 1f);
                var noise = flies.noise; noise.enabled = true; noise.strength = 0.55f; noise.frequency = 0.35f; noise.scrollSpeed = 0.2f; noise.octaveCount = 2;
                FadeInOut(flies, Color.white, Color.white, 0.1f, 0.85f);
                var lights = flies.lights; lights.enabled = true; lights.light = s_LightTemplate; lights.ratio = 0.12f; lights.maxLights = 10;
                lights.useParticleColor = true; lights.sizeAffectsRange = false; lights.alphaAffectsIntensity = true;
                lights.intensityMultiplier = 1.6f; lights.rangeMultiplier = 2.2f;
            }

            var mSpore = M("VfxShowcase/ParticleGlow", "Spore", m => { m.SetColor("_Color", new Color(0.4f, 1.8f, 2.1f)); m.SetFloat("_Twinkle", 0.7f); m.SetFloat("_WhiteCore", 0.4f); });
            var spores = PS("Spores", st, new Vector3(0, 0.55f, 0), mSpore);
            {
                var main = spores.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.055f);
                main.prewarm = true;
                var em = spores.emission; em.rateOverTime = 22f;
                var sh = spores.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 2.9f; sh.radiusThickness = 0.3f; sh.rotation = new Vector3(-90f, 0, 0);
                Velocity(spores, new Vector3(0, 0.28f, 0));
                var noise = spores.noise; noise.enabled = true; noise.strength = 0.3f; noise.frequency = 0.8f;
                FadeInOut(spores, Color.white, Color.white, 0.15f, 0.7f);
            }

            var mWisp = M("VfxShowcase/ParticleGlow", "FairyWisp", m => { m.SetColor("_Color", new Color(2.6f, 2.1f, 0.8f)); m.SetFloat("_Flare", 0.8f); m.SetFloat("_Twinkle", 0.4f); });
            var mWispTrail = M("VfxShowcase/EnergyTrail", "FairyWispTrail", m => { m.SetColor("_Color", new Color(1.6f, 1.3f, 0.45f)); m.SetFloat("_NoiseAmount", 0.3f); });
            var swirl = PS("Fairy Swirl", st, new Vector3(0, 0.3f, 0), mWisp);
            {
                var main = swirl.main;
                main.startLifetime = 5f; main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.1f);
                main.prewarm = true;
                var em = swirl.emission; em.rateOverTime = 3.5f;
                var sh = swirl.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 1.7f; sh.radiusThickness = 0f; sh.rotation = new Vector3(-90f, 0, 0);
                var vol = swirl.velocityOverLifetime; vol.enabled = true; vol.space = ParticleSystemSimulationSpace.Local;
                vol.x = new ParticleSystem.MinMaxCurve(0f); vol.y = new ParticleSystem.MinMaxCurve(0.55f); vol.z = new ParticleSystem.MinMaxCurve(0f);
                vol.orbitalX = new ParticleSystem.MinMaxCurve(0f); vol.orbitalY = new ParticleSystem.MinMaxCurve(1.1f); vol.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
                vol.radial = new ParticleSystem.MinMaxCurve(-0.14f);
                FadeInOut(swirl, Color.white, Color.white, 0.1f, 0.75f);
                Trails(swirl, mWispTrail, 1f, 0.35f, 0.7f);
            }

            var mMist = M("VfxShowcase/ParticleSmoke", "GladeMist", m =>
            {
                m.SetColor("_Color", new Color(0.32f, 0.5f, 0.5f, 0.35f)); m.SetFloat("_Emission", 0.3f); m.SetColor("_GlowColor", new Color(0.05f, 0.35f, 0.32f)); m.SetFloat("_GlowAgeFade", 1f); m.SetFloat("_Density", 0.8f);
            });
            var mist = PS("Glade Mist", st, new Vector3(0, 0.3f, 0), mMist);
            {
                var main = mist.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 11f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.15f);
                main.startSize = new ParticleSystem.MinMaxCurve(2f, 3.5f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.prewarm = true;
                var em = mist.emission; em.rateOverTime = 4f;
                var sh = mist.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 3.6f; sh.rotation = new Vector3(-90f, 0, 0);
                FadeInOut(mist, Color.white, Color.white, 0.25f, 0.7f, 0.5f);
                var r = mist.GetComponent<ParticleSystemRenderer>(); r.maxParticleSize = 3f; r.sortingFudge = 20f;
            }
            AddPointLight(st, new Vector3(0, 1.6f, 0), new Color(0.3f, 1f, 0.9f), 9f, 3f);
        }

        // ---------------------------------------------------------------- Aegis shield

        static void BuildAegisShield(Transform st, Material mStone, Material mMetal)
        {
            var mShield = M("VfxShowcase/HexShield", "AegisShield");
            var dome = Spawn("Shield Dome", s_Sphere, mShield, st, Vector3.zero, Vector3.one * 6.4f);
            NoShadows(dome);
            dome.AddComponent<SphereCollider>();
            dome.AddComponent<VfxShieldHits>();
            Spawn("Shield Ring", s_ThinRingOuter, Emissive(new Color(0.4f, 1.6f, 3.5f), "ShieldRing"), st, new Vector3(0, 0.02f, 0), Vector3.one * 3.2f);

            var mCircle = M("VfxShowcase/MagicCircle", "AegisCircle", m =>
            {
                m.SetColor("_Color", new Color(0.3f, 1.1f, 2.4f)); m.SetColor("_AccentColor", new Color(1.2f, 2f, 3f)); m.SetFloat("_StarPoints", 6f); m.SetFloat("_RotateSpeed", 0.08f); m.SetFloat("_Intensity", 0.7f);
            });
            var circle = Spawn("Aegis Circle", s_Quad, mCircle, st, new Vector3(0, 0.03f, 0), Vector3.one * 5f);
            circle.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            NoShadows(circle);
            Spawn("Emitter Plinth", s_Plinth, mStone, st, Vector3.zero, new Vector3(0.55f, 0.45f, 0.55f));
            var mCrystal = M("VfxShowcase/IceShard", "AegisCrystal", m => { m.SetFloat("_Static", 1f); m.SetColor("_FrostColor", new Color(0.1f, 0.4f, 0.9f)); });
            var crystal = Spawn("Shield Crystal", s_Gem, mCrystal, st, new Vector3(0, 1.1f, 0), new Vector3(0.6f, 0.9f, 0.6f));
            AddSpinner(crystal, new Vector3(0, 40f, 0), 0.12f);

            var mBolt = M("VfxShowcase/ParticleGlow", "AegisBolt", m => { m.SetColor("_Color", new Color(3f, 1.3f, 0.35f)); m.SetFloat("_WhiteCore", 1.5f); });
            var mBoltTrail = M("VfxShowcase/EnergyTrail", "AegisBoltTrail", m => { m.SetColor("_Color", new Color(2.2f, 0.8f, 0.2f)); m.SetFloat("_NoiseAmount", 0.3f); });
            var mSpark = M("VfxShowcase/ParticleGlow", "AegisSpark", m => { m.SetColor("_Color", new Color(3f, 1.8f, 0.6f)); });
            var mFlash = M("VfxShowcase/ParticleGlow", "AegisFlash", m => { m.SetColor("_Color", new Color(2.5f, 1.8f, 1f)); m.SetFloat("_Flare", 1.5f); m.SetFloat("_CoreSharpness", 6f); });
            var mTurretTip = Emissive(new Color(3f, 1.2f, 0.3f), "TurretTip");

            Vector3[] turrets = { new Vector3(-6.4f, 0, -1.2f), new Vector3(6.2f, 0, -2.6f), new Vector3(1.6f, 0, -7f) };
            for (int k = 0; k < turrets.Length; k++)
            {
                Vector3 basePos = turrets[k];
                float h = 1.1f + k * 0.5f;
                Spawn("Turret", s_Plinth, mMetal, st, basePos, new Vector3(0.35f, h, 0.35f));
                Vector3 muzzle = basePos + Vector3.up * (h + 0.2f);
                Spawn("Turret Core", s_Sphere, mTurretTip, st, muzzle, Vector3.one * 0.32f);
                Vector3 aim = new Vector3(0, 1.4f + k * 0.4f, 0);

                var bolts = PS("Bolts " + (k + 1), st, muzzle, mBolt);
                bolts.transform.localRotation = Quaternion.LookRotation(aim - muzzle);
                var main = bolts.main;
                main.duration = 1.7f + k * 0.35f;
                main.startLifetime = 2f;
                main.startSpeed = 14f;
                main.startSize = 0.22f;
                main.maxParticles = 30;
                var em = bolts.emission; em.rateOverTime = 0f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0.15f + k * 0.4f, (short)1, (short)1, 3, 0.15f) });
                var sh = bolts.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 1.5f; sh.radius = 0.02f; sh.rotation = Vector3.zero;
                Stretch(bolts, 0.02f);
                Trails(bolts, mBoltTrail, 1f, 0.12f, 0.8f);
                Collide(bolts, 0f, 1f);
                var col = bolts.collision; col.lifetimeLoss = 1f; col.sendCollisionMessages = true; col.radiusScale = 1f;

                var sparks = SubPS("Impact Sparks", bolts.transform, mSpark);
                {
                    var sm = sparks.main;
                    sm.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
                    sm.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
                    sm.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
                    sm.gravityModifier = 0.8f;
                    Burst(sparks, 0f, 22);
                    var ssh = sparks.shape; ssh.shapeType = ParticleSystemShapeType.Hemisphere; ssh.radius = 0.1f; ssh.rotation = new Vector3(0, 180f, 0);
                    Stretch(sparks, 0.04f);
                    Drag(sparks, 1.5f);
                    FadeInOut(sparks, Color.white, new Color(1f, 0.5f, 0.2f), 0f, 0.5f);
                }
                var flash = SubPS("Impact Flash", bolts.transform, mFlash);
                {
                    var fm = flash.main; fm.startLifetime = 0.14f; fm.startSpeed = 0f; fm.startSize = 1.6f;
                    Burst(flash, 0f, 1);
                    var fsh = flash.shape; fsh.enabled = false;
                    FadeInOut(flash, Color.white, Color.white, 0f, 0.2f);
                    flash.GetComponent<ParticleSystemRenderer>().maxParticleSize = 2f;
                }
                var subs = bolts.subEmitters; subs.enabled = true;
                subs.AddSubEmitter(sparks, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing);
                subs.AddSubEmitter(flash, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing);
                main.playOnAwake = true;
            }

            var mMote = M("VfxShowcase/ParticleGlow", "AegisMote", m => { m.SetColor("_Color", new Color(0.5f, 1.6f, 3f)); m.SetFloat("_Twinkle", 0.8f); });
            var motes = PS("Dome Motes", st, new Vector3(0, 0.2f, 0), mMote);
            {
                var main = motes.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
                main.prewarm = true;
                var em = motes.emission; em.rateOverTime = 14f;
                var sh = motes.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 2.6f; sh.rotation = new Vector3(-90f, 0, 0);
                Velocity(motes, new Vector3(0, 0.5f, 0));
                var noise = motes.noise; noise.enabled = true; noise.strength = 0.3f; noise.frequency = 0.7f;
                FadeInOut(motes, Color.white, Color.white, 0.15f, 0.6f);
            }
            AddPointLight(st, new Vector3(0, 1.5f, 0), new Color(0.35f, 0.75f, 1f), 10f, 4f);
        }

        // ---------------------------------------------------------------- Singularity

        static void BuildSingularity(Transform st)
        {
            const float horizon = 1.0f;     // metres; matches the lens shadow radius
            const float lensSize = 9f;
            var hole = new GameObject("Black Hole").transform;
            hole.SetParent(st, false);
            hole.localPosition = new Vector3(0, 3.4f, 0);

            var mVoid = Emissive(Color.black, "Void");
            var sphere = Spawn("Event Horizon", s_Sphere, mVoid, hole, Vector3.zero, Vector3.one * horizon * 2f);
            NoShadows(sphere);

            var quad = SaveAsset(MeshGen.PaddedQuad(), MeshDir + "/LensQuad.asset");
            var mLens = M("VfxShowcase/GravLens", "GravLens", m =>
            {
                m.SetFloat("_Shadow", horizon / (lensSize * 0.5f)); m.SetFloat("_Einstein", horizon * 1.6f / (lensSize * 0.5f)); m.SetFloat("_CameraOffset", horizon * 1.15f);
            });
            var lens = Spawn("Lens", quad, mLens, hole, Vector3.zero, Vector3.one * lensSize);
            NoShadows(lens);

            var disk = new GameObject("Disk Frame").transform;
            disk.SetParent(hole, false);
            disk.localRotation = Quaternion.Euler(13f, 0f, -9f);
            var diskMesh = SaveAsset(MeshGen.Annulus(0.25f, 1f, 192, 32), MeshDir + "/AccretionDisk.asset");
            var mDisk = M("VfxShowcase/AccretionDisk", "AccretionDisk", m => { m.SetFloat("_InnerRadius", 0.25f); });
            NoShadows(Spawn("Accretion Disk", diskMesh, mDisk, disk, Vector3.zero, Vector3.one * 5.4f));

            var mDiskSpark = M("VfxShowcase/ParticleGlow", "DiskSpark", m => { m.SetColor("_Color", new Color(2.6f, 2.4f, 2.2f)); m.SetFloat("_WhiteCore", 0.6f); });
            var mDiskTrail = M("VfxShowcase/EnergyTrail", "DiskTrail", m => { m.SetColor("_Color", new Color(1.8f, 1.2f, 0.7f)); m.SetFloat("_NoiseAmount", 0.2f); });
            var sparks = PS("Infalling Sparks", disk, Vector3.zero, mDiskSpark);
            {
                var main = sparks.main;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
                main.maxParticles = 700;
                main.prewarm = true;
                var em = sparks.emission; em.rateOverTime = 150f;
                var sh = sparks.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 5.3f; sh.radiusThickness = 0.55f; sh.rotation = new Vector3(-90f, 0, 0);
                var vol = sparks.velocityOverLifetime; vol.space = ParticleSystemSimulationSpace.Local;
                vol.x = new ParticleSystem.MinMaxCurve(0f); vol.y = new ParticleSystem.MinMaxCurve(0f); vol.z = new ParticleSystem.MinMaxCurve(0f);
                vol.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f); vol.orbitalY = new ParticleSystem.MinMaxCurve(1.4f, 2.4f); vol.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
                vol.enabled = true; // after the curves, so the modes never mismatch mid-setup
                vol.radial = new ParticleSystem.MinMaxCurve(-1.1f, -0.7f);
                Gradient(sparks, new[] { (0f, new Color(1f, 0.3f, 0.08f)), (0.55f, new Color(1f, 0.7f, 0.35f)), (1f, new Color(0.75f, 0.85f, 1f)) },
                                 new[] { (0f, 0f), (0.15f, 1f), (0.85f, 1f), (1f, 0f) });
                Trails(sparks, mDiskTrail, 0.3f, 0.12f, 0.8f);
            }

            var mStreak = M("VfxShowcase/ParticleGlow", "InfallStreak", m => { m.SetColor("_Color", new Color(1.4f, 1.6f, 2.6f)); m.SetFloat("_WhiteCore", 0.3f); });
            var infall = PS("Spaghettified Matter", hole, Vector3.zero, mStreak);
            {
                var main = infall.main;
                main.startLifetime = 2f;
                main.startSpeed = new ParticleSystem.MinMaxCurve(-3.4f, -2.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
                var em = infall.emission; em.rateOverTime = 30f;
                var sh = infall.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 7f; sh.radiusThickness = 0f;
                Stretch(infall, 0.35f);
                FadeInOut(infall, Color.white, new Color(1f, 0.7f, 0.5f), 0.3f, 0.8f);
            }

            var mJet = M("VfxShowcase/ParticleGlow", "RelativisticJet", m => { m.SetColor("_Color", new Color(0.9f, 1.2f, 3.2f)); m.SetFloat("_CoreSharpness", 4f); m.SetFloat("_WhiteCore", 0.5f); });
            for (int s = -1; s <= 1; s += 2)
            {
                var jet = PS(s > 0 ? "Jet North" : "Jet South", disk, Vector3.up * s * 0.6f, mJet);
                var main = jet.main;
                main.startLifetime = 0.8f;
                main.startSpeed = new ParticleSystem.MinMaxCurve(3.6f, 4.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.35f);
                main.maxParticles = 200;
                var em = jet.emission; em.rateOverTime = 90f;
                var sh = jet.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 3f; sh.radius = 0.12f; sh.rotation = new Vector3(s > 0 ? -90f : 90f, 0, 0);
                var sol = jet.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.6f, 1f, 1.6f));
                Stretch(jet, 0.08f);
                FadeInOut(jet, Color.white, new Color(0.6f, 0.5f, 1f), 0.05f, 0.4f);
            }

            var mDebris = SaveAsset(LitMat(new Color(0.14f, 0.11f, 0.1f), 0f, 0.25f, new Color(0.35f, 0.12f, 0.03f)), MatDir + "/HotDebris.mat");
            var debris = PS("Debris", disk, Vector3.zero, mDebris);
            {
                var main = debris.main;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 7f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
                main.startRotation3D = true;
                main.startRotationX = new ParticleSystem.MinMaxCurve(0f, 6.28f); main.startRotationY = new ParticleSystem.MinMaxCurve(0f, 6.28f); main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                main.prewarm = true;
                var em = debris.emission; em.rateOverTime = 3f;
                var sh = debris.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 6f; sh.radiusThickness = 0f; sh.rotation = new Vector3(-90f, 0, 0);
                var vol = debris.velocityOverLifetime; vol.enabled = true; vol.space = ParticleSystemSimulationSpace.Local;
                vol.x = new ParticleSystem.MinMaxCurve(0f); vol.y = new ParticleSystem.MinMaxCurve(0f); vol.z = new ParticleSystem.MinMaxCurve(0f);
                vol.orbitalX = new ParticleSystem.MinMaxCurve(0f); vol.orbitalY = new ParticleSystem.MinMaxCurve(0.6f); vol.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
                vol.radial = new ParticleSystem.MinMaxCurve(-0.85f);
                var rol = debris.rotationOverLifetime; rol.enabled = true; rol.separateAxes = true;
                rol.x = new ParticleSystem.MinMaxCurve(1f); rol.y = new ParticleSystem.MinMaxCurve(2f); rol.z = new ParticleSystem.MinMaxCurve(1.5f);
                var sol = debris.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 1f, 0.8f, 0.9f, 1f, 0f));
                var r = debris.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = s_Gem; r.alignment = ParticleSystemRenderSpace.Local;
                r.SetActiveVertexStreams(new List<PSS> { PSS.Position, PSS.Normal, PSS.Color, PSS.UV });
            }

            var mCircle = M("VfxShowcase/MagicCircle", "SingularityCircle", m =>
            {
                m.SetColor("_Color", new Color(1.6f, 0.5f, 0.15f)); m.SetColor("_AccentColor", new Color(2.4f, 1.2f, 0.5f)); m.SetFloat("_StarPoints", 5f); m.SetFloat("_RotateSpeed", -0.05f); m.SetFloat("_Intensity", 0.6f);
            });
            var circle = Spawn("Singularity Circle", s_Quad, mCircle, st, new Vector3(0, 0.02f, 0), Vector3.one * 6.5f);
            circle.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            NoShadows(circle);
            AddPointLight(hole, new Vector3(0, -0.8f, 0), new Color(1f, 0.6f, 0.3f), 12f, 6f);
        }

        // ---------------------------------------------------------------- Spirit fountain

        static void BuildSpiritFountain(Transform st, Material mStone)
        {
            var mPale = SaveAsset(LitMat(new Color(0.3f, 0.31f, 0.36f), 0f, 0.45f), MatDir + "/PaleStone.mat");
            var basin = SaveAsset(MeshGen.Basin(2.4f, 0.55f, 0.3f, 96), MeshDir + "/FountainBasin.asset");
            var bowl = SaveAsset(MeshGen.Basin(0.95f, 0.25f, 0.12f, 64), MeshDir + "/FountainBowl.asset");
            var column = SaveAsset(MeshGen.Lathe(t => 0.2f + 0.07f * Mathf.Pow(Mathf.Sin(t * Mathf.PI * 3f), 2f) + (t < 0.1f ? 0.2f * (1f - t / 0.1f) : 0f), 1.7f, 48, 32), MeshDir + "/FountainColumn.asset");
            Spawn("Basin", basin, mPale, st, Vector3.zero, Vector3.one);
            Spawn("Column", column, mPale, st, Vector3.zero, Vector3.one);
            Spawn("Bowl", bowl, mPale, st, new Vector3(0, 1.7f, 0), Vector3.one);

            System.Action<Material> water = m =>
            {
                m.SetColor("_ShallowColor", new Color(0.5f, 0.95f, 1f)); m.SetColor("_DeepColor", new Color(0.0f, 0.06f, 0.1f)); m.SetFloat("_Depth", 0.45f);
                m.SetColor("_Emission", new Color(0.0f, 0.07f, 0.09f)); m.SetColor("_FoamColor", new Color(0.7f, 1f, 1.1f));
                m.SetFloat("_Rain", 0.7f); m.SetFloat("_RainScale", 0.45f); m.SetFloat("_Swell", 0.3f);
            };
            var mPool = M("VfxShowcase/LiquidSurface", "SpiritPool", water);
            var mBowlWater = M("VfxShowcase/LiquidSurface", "SpiritBowl", m => { water(m); m.SetFloat("_CenterRipples", 1f); m.SetFloat("_RippleFreq", 26f); m.SetFloat("_Rain", 0f); });
            NoShadows(Spawn("Pool Water", s_Disc, mPool, st, new Vector3(0, 0.45f, 0), new Vector3(2.4f, 1f, 2.4f)));
            NoShadows(Spawn("Bowl Water", s_Disc, mBowlWater, st, new Vector3(0, 1.9f, 0), new Vector3(0.95f, 1f, 0.95f)));
            AddCollider(st, "Pool Collider", new Vector3(0, 0.44f, 0), new Vector3(4.6f, 0.04f, 4.6f));
            AddCollider(st, "Bowl Collider", new Vector3(0, 1.89f, 0), new Vector3(1.8f, 0.04f, 1.8f));

            var mDrop = M("VfxShowcase/ParticleGlow", "WaterDrop", m =>
            {
                m.SetColor("_Color", new Color(0.7f, 1.3f, 1.6f)); m.SetFloat("_CoreSharpness", 6f); m.SetFloat("_CoreBoost", 1.2f); m.SetFloat("_Halo", 0.25f); m.SetFloat("_WhiteCore", 0.5f);
            });
            var mRipple = M("VfxShowcase/Shockwave", "WaterRipple", m => { m.SetColor("_RimColor", new Color(0.25f, 0.5f, 0.6f)); m.SetFloat("_Strength", 0.025f); m.SetFloat("_WidthStart", 0.25f); m.SetFloat("_WidthEnd", 0.05f); });

            ParticleSystem Splash(Transform parent, int count, float speed)
            {
                var s = SubPS("Splash", parent, mDrop);
                var sm = s.main;
                sm.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
                sm.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
                sm.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.035f);
                sm.gravityModifier = 1f;
                Burst(s, 0f, count);
                Cone(s, 35f, 0.02f);
                Stretch(s, 0.05f);
                return s;
            }
            ParticleSystem Ripple(Transform parent, float size)
            {
                var w = SubPS("Ripple", parent, mRipple);
                var wm = w.main; wm.startLifetime = 0.7f; wm.startSpeed = 0f; wm.startSize = size;
                Burst(w, 0f, 1);
                var wsh = w.shape; wsh.enabled = false;
                var sol = w.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, EaseOut(0.15f, 1f));
                var r = w.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.HorizontalBillboard; r.maxParticleSize = 3f;
                return w;
            }

            var jet = PS("Jet", st, new Vector3(0, 1.95f, 0), mDrop);
            {
                var main = jet.main;
                main.startLifetime = 2f;
                main.startSpeed = new ParticleSystem.MinMaxCurve(5.8f, 6.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.08f);
                main.gravityModifier = 1f;
                main.maxParticles = 500;
                var em = jet.emission; em.rateOverTime = 150f;
                Cone(jet, 3.5f, 0.04f);
                Stretch(jet, 0.06f);
                Collide(jet, 0f, 1f);
                var col = jet.collision; col.lifetimeLoss = 1f; col.quality = ParticleSystemCollisionQuality.Medium;
                var subs = jet.subEmitters; subs.enabled = true;
                subs.AddSubEmitter(Splash(jet.transform, 3, 1.8f), ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing, 0.5f);
                subs.AddSubEmitter(Ripple(jet.transform, 0.9f), ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing, 0.08f);
                main.playOnAwake = true;
            }
            var curtain = PS("Overflow Curtain", st, new Vector3(0, 1.94f, 0), mDrop);
            {
                var main = curtain.main;
                main.startLifetime = 1.2f;
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.06f);
                main.gravityModifier = 1f;
                main.maxParticles = 700;
                var em = curtain.emission; em.rateOverTime = 280f;
                var sh = curtain.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 1.08f; sh.radiusThickness = 0f; sh.rotation = new Vector3(-90f, 0, 0);
                Stretch(curtain, 0.08f);
                Collide(curtain, 0f, 1f);
                var col = curtain.collision; col.lifetimeLoss = 1f; col.quality = ParticleSystemCollisionQuality.Medium;
                var subs = curtain.subEmitters; subs.enabled = true;
                subs.AddSubEmitter(Splash(curtain.transform, 2, 1.2f), ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing, 0.25f);
                subs.AddSubEmitter(Ripple(curtain.transform, 0.7f), ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing, 0.03f);
                main.playOnAwake = true;
            }

            var mMist = M("VfxShowcase/ParticleSmoke", "FountainMist", m =>
            {
                m.SetColor("_Color", new Color(0.6f, 0.85f, 0.9f, 0.3f)); m.SetFloat("_Emission", 0.4f); m.SetColor("_GlowColor", new Color(0.1f, 0.5f, 0.6f)); m.SetFloat("_GlowAgeFade", 1f); m.SetFloat("_Density", 0.7f);
            });
            var mist = PS("Fountain Mist", st, new Vector3(0, 0.6f, 0), mMist);
            {
                var main = mist.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
                main.startSize = new ParticleSystem.MinMaxCurve(1f, 2f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                var em = mist.emission; em.rateOverTime = 4f;
                Cone(mist, 30f, 1.4f);
                FadeInOut(mist, Color.white, Color.white, 0.2f, 0.6f, 0.45f);
                mist.GetComponent<ParticleSystemRenderer>().maxParticleSize = 2f;
            }

            var mWisp = M("VfxShowcase/ParticleGlow", "SpiritWisp", m => { m.SetColor("_Color", new Color(0.6f, 2.2f, 2.8f)); m.SetFloat("_Twinkle", 0.4f); m.SetFloat("_Flare", 0.6f); });
            var mWispTrail = M("VfxShowcase/EnergyTrail", "SpiritWispTrail", m => { m.SetColor("_Color", new Color(0.4f, 1.6f, 2.2f)); m.SetFloat("_NoiseAmount", 0.35f); });
            var wisps = PS("Spirit Wisps", st, new Vector3(0, 0.5f, 0), mWisp);
            {
                var main = wisps.main;
                main.startLifetime = 5f; main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.1f);
                main.prewarm = true;
                var em = wisps.emission; em.rateOverTime = 2.5f;
                var sh = wisps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 1.9f; sh.radiusThickness = 0.2f; sh.rotation = new Vector3(-90f, 0, 0);
                var vol = wisps.velocityOverLifetime; vol.enabled = true; vol.space = ParticleSystemSimulationSpace.Local;
                vol.x = new ParticleSystem.MinMaxCurve(0f); vol.y = new ParticleSystem.MinMaxCurve(0.75f); vol.z = new ParticleSystem.MinMaxCurve(0f);
                vol.orbitalX = new ParticleSystem.MinMaxCurve(0f); vol.orbitalY = new ParticleSystem.MinMaxCurve(-0.8f); vol.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
                vol.radial = new ParticleSystem.MinMaxCurve(-0.12f);
                FadeInOut(wisps, Color.white, Color.white, 0.1f, 0.7f);
                Trails(wisps, mWispTrail, 1f, 0.4f, 0.7f);
            }
            var mSparkle = M("VfxShowcase/ParticleGlow", "SpraySparkle", m => { m.SetColor("_Color", new Color(1.2f, 2.2f, 2.6f)); m.SetFloat("_Flare", 1.4f); m.SetFloat("_Twinkle", 1f); m.SetFloat("_TwinkleSpeed", 7f); });
            var sparkle = PS("Spray Sparkles", st, new Vector3(0, 3.4f, 0), mSparkle);
            {
                var main = sparkle.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
                main.gravityModifier = 0.15f;
                var em = sparkle.emission; em.rateOverTime = 14f;
                var sh = sparkle.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.9f;
                FadeInOut(sparkle, Color.white, Color.white, 0.1f, 0.6f);
            }
            AddPointLight(st, new Vector3(0, 1.2f, 0), new Color(0.35f, 0.9f, 1f), 8f, 3f);
            AddPointLight(st, new Vector3(0, 3.6f, 0), new Color(0.4f, 0.9f, 1f), 7f, 1.8f);
        }

        static void AddCollider(Transform parent, string name, Vector3 localPos, Vector3 size)
        {
            var c = new GameObject(name).AddComponent<BoxCollider>();
            c.transform.SetParent(parent, false);
            c.transform.localPosition = localPos;
            c.size = size;
        }

        // ---------------------------------------------------------------- Lightning storm

        static void BuildLightningStorm(Transform st, Material mMetal)
        {
            var mCloud = M("VfxShowcase/ParticleSmoke", "StormCloud", m =>
            {
                m.SetColor("_Color", new Color(0.27f, 0.29f, 0.42f, 0.95f)); m.SetColor("_GlowColor", new Color(0.12f, 0.16f, 0.4f)); m.SetFloat("_Emission", 0.35f);
                m.SetFloat("_Density", 1.7f); m.SetFloat("_LightWrap", 0.6f);
                m.SetFloat("_Ambient", 1.3f); m.SetFloat("_Erosion", 0.3f); m.SetFloat("_NoiseScale", 1.6f); m.SetFloat("_SoftDistance", 1.5f);
            });
            var cloud = PS("Storm Cloud", st, new Vector3(0, 9f, 0), mCloud);
            {
                var main = cloud.main;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 11f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(3f, 5f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.maxParticles = 120;
                main.prewarm = true;
                var em = cloud.emission; em.rateOverTime = 8f;
                var sh = cloud.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 3.8f; sh.scale = new Vector3(1f, 0.28f, 1f);
                var vol = cloud.velocityOverLifetime; vol.enabled = true; vol.space = ParticleSystemSimulationSpace.Local;
                vol.x = new ParticleSystem.MinMaxCurve(0f); vol.y = new ParticleSystem.MinMaxCurve(0f); vol.z = new ParticleSystem.MinMaxCurve(0f);
                vol.orbitalX = new ParticleSystem.MinMaxCurve(0f); vol.orbitalY = new ParticleSystem.MinMaxCurve(0.07f); vol.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
                var rol = cloud.rotationOverLifetime; rol.enabled = true; rol.z = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);
                var noise = cloud.noise; noise.enabled = true; noise.strength = 0.25f; noise.frequency = 0.2f;
                FadeInOut(cloud, Color.white, Color.white, 0.15f, 0.7f, 0.9f);
                cloud.GetComponent<ParticleSystemRenderer>().maxParticleSize = 4f;
            }

            var mFlash = M("VfxShowcase/ParticleGlow", "CloudFlash", m =>
            {
                m.SetColor("_Color", new Color(0.18f, 0.23f, 0.48f)); m.SetFloat("_CoreSharpness", 1.5f); m.SetFloat("_CoreBoost", 0f); m.SetFloat("_Halo", 0.8f); m.SetFloat("_HaloFalloff", 1.5f); m.SetFloat("_WhiteCore", 0f);
            });
            var cloudFlash = SubPS("Cloud Flash", st, mFlash);
            {
                var main = cloudFlash.main; main.startLifetime = 0.35f; main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(2.5f, 4f);
                Burst(cloudFlash, 0f, 6);
                var sh = cloudFlash.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 2f; sh.scale = new Vector3(1f, 0.3f, 1f);
                FadeInOut(cloudFlash, Color.white, Color.white, 0f, 0.15f);
                var r = cloudFlash.GetComponent<ParticleSystemRenderer>(); r.maxParticleSize = 5f; r.sortingFudge = -100f;
            }

            var mRain = M("VfxShowcase/ParticleGlow", "RainStreak", m =>
            {
                m.SetColor("_Color", new Color(0.45f, 0.55f, 0.75f)); m.SetFloat("_CoreSharpness", 3f); m.SetFloat("_CoreBoost", 0.5f); m.SetFloat("_Halo", 0.1f); m.SetFloat("_WhiteCore", 0f);
            });
            var rain = PS("Rain", st, new Vector3(0, 8.5f, 0), mRain);
            {
                var main = rain.main;
                main.startLifetime = 0.8f; main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.03f);
                main.maxParticles = 450;
                var em = rain.emission; em.rateOverTime = 300f;
                var sh = rain.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(7.5f, 0.2f, 7.5f);
                Velocity(rain, new Vector3(0.6f, -15f, 0f));
                Stretch(rain, 0.045f);
                rain.GetComponent<ParticleSystemRenderer>().lengthScale = 1f;
                Collide(rain, 0f, 1f);
                var col = rain.collision; col.lifetimeLoss = 1f; col.quality = ParticleSystemCollisionQuality.Medium;
                var splash = SubPS("Rain Splash", rain.transform, mRain);
                var sm = splash.main; sm.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.35f); sm.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.4f); sm.startSize = 0.02f; sm.gravityModifier = 1f;
                Burst(splash, 0f, 3);
                Cone(splash, 40f, 0.02f);
                Stretch(splash, 0.05f);
                var subs = rain.subEmitters; subs.enabled = true;
                subs.AddSubEmitter(splash, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing, 0.3f);
                main.playOnAwake = true;
            }

            var mPuddle = M("VfxShowcase/LiquidSurface", "RainPuddle", m =>
            {
                m.SetColor("_ShallowColor", new Color(0.55f, 0.62f, 0.75f)); m.SetColor("_DeepColor", new Color(0.02f, 0.025f, 0.035f)); m.SetFloat("_Depth", 1f);
                m.SetFloat("_Rain", 1f); m.SetFloat("_RainScale", 0.32f); m.SetFloat("_Swell", 0.1f); m.SetFloat("_Refraction", 0.01f);
                m.SetFloat("_NormalStrength", 1.3f); m.SetFloat("_Smoothness", 0.97f); m.SetFloat("_ShoreFoam", 0f); m.SetFloat("_RaggedEdge", 1f);
            });
            NoShadows(Spawn("Rain Puddle", s_Disc, mPuddle, st, new Vector3(0, 0.012f, 0), new Vector3(4.6f, 1f, 4.6f)));

            var rodMesh = SaveAsset(MeshGen.Lathe(t => 0.05f + 0.16f * Mathf.Pow(1f - t, 8f), 5f, 24, 16), MeshDir + "/LightningRod.asset");
            Vector3 rodBase = new Vector3(1.7f, 0, -1.3f);
            Spawn("Lightning Rod", rodMesh, mMetal, st, rodBase, Vector3.one);
            var tip = Spawn("Rod Tip", s_Sphere, Emissive(new Color(0.5f, 0.8f, 1.6f), "RodTip"), st, rodBase + new Vector3(0, 5.05f, 0), Vector3.one * 0.22f);

            var mBolt = M("VfxShowcase/EnergyTrail", "LightningBolt", m =>
            {
                m.SetColor("_Color", new Color(1.3f, 1.6f, 3.2f)); m.SetFloat("_CorePower", 2.5f); m.SetFloat("_CoreBoost", 4f); m.SetFloat("_NoiseAmount", 0.15f); m.SetFloat("_NoiseScale", 3f); m.SetFloat("_HeadFade", 0.001f);
            });
            var boltRoot = new GameObject("Bolts").transform;
            boltRoot.SetParent(st, false);
            var bolts = new LineRenderer[6];
            for (int i = 0; i < bolts.Length; i++)
            {
                var lr = new GameObject(i == 0 ? "Main Bolt" : "Branch " + i).AddComponent<LineRenderer>();
                lr.transform.SetParent(boltRoot, false);
                lr.sharedMaterial = mBolt;
                lr.useWorldSpace = true;
                lr.textureMode = LineTextureMode.Stretch;
                lr.alignment = LineAlignment.View;
                lr.numCornerVertices = 2;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.widthCurve = i == 0 ? Curve(0f, 0.55f, 1f, 1f) : Curve(0f, 1f, 1f, 0.1f);
                lr.positionCount = 2;
                lr.enabled = false;
                bolts[i] = lr;
            }

            var mSpark = M("VfxShowcase/ParticleGlow", "StrikeSpark", m => { m.SetColor("_Color", new Color(2f, 2.4f, 3.5f)); });
            var mStrikeFlash = M("VfxShowcase/ParticleGlow", "StrikeFlash", m => { m.SetColor("_Color", new Color(2f, 2.5f, 4f)); m.SetFloat("_Halo", 1.4f); m.SetFloat("_Flare", 1.2f); });
            var mRing = M("VfxShowcase/Shockwave", "StrikeRing", m => { m.SetColor("_RimColor", new Color(0.8f, 1.2f, 2.4f)); m.SetFloat("_Strength", 0.05f); });
            var mScorch = M("VfxShowcase/ScorchMark", "StrikeScorch", m => { m.SetColor("_GlowColor", new Color(1.6f, 2.4f, 4f)); m.SetFloat("_GlowLife", 0.35f); });

            var impact = PS("Strike Impact", st, Vector3.zero, mSpark);
            {
                var main = impact.main; main.loop = false; main.playOnAwake = false; main.duration = 1f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 9f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
                main.gravityModifier = 1.2f;
                Burst(impact, 0f, 45);
                Cone(impact, 60f, 0.1f);
                Stretch(impact, 0.04f);
                Collide(impact, 0.4f, 0.3f);
                FadeInOut(impact, Color.white, new Color(0.6f, 0.75f, 1f), 0f, 0.6f);
            }
            var flash = SubPS("Strike Flash", impact.transform, mStrikeFlash);
            {
                var fm = flash.main; fm.startLifetime = 0.18f; fm.startSpeed = 0f; fm.startSize = 2.4f;
                Burst(flash, 0f, 1);
                var fsh = flash.shape; fsh.enabled = false;
                flash.transform.localPosition = new Vector3(0, 0.5f, 0);
                FadeInOut(flash, Color.white, Color.white, 0f, 0.15f);
                flash.GetComponent<ParticleSystemRenderer>().maxParticleSize = 4f;
            }
            var ring = SubPS("Strike Ring", impact.transform, mRing);
            {
                var rm = ring.main; rm.startLifetime = 0.5f; rm.startSpeed = 0f; rm.startSize = 5f;
                Burst(ring, 0f, 1);
                var rsh = ring.shape; rsh.enabled = false;
                ring.transform.localPosition = new Vector3(0, 0.05f, 0);
                var sol = ring.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, EaseOut(0.1f, 1f));
                var r = ring.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.HorizontalBillboard; r.maxParticleSize = 4f;
            }
            var scorch = SubPS("Strike Scorch", impact.transform, mScorch);
            {
                var sm = scorch.main; sm.startLifetime = 4f; sm.startSpeed = 0f; sm.startSize = 1.6f;
                sm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                Burst(scorch, 0f, 1);
                var ssh = scorch.shape; ssh.enabled = false;
                scorch.transform.localPosition = new Vector3(0, 0.03f, 0);
                var r = scorch.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.HorizontalBillboard; r.maxParticleSize = 3f;
            }

            var flashLight = AddPointLight(st, new Vector3(0, 2f, 0), new Color(0.65f, 0.78f, 1f), 18f, 0f);
            AddPointLight(st, new Vector3(0, 7.5f, 0), new Color(0.3f, 0.4f, 0.8f), 10f, 1.2f);

            var cloudCenter = new GameObject("Bolt Origin").transform;
            cloudCenter.SetParent(st, false);
            cloudCenter.localPosition = new Vector3(0, 8.3f, 0);

            var storm = st.gameObject.AddComponent<VfxLightning>();
            storm.cloudCenter = cloudCenter;
            storm.cloudRadius = 2.6f;
            storm.rod = tip.transform;
            storm.groundRadius = 3.6f;
            storm.bolts = bolts;
            storm.impact = impact;
            storm.cloudFlash = cloudFlash;
            storm.flashLight = flashLight;
        }

        // ---------------------------------------------------------------- Arcane teleport

        static void BuildTeleport(Transform st, Material mStone, Mesh tube)
        {
            const float loop = 7f;
            const float figHeight = 2.25f;
            Spawn("Teleport Dais", s_Plinth, mStone, st, Vector3.zero, new Vector3(1.6f, 0.25f, 1.6f));

            var figMesh = SaveAsset(FigureMesh(), MeshDir + "/TeleportFigure.asset");
            var mFig = M("VfxShowcase/Dissolve", "TeleportFigure", m => { m.SetFloat("_Height", figHeight); m.SetFloat("_NoiseAmp", 0.22f); m.SetFloat("_EdgeWidth", 0.08f); });
            var fig = Spawn("Robed Figure", figMesh, mFig, st, new Vector3(0, 0.25f, 0), Vector3.one);

            var mCircle = M("VfxShowcase/MagicCircle", "TeleportCircle", m =>
            {
                m.SetColor("_Color", new Color(0.4f, 1.4f, 2.6f)); m.SetColor("_AccentColor", new Color(1.5f, 2.4f, 3f)); m.SetFloat("_StarPoints", 8f); m.SetFloat("_RotateSpeed", 0.15f);
            });
            var circle = Spawn("Teleport Circle", s_Quad, mCircle, st, new Vector3(0, 0.27f, 0), Vector3.one * 3.1f);
            circle.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            NoShadows(circle);
            var mBeam = M("VfxShowcase/EnergyColumn", "TeleportBeam", m =>
            {
                m.SetColor("_ColorA", new Color(0.3f, 1f, 1.6f)); m.SetColor("_ColorB", new Color(1.2f, 2.2f, 2.8f)); m.SetFloat("_Intensity", 0f);
                m.SetFloat("_ScrollSpeed", 3f); m.SetFloat("_FacingPower", 1.6f); m.SetFloat("_Contrast", 2f); m.SetVector("_StreakScale", new Vector4(3f, 0.3f, 0, 0));
            });
            var beam = Spawn("Teleport Beam", tube, mBeam, st, new Vector3(0, 0.25f, 0), new Vector3(0.75f, 8f, 0.75f));
            NoShadows(beam);

            var root = PS("Teleport", st, Vector3.zero, null);
            {
                var main = root.main; main.duration = loop;
                var em = root.emission; em.enabled = false;
                var sh = root.shape; sh.enabled = false;
                root.GetComponent<ParticleSystemRenderer>().enabled = false;
            }
            var rt = root.transform;

            var mMote = M("VfxShowcase/ParticleGlow", "TeleportMote", m => { m.SetColor("_Color", new Color(1f, 2.4f, 3.2f)); m.SetFloat("_Twinkle", 0.5f); m.SetFloat("_WhiteCore", 0.8f); });
            var motes = PS("Dissolve Motes", st, new Vector3(0, 0.3f, 0), mMote);
            {
                var main = motes.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.7f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.45f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.07f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.6f, 0.95f, 1f), Color.white);
                main.maxParticles = 700;
                var em = motes.emission; em.rateOverTime = 0f;
                var sh = motes.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.4f; sh.radiusThickness = 0.15f; sh.rotation = new Vector3(-90f, 0, 0);
                Velocity(motes, new Vector3(0, 0.9f, 0));
                var noise = motes.noise; noise.enabled = true; noise.strength = 0.5f; noise.frequency = 1.2f;
                FadeInOut(motes, Color.white, Color.white, 0.05f, 0.55f);
            }

            var mSpark = M("VfxShowcase/ParticleGlow", "TeleportSpark", m => { m.SetColor("_Color", new Color(1.2f, 2.6f, 3.4f)); });
            var beamSparks = PS("Beam Sparks", rt, new Vector3(0, 0.3f, 0), mSpark);
            {
                var main = beamSparks.main; main.duration = loop;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 11f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
                Burst(beamSparks, 2.65f, 90);
                Cone(beamSparks, 7f, 0.45f);
                Stretch(beamSparks, 0.05f);
                Drag(beamSparks, 0.8f);
                FadeInOut(beamSparks, Color.white, new Color(0.5f, 0.9f, 1f), 0f, 0.6f);
            }
            var mWave = M("VfxShowcase/Shockwave", "ArrivalWave", m => { m.SetColor("_RimColor", new Color(0.6f, 1.6f, 2.6f)); m.SetFloat("_Strength", 0.05f); });
            var wave = PS("Arrival Wave", rt, new Vector3(0, 0.3f, 0), mWave);
            {
                var main = wave.main; main.duration = loop; main.startLifetime = 0.8f; main.startSpeed = 0f; main.startSize = 7f;
                Burst(wave, 3.7f, 1);
                var sh = wave.shape; sh.enabled = false;
                var sol = wave.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, EaseOut(0.1f, 1f));
                var r = wave.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.HorizontalBillboard; r.maxParticleSize = 4f;
            }
            var arrival = PS("Arrival Burst", rt, new Vector3(0, 1.2f, 0), mMote);
            {
                var main = arrival.main; main.duration = loop;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 3f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
                Burst(arrival, 3.65f, 60);
                var sh = arrival.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.6f; sh.scale = new Vector3(1f, 1.6f, 1f);
                Drag(arrival, 2f);
                FadeInOut(arrival, Color.white, Color.white, 0f, 0.5f);
            }

            var tp = fig.AddComponent<VfxTeleport>();
            tp.target = fig.GetComponent<MeshRenderer>();
            tp.sync = root;
            tp.period = loop;
            tp.progress = Curve(0f, 0f, 1f, 0f, 2.6f, 1f, 3.7f, 1f, 5.4f, 0f, loop, 0f);
            tp.height = figHeight;
            tp.noiseAmp = 0.22f;
            tp.edgeWidth = 0.08f;
            tp.edgeEmitter = motes;
            tp.radiusAtHeight = Curve(0f, 0.55f, 0.07f, 0.48f, 0.25f, 0.36f, 0.45f, 0.28f, 0.62f, 0.33f, 0.7f, 0.5f, 0.76f, 0.3f, 0.86f, 0.24f, 0.95f, 0.15f, 1f, 0.05f);

            var beamPulse = beam.AddComponent<VfxPulse>();
            beamPulse.sync = root; beamPulse.targetRenderer = beam.GetComponent<MeshRenderer>(); beamPulse.propertyBase = 0f; beamPulse.propertyScale = 1.1f;
            beamPulse.curve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(2.5f, 0f), new Keyframe(2.68f, 1f), new Keyframe(3.2f, 0.25f), new Keyframe(3.6f, 0.6f), new Keyframe(4.4f, 0f), new Keyframe(loop, 0f));
            var circlePulse = circle.AddComponent<VfxPulse>();
            circlePulse.sync = root; circlePulse.targetRenderer = circle.GetComponent<MeshRenderer>(); circlePulse.propertyBase = 0.4f; circlePulse.propertyScale = 2.4f;
            circlePulse.curve = new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(1f, 0.3f), new Keyframe(2.65f, 1f), new Keyframe(4f, 0.6f), new Keyframe(5.4f, 0.2f), new Keyframe(loop, 0.1f));
            var light = AddPointLight(st, new Vector3(0, 1.6f, 0.4f), new Color(0.45f, 0.85f, 1f), 10f, 0f);
            var lightPulse = light.gameObject.AddComponent<VfxPulse>();
            lightPulse.sync = root; lightPulse.targetLight = light; lightPulse.lightIntensity = 14f;
            lightPulse.curve = new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(1f, 0.15f), new Keyframe(2.6f, 0.4f), new Keyframe(2.7f, 1f), new Keyframe(3.3f, 0.3f), new Keyframe(5.4f, 0.3f), new Keyframe(loop, 0.1f));
        }

        /// <summary>A hooded, robed figure with arms raised mid-spell, as one mesh (base at y = 0, ~2.2 m tall).</summary>
        static Mesh FigureMesh()
        {
            var robeCurve = new AnimationCurve(new Keyframe(0f, 0.52f), new Keyframe(0.08f, 0.46f), new Keyframe(0.3f, 0.34f), new Keyframe(0.58f, 0.26f),
                                               new Keyframe(0.8f, 0.3f), new Keyframe(0.9f, 0.34f), new Keyframe(0.97f, 0.2f), new Keyframe(1f, 0.09f));
            var robe = MeshGen.Lathe(t => robeCurve.Evaluate(t), 1.75f, 48, 48);
            var capsule = MeshGen.Capsule(12, 16);
            var parts = new List<CombineInstance>
            {
                new CombineInstance { mesh = robe, transform = Matrix4x4.identity },
                new CombineInstance { mesh = s_Sphere, transform = Matrix4x4.TRS(new Vector3(0, 1.9f, 0.02f), Quaternion.identity, Vector3.one * 0.32f) },
                new CombineInstance { mesh = s_Sphere, transform = Matrix4x4.TRS(new Vector3(0, 1.94f, -0.04f), Quaternion.Euler(-12f, 0, 0), new Vector3(0.44f, 0.52f, 0.47f)) },
                new CombineInstance { mesh = s_Sphere, transform = Matrix4x4.TRS(new Vector3(0, 1.7f, -0.05f), Quaternion.identity, new Vector3(0.72f, 0.26f, 0.5f)) },
            };
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 shoulder = new Vector3(side * 0.3f, 1.62f, 0f);
                Vector3 dir = new Vector3(side * 0.5f, 0.38f, 0.78f).normalized;
                const float len = 0.64f;
                var rot = Quaternion.FromToRotation(Vector3.up, dir);
                parts.Add(new CombineInstance { mesh = capsule, transform = Matrix4x4.TRS(shoulder + dir * len * 0.5f, rot, new Vector3(0.19f, len * 0.5f, 0.19f)) });
                parts.Add(new CombineInstance { mesh = s_Sphere, transform = Matrix4x4.TRS(shoulder + dir * (len + 0.04f), Quaternion.identity, Vector3.one * 0.15f) });
            }
            var mesh = new Mesh { name = "TeleportFigure", indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---------------------------------------------------------------- Toxic cauldron

        static void BuildCauldron(Transform st, Material mMetal, Material mRock, Material mWood)
        {
            const float potBase = 0.45f, potHeight = 1.15f;
            var potCurve = new AnimationCurve(new Keyframe(0f, 0.32f), new Keyframe(0.12f, 0.68f), new Keyframe(0.45f, 0.92f), new Keyframe(0.78f, 0.82f),
                                              new Keyframe(0.9f, 0.72f), new Keyframe(0.95f, 0.76f), new Keyframe(1f, 0.8f));
            var pot = SaveAsset(MeshGen.Lathe(t => potCurve.Evaluate(t), potHeight, 40, 64), MeshDir + "/CauldronPot.asset");
            var rim = SaveAsset(MeshGen.Torus(1f, 0.06f, 96, 12), MeshDir + "/CauldronRim.asset");
            var mIron = SaveAsset(LitMat(new Color(0.045f, 0.045f, 0.05f), 0.85f, 0.5f), MatDir + "/CauldronIron.mat");
            mIron.SetFloat("_Cull", 0f);
            Spawn("Cauldron", pot, mIron, st, new Vector3(0, potBase, 0), Vector3.one);
            Spawn("Cauldron Rim", rim, mIron, st, new Vector3(0, potBase + potHeight, 0), Vector3.one * 0.8f);
            var capsule = SaveAsset(MeshGen.Capsule(8, 12), MeshDir + "/Capsule.asset");
            for (int k = 0; k < 3; k++)
            {
                float a = k * 120f + 30f;
                var leg = Spawn("Leg", capsule, mIron, st, Quaternion.Euler(0, a, 0) * new Vector3(0.52f, 0.28f, 0), new Vector3(0.11f, 0.3f, 0.11f));
                leg.transform.localRotation = Quaternion.Euler(0, a, 0) * Quaternion.Euler(0, 0, 14f);
            }
            for (int i = 0; i < 4; i++)
            {
                float a = i * 45f + 10f;
                var log = Spawn("Log", s_Cylinder, mWood, st, new Vector3(0, 0.1f, 0), new Vector3(0.14f, 1.3f, 0.14f));
                log.transform.localRotation = Quaternion.Euler(0, a, 90f);
            }
            var rnd = new System.Random(3);
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f + (float)rnd.NextDouble() * 0.4f;
                float s = 0.22f + (float)rnd.NextDouble() * 0.2f;
                Spawn("Stone", s_Sphere, mRock, st, new Vector3(Mathf.Cos(a) * 1.25f, s * 0.25f, Mathf.Sin(a) * 1.25f), new Vector3(s * 1.4f, s, s * 1.2f));
            }

            float liquidY = potBase + potHeight * 0.86f;
            var mBrew = M("VfxShowcase/LiquidSurface", "ToxicBrew", m =>
            {
                m.SetColor("_ShallowColor", new Color(0.3f, 1f, 0.2f)); m.SetColor("_DeepColor", new Color(0.02f, 0.1f, 0.01f)); m.SetFloat("_Depth", 0.2f);
                m.SetColor("_Emission", new Color(0.12f, 0.85f, 0.06f)); m.SetColor("_FoamColor", new Color(0.7f, 2.2f, 0.35f));
                m.SetFloat("_Boil", 1f); m.SetFloat("_BoilScale", 3.2f); m.SetFloat("_Swell", 0.5f); m.SetFloat("_Refraction", 0.01f); m.SetFloat("_Smoothness", 0.85f);
            });
            NoShadows(Spawn("Brew", s_Disc, mBrew, st, new Vector3(0, liquidY, 0), new Vector3(0.76f, 1f, 0.76f)));

            var mFire = M("VfxShowcase/ParticleFlame", "WitchFire", m =>
            {
                m.SetFloat("_Intensity", 1.6f); m.SetFloat("_Additive", 0.85f); m.SetFloat("_TintStrength", 1f); m.SetColor("_TintColor", new Color(0.45f, 2.6f, 0.5f));
            });
            var fire = PS("Witch Fire", st, new Vector3(0, 0.12f, 0), mFire);
            {
                var main = fire.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
                main.startSize3D = true;
                main.startSizeX = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
                main.startSizeY = new ParticleSystem.MinMaxCurve(0.55f, 0.85f);
                main.startSizeZ = 1f;
                var em = fire.emission; em.rateOverTime = 45f;
                Cone(fire, 12f, 0.55f);
                var noise = fire.noise; noise.enabled = true; noise.strength = 0.3f; noise.frequency = 1.4f;
                FadeInOut(fire, Color.white, Color.white, 0.1f, 0.6f);
            }

            var mBubble = M("VfxShowcase/Bubble", "ToxicBubble", m => { m.SetColor("_Tint", new Color(0.3f, 1.8f, 0.25f)); m.SetFloat("_Glow", 0.35f); m.SetFloat("_Film", 0.9f); });
            var mDrop = M("VfxShowcase/ParticleGlow", "ToxicDrop", m => { m.SetColor("_Color", new Color(0.6f, 3f, 0.4f)); m.SetFloat("_WhiteCore", 0.4f); });
            var bubbles = PS("Bubbles", st, new Vector3(0, liquidY + 0.02f, 0), mBubble);
            {
                var main = bubbles.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.6f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.28f);
                main.maxParticles = 40;
                var em = bubbles.emission; em.rateOverTime = 9f;
                var sh = bubbles.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.58f; sh.rotation = new Vector3(-90f, 0, 0);
                Velocity(bubbles, new Vector3(0, 0.1f, 0));
                var sol = bubbles.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.2f, 0.85f, 1f, 1f, 1.12f));
                var r = bubbles.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = s_Sphere; r.alignment = ParticleSystemRenderSpace.World;
                r.SetActiveVertexStreams(MeshStreams);

                var pop = SubPS("Bubble Pop", bubbles.transform, mDrop);
                var pm = pop.main;
                pm.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
                pm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.7f);
                pm.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.05f);
                pm.gravityModifier = 1f;
                Burst(pop, 0f, 7);
                Cone(pop, 55f, 0.05f);
                FadeInOut(pop, Color.white, Color.white, 0f, 0.6f);
                var subs = bubbles.subEmitters; subs.enabled = true;
                subs.AddSubEmitter(pop, ParticleSystemSubEmitterType.Death, ParticleSystemSubEmitterProperties.InheritNothing);
                main.playOnAwake = true;
            }

            var mVapour = M("VfxShowcase/ParticleSmoke", "ToxicVapour", m =>
            {
                m.SetColor("_Color", new Color(0.25f, 0.6f, 0.2f, 0.6f)); m.SetColor("_GlowColor", new Color(0.6f, 2.4f, 0.3f)); m.SetFloat("_GlowAgeFade", 0.6f); m.SetFloat("_Emission", 0.4f); m.SetFloat("_Density", 1f);
            });
            var vapour = PS("Rising Vapour", st, new Vector3(0, liquidY, 0), mVapour);
            {
                var main = vapour.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                var em = vapour.emission; em.rateOverTime = 6f;
                Cone(vapour, 15f, 0.5f);
                var sol = vapour.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.6f, 1f, 2f));
                var noise = vapour.noise; noise.enabled = true; noise.strength = 0.2f; noise.frequency = 0.5f;
                FadeInOut(vapour, Color.white, Color.white, 0.15f, 0.5f, 0.65f);
                vapour.GetComponent<ParticleSystemRenderer>().maxParticleSize = 2f;
            }
            var spill = PS("Spilling Vapour", st, new Vector3(0, potBase + potHeight + 0.05f, 0), mVapour);
            {
                var main = spill.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 7f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.gravityModifier = 0.035f;
                var em = spill.emission; em.rateOverTime = 5f;
                var sh = spill.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.85f; sh.radiusThickness = 0f; sh.rotation = new Vector3(-90f, 0, 0);
                Drag(spill, 0.35f);
                Collide(spill, 0f, 0.4f);
                var col = spill.collision; col.lifetimeLoss = 0f; col.radiusScale = 0.3f;
                var sol = spill.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.6f, 1f, 3f));
                FadeInOut(spill, Color.white, Color.white, 0.1f, 0.55f, 0.55f);
                var r = spill.GetComponent<ParticleSystemRenderer>(); r.maxParticleSize = 3f; r.sortingFudge = 10f;
            }
            var mSparkle = M("VfxShowcase/ParticleGlow", "ToxicSparkle", m => { m.SetColor("_Color", new Color(0.8f, 2.8f, 0.5f)); m.SetFloat("_Twinkle", 1f); m.SetFloat("_TwinkleSpeed", 5f); });
            var sparkle = PS("Toxic Sparkles", st, new Vector3(0, liquidY, 0), mSparkle);
            {
                var main = sparkle.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 3f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.05f);
                var em = sparkle.emission; em.rateOverTime = 12f;
                Cone(sparkle, 22f, 0.5f);
                var noise = sparkle.noise; noise.enabled = true; noise.strength = 0.4f; noise.frequency = 1f;
                FadeInOut(sparkle, Color.white, Color.white, 0.1f, 0.6f);
            }
            AddPointLight(st, new Vector3(0, liquidY + 0.7f, 0), new Color(0.4f, 1f, 0.3f), 8f, 4f, flicker: true);
            AddPointLight(st, new Vector3(0, 0.3f, 0.9f), new Color(0.35f, 1f, 0.3f), 4f, 2f, flicker: true);
        }

        // ---------------------------------------------------------------- Blade storm

        static void BuildBladeStorm(Transform st, Material mStone, Material mMetal)
        {
            var arc = SaveAsset(ArcMesh(170f, 0.55f, 1f, 48), MeshDir + "/SlashArc.asset");
            Spawn("Blade Plinth", s_Plinth, mStone, st, Vector3.zero, new Vector3(1.15f, 0.45f, 1.15f));
            var mCircle = M("VfxShowcase/MagicCircle", "BladeCircle", m =>
            {
                m.SetColor("_Color", new Color(1.4f, 0.4f, 2.4f)); m.SetColor("_AccentColor", new Color(2.6f, 1.4f, 3f)); m.SetFloat("_StarPoints", 7f); m.SetFloat("_RotateSpeed", -0.2f); m.SetFloat("_Intensity", 0.8f);
            });
            var circle = Spawn("Blade Circle", s_Quad, mCircle, st, new Vector3(0, 0.02f, 0), Vector3.one * 6.5f);
            circle.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            NoShadows(circle);
            var mCracks = M("VfxShowcase/ScorchMark", "BladeCracks", m => { m.SetColor("_GlowColor", new Color(1.6f, 0.4f, 3f)); m.SetFloat("_Darkness", 0.8f); });
            var cracks = Spawn("Cracked Ground", s_Quad, mCracks, st, new Vector3(0, 0.015f, 0), Vector3.one * 4.2f);
            cracks.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            NoShadows(cracks);

            var mBlade = M("VfxShowcase/IceShard", "BladeCrystal", m =>
            {
                m.SetFloat("_Static", 1f); m.SetColor("_Tint", new Color(0.9f, 0.65f, 1.2f)); m.SetColor("_RimColor", new Color(1.8f, 0.6f, 3f));
                m.SetColor("_FrostColor", new Color(0.35f, 0.08f, 0.6f)); m.SetColor("_EdgeColor", new Color(2.5f, 1f, 4f));
            });
            var sword = new GameObject("Crystal Sword").transform;
            sword.SetParent(st, false);
            sword.localPosition = new Vector3(0, 2.3f, 0);
            AddSpinner(sword.gameObject, new Vector3(0, 110f, 0), 0.18f);
            var blade = Spawn("Blade", s_Gem, mBlade, sword, new Vector3(0, 0.1f, 0), new Vector3(0.62f, 1.75f, 0.17f));
            blade.transform.localRotation = Quaternion.Euler(180f, 0, 0);
            Spawn("Guard", s_Cube, mMetal, sword, new Vector3(0, 0.56f, 0), new Vector3(0.9f, 0.09f, 0.2f));
            Spawn("Guard Gem", s_Sphere, Emissive(new Color(2f, 0.6f, 3.2f), "GuardGem"), sword, new Vector3(0, 0.56f, 0), new Vector3(0.14f, 0.14f, 0.24f));
            Spawn("Grip", s_Cylinder, mMetal, sword, new Vector3(0, 0.78f, 0), new Vector3(0.09f, 0.4f, 0.09f));
            Spawn("Pommel", s_Sphere, Emissive(new Color(2f, 0.6f, 3.2f), "Pommel"), sword, new Vector3(0, 1.03f, 0), Vector3.one * 0.16f);

            var orbit = new GameObject("Orbiting Shards").transform;
            orbit.SetParent(st, false);
            orbit.localPosition = new Vector3(0, 2.1f, 0);
            AddSpinner(orbit.gameObject, new Vector3(0, -45f, 0), 0f);
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f * Mathf.PI * 2f;
                var shard = Spawn("Shard", s_Gem, mBlade, orbit, new Vector3(Mathf.Cos(a) * 2.1f, Mathf.Sin(a * 2f) * 0.35f, Mathf.Sin(a) * 2.1f), new Vector3(0.14f, 0.42f, 0.14f));
                shard.transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 25f);
            }

            var mSlash = M("VfxShowcase/SlashArc", "Slash", m => { m.SetColor("_Color", new Color(3f, 2.1f, 4f)); m.SetFloat("_Thickness", 0.9f); m.SetFloat("_EdgeBoost", 3.5f); });
            var slashes = PS("Slashes", st, new Vector3(0, 2.2f, 0), mSlash);
            {
                var main = slashes.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.65f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(2.3f, 3.5f);
                main.startRotation3D = true;
                main.startRotationX = new ParticleSystem.MinMaxCurve(0f, 6.28f); main.startRotationY = new ParticleSystem.MinMaxCurve(0f, 6.28f); main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.45f, 1f), new Color(0.45f, 0.85f, 1f));
                main.maxParticles = 24;
                var em = slashes.emission; em.rateOverTime = 12f;
                var sh = slashes.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.25f;
                var r = slashes.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = arc; r.alignment = ParticleSystemRenderSpace.World;
                r.SetActiveVertexStreams(MeshStreams);
                r.maxParticleSize = 10f;
            }
            var mSpark = M("VfxShowcase/ParticleGlow", "BladeSpark", m => { m.SetColor("_Color", new Color(2.4f, 1.4f, 3.2f)); });
            var sparks = PS("Blade Sparks", st, new Vector3(0, 2.2f, 0), mSpark);
            {
                var main = sparks.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.05f);
                main.startColor = new ParticleSystem.MinMaxGradient(Color.white, new Color(0.85f, 0.6f, 1f));
                main.gravityModifier = 0.3f;
                var em = sparks.emission; em.rateOverTime = 75f;
                var sh = sparks.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 1.5f; sh.radiusThickness = 0f;
                Stretch(sparks, 0.05f);
                Drag(sparks, 1.2f);
                FadeInOut(sparks, Color.white, Color.white, 0f, 0.5f);
            }
            var mFlash = M("VfxShowcase/ParticleGlow", "BladeFlash", m => { m.SetColor("_Color", new Color(2.2f, 1.6f, 3f)); m.SetFloat("_Flare", 1.6f); m.SetFloat("_CoreSharpness", 8f); });
            var flashes = PS("Hit Flashes", st, new Vector3(0, 2.2f, 0), mFlash);
            {
                var main = flashes.main;
                main.startLifetime = 0.14f; main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, 0.8f);
                var em = flashes.emission; em.rateOverTime = 7f;
                var sh = flashes.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 1.8f; sh.radiusThickness = 0f;
                FadeInOut(flashes, Color.white, Color.white, 0f, 0.3f);
            }
            var mDust = M("VfxShowcase/ParticleSmoke", "BladeDust", m =>
            {
                m.SetColor("_Color", new Color(0.3f, 0.22f, 0.36f, 0.5f)); m.SetColor("_GlowColor", new Color(0.8f, 0.2f, 1.4f)); m.SetFloat("_GlowAgeFade", 1f); m.SetFloat("_Emission", 0.3f);
            });
            var dust = PS("Whirling Dust", st, new Vector3(0, 0.3f, 0), mDust);
            {
                var main = dust.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(1f, 1.8f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.prewarm = true;
                var em = dust.emission; em.rateOverTime = 3f;
                var sh = dust.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 2.6f; sh.radiusThickness = 0.3f; sh.rotation = new Vector3(-90f, 0, 0);
                var vol = dust.velocityOverLifetime; vol.enabled = true; vol.space = ParticleSystemSimulationSpace.Local;
                vol.x = new ParticleSystem.MinMaxCurve(0f); vol.y = new ParticleSystem.MinMaxCurve(0.1f); vol.z = new ParticleSystem.MinMaxCurve(0f);
                vol.orbitalX = new ParticleSystem.MinMaxCurve(0f); vol.orbitalY = new ParticleSystem.MinMaxCurve(0.5f); vol.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
                FadeInOut(dust, Color.white, Color.white, 0.2f, 0.6f, 0.45f);
                dust.GetComponent<ParticleSystemRenderer>().maxParticleSize = 2f;
            }
            var light = AddPointLight(st, new Vector3(0, 2.2f, 0.6f), new Color(0.75f, 0.45f, 1f), 9f, 5f, flicker: true);
            var flicker = light.GetComponent<ShaderShowcase.ShowcaseLightFlicker>();
            flicker.mode = ShaderShowcase.ShowcaseLightFlicker.Mode.Electric;
            flicker.speed = 22f;
            flicker.amount = 0.45f;
        }

        /// <summary>Crescent ribbon in the XY plane: uv.x along the arc (0 tail .. 1 head), uv.y across (0 inner .. 1 outer).</summary>
        static Mesh ArcMesh(float sweepDeg, float inner, float outer, int segs)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            float sweep = sweepDeg * Mathf.Deg2Rad;
            for (int i = 0; i <= segs; i++)
            {
                float u = (float)i / segs;
                float a = -sweep * 0.5f + sweep * u;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                v.Add(dir * inner); n.Add(Vector3.back); uv.Add(new Vector2(u, 0f));
                v.Add(dir * outer); n.Add(Vector3.back); uv.Add(new Vector2(u, 1f));
            }
            for (int i = 0; i < segs; i++)
            {
                int a = i * 2;
                tris.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 });
            }
            var m = new Mesh { name = "SlashArc" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
