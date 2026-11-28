using UnityEngine;

namespace Apple.GameController.Controller
{
    /// <summary>
    /// An on-screen thumbstick or d-pad, reporting a position in -1..1 on each axis.
    /// </summary>
    [AddComponentMenu("Apple/GameController/Virtual Stick")]
    public class VirtualStick : VirtualControl
    {
        [Tooltip("Which stick or d-pad this drives. Name either axis of the pair; the whole pair is set.")]
        public GCControllerInputName Input = GCControllerInputName.ThumbstickLeftHorizontal;

        [Tooltip("Travel in pixels from the origin at which the stick reads fully deflected.")]
        public float Radius = 64f;

        [Tooltip("Deflection below this fraction reports zero, rescaling the remainder so the usable range stays " +
                 "continuous. Defaults to zero because the Input System applies its own stick dead zone when the " +
                 "value is read back, and one at each end compresses the range roughly twice over. Worth setting on " +
                 "the Apple path, where GCVirtualController applies no equivalent processing.")]
        [Range(0f, 0.5f)]
        public float DeadZone;

        [Tooltip("Re-centre the stick on the point first touched rather than the centre of the rect. Lets a player " +
                 "put a thumb down anywhere in the area and have it feel centred.")]
        public bool Relative = true;

        [Tooltip("Optional. Moved to follow the deflection, to show where the stick is.")]
        public RectTransform Knob;

        [Tooltip("Optional. Moved to the origin when Relative is on, to show where the stick was placed.")]
        public RectTransform Base;

        [Tooltip("Hide the stick's artwork while no finger is on it. Worth having on with Relative, where a thumb " +
                 "may land anywhere and the stick comes to it, so there is nothing to aim at and the artwork is only " +
                 "in the way of the game.")]
        public bool AutoHide = true;

        [Tooltip("Seconds after the last touch before the artwork is hidden. A short delay rather than none, so the " +
                 "stick does not flicker out between a finger lifting and landing again during quick corrections.")]
        [Min(0f)]
        public float HideAfterSeconds = 0.25f;

        private Vector2 _origin;
        private Vector2 _value;
        private float _releasedAt = float.NegativeInfinity;
        private bool _artworkVisible = true;

        /// <summary>
        /// Current deflection, each axis in -1..1, after the dead zone.
        /// </summary>
        public Vector2 Value => _value;

        protected override void OnTouchBegan(Vector2 localPosition)
        {
            SetArtworkVisible(true);
            _origin = Relative ? localPosition : Vector2.zero;

            if (Base != null && Relative)
            {
                Base.anchoredPosition = _origin;
            }

            UpdateValue(localPosition);
        }

        protected override void OnTouchMoved(Vector2 localPosition) => UpdateValue(localPosition);

        protected override void OnTouchEnded()
        {
            _releasedAt = Time.unscaledTime;
            _value = Vector2.zero;

            if (Knob != null)
            {
                Knob.anchoredPosition = Relative ? _origin : Vector2.zero;
            }

            RaiseVisualStateChanged();
        }

        internal override void WriteTo(IVirtualControllerSink sink) => sink.SetDirectionPad(Input, _value);

        private void OnEnable()
        {
            // Hidden from the start when auto-hiding, rather than showing once and vanishing a quarter second into
            // the first scene.
            _releasedAt = Time.unscaledTime;
            SetArtworkVisible(!AutoHide);
        }

        private void Update()
        {
            if (!AutoHide)
            {
                SetArtworkVisible(true);
                return;
            }

            if (IsPressed)
            {
                return;
            }

            // Unscaled, so a stick still tidies itself away while the game is paused.
            if (Time.unscaledTime - _releasedAt >= HideAfterSeconds)
            {
                SetArtworkVisible(false);
            }
        }

        /// <summary>
        /// Shows or hides the artwork, leaving the control itself live.
        /// </summary>
        /// <remarks>
        /// Only the artwork is toggled, never this component: a disabled control does not hit-test, so hiding the
        /// stick that way would mean a thumb landing on an idle stick did nothing at all.
        ///
        /// Activation rather than a fade, because fading needs a renderer and the plug-in does not assume one.
        /// <see cref="VirtualControl.OnVisualStateChanged"/> is the hook for a project that wants to fade instead.
        /// </remarks>
        private void SetArtworkVisible(bool visible)
        {
            if (_artworkVisible == visible)
            {
                return;
            }

            _artworkVisible = visible;

            if (Base != null)
            {
                Base.gameObject.SetActive(visible);
            }

            if (Knob != null)
            {
                Knob.gameObject.SetActive(visible);
            }

            RaiseVisualStateChanged();
        }

        private void UpdateValue(Vector2 localPosition)
        {
            var offset = localPosition - _origin;

            // Clamp travel to the radius so the knob cannot be dragged away from the stick, then normalize.
            var clamped = Vector2.ClampMagnitude(offset, Radius);
            var normalized = Radius > 0f ? clamped / Radius : Vector2.zero;

            // Rescale past the dead zone rather than subtracting it, so the usable range stays continuous from just
            // outside the dead zone to full deflection instead of jumping.
            var magnitude = normalized.magnitude;
            if (magnitude <= DeadZone)
            {
                _value = Vector2.zero;
            }
            else
            {
                var scaled = (magnitude - DeadZone) / (1f - DeadZone);
                _value = normalized.normalized * Mathf.Clamp01(scaled);
            }

            if (Knob != null)
            {
                Knob.anchoredPosition = _origin + clamped;
            }

            RaiseVisualStateChanged();
        }
    }
}
