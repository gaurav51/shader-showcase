using System.Collections;
using System.Collections.Generic;
using System.IO;
using ShaderShowcase;
using UnityEngine;
using UnityEngine.UI;

namespace VfxShowcase
{
    /// <summary>
    /// Records a vertical (9:16) highlight reel of the VFX scene for YouTube Shorts / Instagram Reels.
    /// Add it in Play mode; it flies the camera through a shot list at a locked frame rate, overlays
    /// captions and writes numbered JPG frames that ffmpeg turns into a video.
    /// </summary>
    public class VfxShortsRecorder : MonoBehaviour
    {
        [System.Serializable]
        public class Shot
        {
            public string exhibit;            // exhibit title; empty = overview crane shot
            public float duration = 3f;
            public float yawFrom = -12f, yawTo = 12f;
            public float distScaleFrom = 1f, distScaleTo = 0.85f;
            public float pitchFrom = 8f, pitchTo = 4f;
            public float lift;                // extra look-at height
            public string caption, subtitle;
            public bool syncStrike;           // start so the orbital strike fires early in the shot
        }

        public int width = 1080, height = 1920, fps = 30;
        public float fieldOfView = 58f;
        public string outputDir;
        public List<Shot> shots = new List<Shot>();

        public static int FramesWritten;
        public static bool Done;
        public static string Status = "idle";

        Camera _cam;
        RenderTexture _rt;
        Texture2D _readback;
        Text _title, _sub;
        CanvasGroup _group;

        public static List<Shot> DefaultShots()
        {
            return new List<Shot>
            {
                new Shot { exhibit = "Orbital Strike", duration = 3.8f, syncStrike = true, yawFrom = -14f, yawTo = 6f, distScaleFrom = 1.2f, distScaleTo = 1.0f, pitchFrom = 4f, pitchTo = 0f, lift = 3f,
                           caption = "I built 25 VFX in Unity", subtitle = "no textures · all hand-written shaders" },
                new Shot { exhibit = "Singularity", duration = 3.2f, caption = "Black hole", subtitle = "bends the light behind it" },
                new Shot { exhibit = "Volcano", duration = 3.2f, yawFrom = 18f, yawTo = -6f, caption = "Volcano", subtitle = "lava bombs that splash on impact" },
                new Shot { exhibit = "Abyssal Jellies", duration = 3.2f, pitchFrom = -2f, pitchTo = -6f, lift = 0.6f, caption = "Jellyfish", subtitle = "they actually swim" },
                new Shot { exhibit = "Lightning Storm", duration = 3.0f, caption = "Lightning", subtitle = "new forked bolts every strike" },
                new Shot { exhibit = "Rift Portal", duration = 3.0f, yawFrom = -20f, yawTo = 0f, distScaleFrom = 1.1f, distScaleTo = 0.8f, caption = "Rift portal", subtitle = "swirls the world behind it" },
                new Shot { exhibit = "Star Forge", duration = 3.0f, yawFrom = 10f, yawTo = -10f, caption = "A tiny sun", subtitle = "boiling surface + plasma loops" },
                new Shot { exhibit = "Arcane Teleport", duration = 3.4f, caption = "Teleport", subtitle = "dissolve shader with a hot edge" },
                new Shot { exhibit = "Aurora Shrine", duration = 3.0f, yawFrom = -8f, yawTo = 8f, caption = "Aurora", subtitle = "layered light curtains" },
                new Shot { exhibit = "Fire Tornado", duration = 2.6f, caption = "Fire tornado", subtitle = null },
                new Shot { exhibit = "Sakura Spirit Tree", duration = 2.8f, yawFrom = 14f, yawTo = -4f, caption = "Spirit tree", subtitle = "petals fall and pile up" },
                new Shot { exhibit = "Holo Globe", duration = 2.6f, caption = "Holo globe", subtitle = null },
                new Shot { exhibit = "", duration = 4.6f, caption = "Free & open source", subtitle = "link in bio\ngithub.com/gaurav51/shader-showcase" },
            };
        }

        public static VfxShortsRecorder Begin(string outputDir)
        {
            var go = new GameObject("Shorts Recorder");
            var rec = go.AddComponent<VfxShortsRecorder>();
            rec.outputDir = outputDir;
            rec.shots = DefaultShots();
            return rec;
        }

