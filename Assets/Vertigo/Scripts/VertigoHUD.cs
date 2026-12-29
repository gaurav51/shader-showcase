using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Vertigo
{
    /// <summary>Stage hint, clock, speed, and the control list. A move lights up in the list the moment it happens.</summary>
    [DefaultExecutionOrder(60)]
    public class VertigoHUD : MonoBehaviour
    {
        [System.Serializable]
        public class Row { public string action, what; public Text key, label; public Image glow; [System.NonSerialized] public float heat; }

        public RunnerMotor motor;
        public RunnerInput input;
        public VertigoGame game;
        public Canvas canvas;
        public Camera view;
        public Text title, hint, clock, best, state, speed, prompt, finish;
        public RectTransform bar;
        public Row[] rows;

        static readonly Color Accent = new Color(1f, 0.45f, 0.25f);
        int _stage = -1;
        bool _pad, _done;
        float _age;
        HookPoint _hot;

        void Awake() => motor.On += Hit;
        void OnDestroy() { if (motor != null) motor.On -= Hit; }

        void Start() => Labels();

        void Labels()
        {
            foreach (var r in rows) r.key.text = r.action == "move" ? (_pad ? "L STICK" : "WASD") : RunnerInput.Label(r.action, _pad);
            _stage = -1;
        }

        void Hit(Beat b, Vector3 at, float power)
        {
            string row = b switch
            {
                Beat.Jump => "Jump", Beat.SlideJump => "Slide", Beat.DoubleJump => "Double jump", Beat.Dash => "Dash", Beat.Slide => "Slide",
                Beat.WallRun => "Wall run", Beat.WallJump => "Wall jump", Beat.Grab => "Ledge", Beat.Mantle => "Ledge", Beat.Hook => "Grapple",
                Beat.Vault => "Vault", Beat.Rail => "Rail grind", Beat.Glide => "Glide", Beat.Slam => "Slam", Beat.SlamJump => "Slam",
                Beat.Roll => "Landing roll", Beat.WallClimb => "Wall climb", Beat.Bar => "Swing bar", Beat.Zip => "Zipline", _ => null,
            };
            if (row == null) return;
            foreach (var r in rows) if (r.what == row) r.heat = 1f;
        }

        void LateUpdate()
        {
            if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame) canvas.enabled = !canvas.enabled;
            if (input.Pad != _pad) { _pad = input.Pad; Labels(); }
            float dt = Time.deltaTime;

            if (_stage != game.Current)
            {
                _stage = game.Current;
                _age = 0f;
                title.text = game.Here.name;
                string s = game.Here.hint;
                foreach (var a in new[] { "jump", "dash", "slide", "hook", "slam" }) s = s.Replace("{" + a + "}", RunnerInput.Label(a, _pad));
                hint.text = s;
            }
            _age += dt;
            float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(_age / 0.6f), 3f);
            title.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(0f, 64f, e), title.rectTransform.anchoredPosition.y);

            clock.text = Time01(game.Clock);
            best.text = (game.Best > 0f ? "best " + Time01(game.Best) + "     " : "") + "falls " + game.Falls;
            float v = motor.Velocity.magnitude;
            speed.text = v.ToString("0.0");
            bar.anchorMax = new Vector2(Mathf.Clamp01(v / 24f), 1f);
            state.text = motor.State switch
            {
                Move.Ground => motor.Stagger > 0f ? "STAGGER" : motor.FlatSpeed > 10f ? "SPRINT" : motor.FlatSpeed > 0.5f ? "RUN" : "READY",
                Move.WallRun => "WALL RUN", Move.WallSlide => "WALL SLIDE", Move.Grind => "RAIL", Move.WallClimb => "WALL CLIMB", Move.Bar => "SWING BAR", Move.Zip => "ZIPLINE", _ => motor.State.ToString().ToUpperInvariant(),
            };

            foreach (var r in rows)
            {
                r.heat = Mathf.MoveTowards(r.heat, 0f, dt * 1.3f);
                r.glow.color = new Color(Accent.r, Accent.g, Accent.b, r.heat * 0.85f);
            }

            var target = motor.State == Move.Swing ? null : motor.Target;
            if (_hot != target) { if (_hot != null) _hot.hot = false; _hot = target; if (_hot != null) _hot.hot = true; }
            prompt.enabled = target != null;
            if (target != null)
            {
                Vector3 p = view.WorldToViewportPoint(target.transform.position + Vector3.down * 1.7f);
                prompt.enabled = p.z > 0f;
                prompt.text = "HOLD " + RunnerInput.Label("hook", _pad);
                prompt.rectTransform.anchorMin = prompt.rectTransform.anchorMax = p;
            }

            if (_done != game.Finished)
            {
                _done = game.Finished;
                finish.text = _done ? Time01(game.Clock) + "\n<size=30>" + (game.Falls == 0 ? "no falls" : game.Falls + (game.Falls == 1 ? " fall" : " falls")) + "      " + (_pad ? "START" : "BACKSPACE") + "  run it again</size>" : "";
            }
        }

        static string Time01(float t) => $"{(int)(t / 60f)}:{t % 60f:00.00}";
    }
}
