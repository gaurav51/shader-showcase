using UnityEngine;
using UnityEngine.InputSystem;

namespace Vertigo
{
    [System.Serializable]
    public class Stage
    {
        public string name;
        [Tooltip("{jump} {dash} {slide} {hook} {slam} become the button for the device in use")] public string hint;
        public Transform pad;
        [Tooltip("Falling below this world height counts as a fall")] public float floor;
        public Renderer light;
    }

    /// <summary>Checkpoints, falls and the clock.</summary>
    public class VertigoGame : MonoBehaviour
    {
        public RunnerMotor motor;
        public RunnerCamera cam;
        public VertigoAudio sound;
        public Stage[] stages;
        public ParticleSystem confetti;

        const string BestKey = "Vertigo.Best.17";      // the course has 17 pads; a time on another course is another record
        public int Current { get; private set; }
        public int Falls { get; private set; }
        public float Clock { get; private set; }
        public float Best { get; private set; }
        public bool Finished { get; private set; }
        public bool Started { get; private set; }
        public Stage Here => stages[Current];

        static readonly int Lit = Shader.PropertyToID("_Lit");

        void Start()
        {
            Best = PlayerPrefs.GetFloat(BestKey, 0f);
            Restart();
        }

        public void Restart()
        {
            Current = Falls = 0;
            Clock = 0f;
            Finished = Started = false;
            foreach (var g in FindObjectsByType<GlassGate>(FindObjectsSortMode.None)) g.Restore();
            for (int i = 0; i < stages.Length; i++) Light(i, i == 0 ? 1f : 0f);
            Respawn();
        }

        public void Respawn()
        {
            motor.Teleport(Here.pad.position + Vector3.up * 0.05f, Here.pad.forward);
            cam.Snap(Here.pad.forward);
        }

        void Light(int i, float k)
        {
            var b = new MaterialPropertyBlock();
            b.SetFloat(Lit, k);
            stages[i].light.SetPropertyBlock(b);
        }

        void Update()
        {
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            if (keys != null && keys.backspaceKey.wasPressedThisFrame || pad != null && pad.startButton.wasPressedThisFrame) { Restart(); return; }
            if (keys != null && keys.rKey.wasPressedThisFrame || pad != null && pad.selectButton.wasPressedThisFrame) { Respawn(); return; }

            if (!Started && motor.FlatSpeed > 1f) Started = true;
            if (Started && !Finished) Clock += Time.deltaTime;

            Vector3 at = motor.Position;
            if (at.y < Here.floor) { Falls++; Respawn(); return; }
            if (motor.State != Move.Ground && motor.State != Move.Slide && motor.State != Move.Dash && motor.State != Move.Roll && motor.State != Move.Crouch) return;
            for (int i = Current + 1; i < stages.Length; i++)
            {
                Vector3 d = at - stages[i].pad.position;
                if (Mathf.Abs(d.y) > 1.2f || d.x * d.x + d.z * d.z > 5.5f * 5.5f) continue;
                Current = i;
                Light(i, 1f);
                sound.Chime(i);
                if (i == stages.Length - 1) Finish();
                break;
            }
        }

        void Finish()
        {
            Finished = true;
            if (Best <= 0f || Clock < Best)
            {
                Best = Clock;
                if (motor.brain == null) PlayerPrefs.SetFloat(BestKey, Best);       // scripted runs do not set records
            }
            confetti.transform.position = Here.pad.position + Vector3.up;
            confetti.Emit(260);
            for (int k = 0; k < 3; k++) sound.Chime(4 + k * 2);
        }
    }
}