        IEnumerator Start()
        {
            FramesWritten = 0; Done = false; Status = "starting";
            Directory.CreateDirectory(outputDir);
            foreach (var f in Directory.GetFiles(outputDir, "frame_*.jpg")) File.Delete(f);

            Application.runInBackground = true;
            var camGo = GameObject.Find("Showcase Camera");
            _cam = camGo != null ? camGo.GetComponent<Camera>() : Camera.main;
            var driver = _cam.GetComponent<ShowcaseCamera>();
            if (driver != null) driver.enabled = false;

            _rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            _readback = new Texture2D(width, height, TextureFormat.RGB24, false);
            _cam.targetTexture = _rt;
            float oldFov = _cam.fieldOfView;
            _cam.fieldOfView = fieldOfView;
            BuildOverlay();

            var exhibits = new Dictionary<string, ShowcaseExhibit>();
            foreach (var e in FindObjectsByType<ShowcaseExhibit>(FindObjectsSortMode.None)) exhibits[e.title] = e;

            Time.captureFramerate = fps;
            float dt = 1f / fps;
            for (int s = 0; s < shots.Count; s++)
            {
                var shot = shots[s];
                ShowcaseExhibit ex = null;
                if (!string.IsNullOrEmpty(shot.exhibit)) exhibits.TryGetValue(shot.exhibit, out ex);
                if (!string.IsNullOrEmpty(shot.exhibit) && ex == null) { Debug.LogWarning("Shorts: no exhibit " + shot.exhibit); continue; }

                if (shot.syncStrike)
                {
                    var strike = FindFirstObjectByType<VfxLaserStrike>();
                    if (strike != null)
                    {
                        // Burn frames (unrecorded) until the strike is ~0.8 s from firing.
                        float want = strike.chargeTime - 0.8f;
                        int guard = 0;
                        while (PhaseGap(Time.time - want, strike.period) > dt * 1.5f && guard++ < 1000)
                        {
                            Pose(shot, ex, 0f);
                            yield return null;
                        }
                    }
                }

                _title.text = shot.caption ?? "";
                _sub.text = shot.subtitle ?? "";
                int frames = Mathf.RoundToInt(shot.duration * fps);
                for (int f = 0; f < frames; f++)
                {
                    float u = (f + 0.5f) / frames;
                    Pose(shot, ex, u);
                    float tIn = f * dt, tOut = (frames - f) * dt;
                    _group.alpha = Mathf.Clamp01(Mathf.Min((tIn - 0.15f) / 0.3f, s == shots.Count - 1 ? 1f : tOut / 0.25f));
                    var rt = _title.rectTransform; // slight upward drift as the caption appears
                    rt.anchoredPosition = new Vector2(0f, Mathf.Lerp(-18f, 0f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((tIn - 0.15f) / 0.4f))));

                    yield return new WaitForEndOfFrame();
                    var prev = RenderTexture.active;
                    RenderTexture.active = _rt;
                    _readback.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                    _readback.Apply(false);
                    RenderTexture.active = prev;
                    File.WriteAllBytes(Path.Combine(outputDir, string.Format("frame_{0:D5}.jpg", FramesWritten)), _readback.EncodeToJPG(94));
                    FramesWritten++;
                    Status = "shot " + (s + 1) + "/" + shots.Count + " frame " + FramesWritten;
                }
            }

            Time.captureFramerate = 0;
            _cam.targetTexture = null;
            _cam.fieldOfView = oldFov;
            Destroy(_group.transform.root.gameObject);
            _rt.Release();
            Status = "done " + FramesWritten + " frames";
            Done = true;
        }

        static float PhaseGap(float t, float period)
        {
            float r = Mathf.Repeat(t, period);
            return Mathf.Min(r, period - r);
        }

        void Pose(Shot shot, ShowcaseExhibit ex, float u)
        {
            float k = Mathf.SmoothStep(0f, 1f, u);
            if (ex == null)
            {
                // Overview: a slow rising orbit around the whole arena.
                float ang = Mathf.Lerp(-150f, -115f, k) * Mathf.Deg2Rad;
                float r = Mathf.Lerp(46f, 58f, k);
                var pos = new Vector3(Mathf.Cos(ang) * r, Mathf.Lerp(14f, 40f, k), Mathf.Sin(ang) * r);
                _cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(new Vector3(0f, 2f, 0f) - pos));
                return;
            }
            Vector3 o = ex.transform.position; o.y = 0f; o.Normalize();
            float yaw = Mathf.Atan2(-o.x, -o.z) * Mathf.Rad2Deg + Mathf.Lerp(shot.yawFrom, shot.yawTo, k);
            float pitch = Mathf.Lerp(shot.pitchFrom, shot.pitchTo, k);
            float dist = ex.focusDistance * Mathf.Lerp(shot.distScaleFrom, shot.distScaleTo, k);
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            var focus = ex.FocusPoint + Vector3.up * shot.lift;
            _cam.transform.SetPositionAndRotation(focus + rot * new Vector3(0f, 0f, -dist), rot);
        }

        void BuildOverlay()
        {
            var root = new GameObject("Shorts Overlay");
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = _cam;
            canvas.planeDistance = _cam.nearClipPlane + 0.05f;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(width, height);
            scaler.matchWidthOrHeight = 1f;
            _group = root.AddComponent<CanvasGroup>();

            var bold = Font.CreateDynamicFontFromOSFont(new[] { "Avenir Next Heavy", "Avenir Next", "Helvetica Neue" }, 96);
            var regular = Font.CreateDynamicFontFromOSFont(new[] { "Avenir Next Demi Bold", "Avenir Next", "Helvetica Neue" }, 48);
            // Shorts/Reels cover the bottom and right edges with UI, so captions sit in the upper third.
            _title = MakeText(root.transform, bold, 92, FontStyle.Bold, new Vector2(0.5f, 0.80f), new Vector2(980f, 260f), Color.white);
            _sub = MakeText(root.transform, regular, 46, FontStyle.Normal, new Vector2(0.5f, 0.735f), new Vector2(980f, 180f), new Color(0.85f, 0.92f, 1f));
        }

        static Text MakeText(Transform parent, Font font, int size, FontStyle style, Vector2 anchor, Vector2 box, Color color)
        {
            var holder = new GameObject("Anchor", typeof(RectTransform));
            holder.transform.SetParent(parent, false);
            var hr = (RectTransform)holder.transform;
            hr.anchorMin = hr.anchorMax = anchor; hr.sizeDelta = box; hr.anchoredPosition = Vector2.zero;

            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(holder.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var t = go.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.fontStyle = style; t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 1.05f;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f); shadow.effectDistance = new Vector2(3f, -4f);
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.55f); outline.effectDistance = new Vector2(2f, -2f);
            return t;
        }
    }
}
