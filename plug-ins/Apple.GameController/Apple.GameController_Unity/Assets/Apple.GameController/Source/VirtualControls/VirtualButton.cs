using UnityEngine;

namespace Apple.GameController.Controller
{
    /// <summary>
    /// An on-screen button or analog trigger, reporting a value in 0..1.
    /// </summary>
    /// <remarks>
    /// A button reports 1 while held. A trigger can instead ramp toward 1 over <see cref="AnalogRampSeconds"/>, which
    /// gives a touch control something closer to the range a real trigger has, for anything that reads the axis rather
    /// than the bit.
    /// </remarks>
    [AddComponentMenu("Apple/GameController/Virtual Button")]
    public class VirtualButton : VirtualControl
    {
        [Tooltip("Which input this drives.")]
        public GCControllerInputName Input = GCControllerInputName.ButtonSouth;

        [Tooltip("Seconds held for the value to reach 1. Zero makes it a plain on/off button. Only meaningful for the " +
                 "triggers, which carry an analog value.")]
        public float AnalogRampSeconds;

        [Tooltip("Keep reporting pressed if the finger slides off. Off means sliding away releases the button.")]
        public bool LatchWhileFingerHeld = true;

        private float _value;
        private float _heldFor;

        /// <summary>
        /// Current value, 0..1.
        /// </summary>
        public float Value => _value;

        protected override void OnTouchBegan(Vector2 localPosition)
        {
            _heldFor = 0f;
            _value = AnalogRampSeconds > 0f ? 0f : 1f;
            RaiseVisualStateChanged();
        }

        protected override void OnTouchMoved(Vector2 localPosition)
        {
            if (!LatchWhileFingerHeld && !RectTransform.rect.Contains(localPosition))
            {
                _value = 0f;
                RaiseVisualStateChanged();
                return;
            }

            if (AnalogRampSeconds > 0f)
            {
                _heldFor += Time.unscaledDeltaTime;
                _value = Mathf.Clamp01(_heldFor / AnalogRampSeconds);
            }
            else
            {
                _value = 1f;
            }

            RaiseVisualStateChanged();
        }

        protected override void OnTouchEnded()
        {
            _value = 0f;
            _heldFor = 0f;
            RaiseVisualStateChanged();
        }

        internal override void WriteTo(IVirtualControllerSink sink) => sink.SetButton(Input, _value);
    }
}
