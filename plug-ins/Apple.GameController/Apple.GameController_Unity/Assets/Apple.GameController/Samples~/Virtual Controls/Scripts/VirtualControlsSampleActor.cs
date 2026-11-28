using Apple.GameController.Controller;
using UnityEngine;

namespace Apple.GameController.Samples
{
    /// <summary>
    /// Drives a capsule and a follow camera from polled controller state, so the controls move something visible.
    /// </summary>
    /// <remarks>
    /// The readout proves the values are arriving; this proves they are usable. A number changing from 0.00 to 0.63
    /// looks the same whether the stick is smooth or stepped, whether the dead zone eats the first third of the
    /// travel, and whether the two sticks interfere — steering something around is how those become obvious.
    ///
    /// Deliberately driven by <see cref="VirtualControlsSample"/> rather than polling for itself, so the whole scene
    /// reads one controller state per frame and nothing depends on the order two <c>Update</c> methods happen to run
    /// in.
    ///
    /// Landmarks matter as much as the movement: on a bare plane, motion has nothing to be measured against and
    /// reads as standing still, which is why the scene is built with a grid of posts around the player.
    /// </remarks>
    public class VirtualControlsSampleActor : MonoBehaviour
    {
        [Tooltip("Moved by the left stick. Defaults to this object.")]
        public Transform Player;

        [Tooltip("Orbited by the right stick. Defaults to the main camera.")]
        public Transform Camera;

        [Tooltip("Coloured while a face button is held, to show buttons arriving as well as axes.")]
        public Renderer Highlight;

        [Tooltip("Metres per second at full deflection, before the triggers.")]
        public float Speed = 6f;

        [Tooltip("Extra metres per second at full trigger, which is how the analog range becomes noticeable.")]
        public float BoostSpeed = 10f;

        [Tooltip("Degrees per second at full deflection of the right stick.")]
        public float LookSpeed = 120f;

        [Tooltip("Metres the camera sits behind and above the player.")]
        public Vector2 CameraOffset = new Vector2(7f, 3.5f);

        private float _yaw;
        private float _pitch = 12f;
        private Vector3 _home;
        private MaterialPropertyBlock _properties;

        private void Awake()
        {
            if (Player == null)
            {
                Player = transform;
            }

            if (Camera == null && UnityEngine.Camera.main != null)
            {
                Camera = UnityEngine.Camera.main.transform;
            }

            _home = Player.position;
            _properties = new MaterialPropertyBlock();
        }

        /// <summary>
        /// Applies one frame of controller state.
        /// </summary>
        /// <remarks>
        /// Takes the state rather than reading it, so this stays a plain function of the input and the caller decides
        /// what "no controller" means — here, zeros, which parks everything rather than leaving it drifting.
        /// </remarks>
        public void Apply(GCControllerInputState state, float deltaTime)
        {
            // Look first, so movement uses the heading the player is looking along this frame rather than last one.
            _yaw += state.ThumbstickRightHorizontal * LookSpeed * deltaTime;
            _pitch = Mathf.Clamp(_pitch - state.ThumbstickRightVertical * LookSpeed * deltaTime, -10f, 70f);

            var move = new Vector2(
                state.ThumbstickLeftHorizontal + state.DpadHorizontal,
                state.ThumbstickLeftVertical + state.DpadVertical);

            // The d-pad and stick add, so either drives the capsule; clamped so holding both is not faster.
            move = Vector2.ClampMagnitude(move, 1f);

            var trigger = Mathf.Max(state.ShoulderLeftBack, state.ShoulderRightBack);
            var speed = Speed + BoostSpeed * trigger;

            var heading = Quaternion.Euler(0f, _yaw, 0f);
            var velocity = heading * new Vector3(move.x, 0f, move.y) * speed;

            if (Player != null)
            {
                Player.position += velocity * deltaTime;

                // Face the direction of travel, and keep the last heading when the stick returns to centre rather
                // than snapping back to some default.
                if (velocity.sqrMagnitude > 0.0001f)
                {
                    Player.rotation = Quaternion.LookRotation(velocity.normalized, Vector3.up);
                }

                // Menu parks everything, which is the only way back if the capsule is driven out of sight.
                if (state.ButtonMenu >= 0.5f)
                {
                    Player.position = _home;
                    _yaw = 0f;
                    _pitch = 12f;
                }
            }

            UpdateCamera();
            UpdateHighlight(state);
        }

        private void UpdateCamera()
        {
            if (Camera == null || Player == null)
            {
                return;
            }

            var rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            var focus = Player.position + Vector3.up;

            Camera.position = focus - rotation * Vector3.forward * CameraOffset.x + Vector3.up * CameraOffset.y;
            Camera.rotation = Quaternion.LookRotation((focus - Camera.position).normalized, Vector3.up);
        }

        private void UpdateHighlight(GCControllerInputState state)
        {
            if (Highlight == null)
            {
                return;
            }

            // Face buttons first when a physical controller supplies them, then the triggers, which are what the
            // on-screen layout actually has. Without this the capsule never changes colour on a touch-only device and
            // buttons look like they are not arriving at all.
            var color = Color.white;
            if (state.ButtonA >= 0.5f) color = new Color(0.30f, 0.85f, 0.35f);
            else if (state.ButtonB >= 0.5f) color = new Color(0.90f, 0.30f, 0.30f);
            else if (state.ButtonX >= 0.5f) color = new Color(0.30f, 0.55f, 0.95f);
            else if (state.ButtonY >= 0.5f) color = new Color(0.95f, 0.80f, 0.25f);
            else if (state.ShoulderLeftFront >= 0.5f) color = new Color(0.70f, 0.40f, 0.90f);
            else if (state.ShoulderRightFront >= 0.5f) color = new Color(0.30f, 0.80f, 0.85f);
            else
            {
                // Triggers ramp rather than latch, so they tint continuously -- which also shows the ramp arriving as
                // a range instead of a switch.
                var trigger = Mathf.Max(state.ShoulderLeftBack, state.ShoulderRightBack);
                color = Color.Lerp(Color.white, new Color(1f, 0.45f, 0.15f), trigger);
            }

            // A property block rather than Highlight.material, which would instantiate a copy of the shared material
            // on the first frame and leak one per object.
            Highlight.GetPropertyBlock(_properties);
            _properties.SetColor("_Color", color);
            _properties.SetColor("_BaseColor", color);
            Highlight.SetPropertyBlock(_properties);
        }
    }
}
