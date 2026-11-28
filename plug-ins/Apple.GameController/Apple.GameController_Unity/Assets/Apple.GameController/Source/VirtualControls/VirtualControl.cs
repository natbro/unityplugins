using UnityEngine;

namespace Apple.GameController.Controller
{
    /// <summary>
    /// Shape of a control's touchable area within its rect.
    /// </summary>
    public enum VirtualControlShape
    {
        /// <summary>
        /// The largest ellipse that fits the rect. On a square rect this is a circle.
        /// </summary>
        Ellipse,

        /// <summary>
        /// The whole rect, corners included.
        /// </summary>
        Rectangle,
    }

    /// <summary>
    /// Base for one on-screen control: owns a rect, claims a finger, and writes values to the active sink.
    /// </summary>
    /// <remarks>
    /// Controls do not read input themselves. <see cref="VirtualControlSurface"/> routes each finger to one control and
    /// keeps it there until the finger lifts, which is what makes two thumbsticks and a face button work at once. That
    /// is deliberately not built on uGUI's event system, whose single-pointer assumptions are the usual source of
    /// on-screen controls that drop the second stick.
    /// </remarks>
    [RequireComponent(typeof(RectTransform))]
    public abstract class VirtualControl : MonoBehaviour
    {
        /// <summary>
        /// No finger is currently on this control.
        /// </summary>
        protected const int NoFinger = int.MinValue;

        [Tooltip("Extra margin in pixels around the rect that still counts as touching this control. Compensates for " +
                 "controls being smaller than a fingertip.")]
        public float TouchPadding = 12f;

        [Tooltip("Shape of the touchable area inside the rect. Ellipse matches a round control, which is what a stick " +
                 "and most buttons are; Rectangle uses the whole rect and suits a lozenge such as a shoulder button.")]
        public VirtualControlShape Shape = VirtualControlShape.Ellipse;

        private RectTransform _rectTransform;

        /// <summary>
        /// The finger currently driving this control, or <see cref="NoFinger"/>.
        /// </summary>
        public int ActiveFinger { get; private set; } = NoFinger;

        /// <summary>
        /// True while a finger is on this control.
        /// </summary>
        public bool IsPressed => ActiveFinger != NoFinger;

        public RectTransform RectTransform => _rectTransform != null
            ? _rectTransform
            : _rectTransform = (RectTransform)transform;

        /// <summary>
        /// Whether a screen point is within this control, including <see cref="TouchPadding"/>.
        /// </summary>
        /// <remarks>
        /// The shape matters more than it looks. A round control with a rectangular touch area has live corners that
        /// are outside the artwork, and on a stick those corners are exactly where a thumb sliding off the neighbouring
        /// control passes through -- so the wrong control claims the finger and neither behaves.
        /// </remarks>
        public virtual bool Contains(Vector2 screenPosition, Camera eventCamera)
        {
            if (!isActiveAndEnabled)
            {
                return false;
            }

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    RectTransform, screenPosition, eventCamera, out var local))
            {
                return false;
            }

            var rect = RectTransform.rect;
            var padding = Mathf.Max(0f, TouchPadding);

            if (Shape == VirtualControlShape.Rectangle)
            {
                return new Rect(
                    rect.x - padding,
                    rect.y - padding,
                    rect.width + padding * 2f,
                    rect.height + padding * 2f).Contains(local);
            }

            // Padding grows the ellipse's radii rather than boxing it, so a padded round control stays round.
            var radiusX = rect.width * 0.5f + padding;
            var radiusY = rect.height * 0.5f + padding;
            if (radiusX <= 0f || radiusY <= 0f)
            {
                return false;
            }

            var offset = local - rect.center;
            var x = offset.x / radiusX;
            var y = offset.y / radiusY;
            return x * x + y * y <= 1f;
        }

        internal void BeginTouch(int fingerId, Vector2 screenPosition, Camera eventCamera)
        {
            ActiveFinger = fingerId;
            OnTouchBegan(ToLocal(screenPosition, eventCamera));
        }

        internal void MoveTouch(Vector2 screenPosition, Camera eventCamera)
        {
            OnTouchMoved(ToLocal(screenPosition, eventCamera));
        }

        internal void EndTouch()
        {
            ActiveFinger = NoFinger;
            OnTouchEnded();
        }

        /// <summary>
        /// Writes this control's current value to the sink. Called every frame, pressed or not, so a control that has
        /// just been released reports zero rather than leaving its last value latched.
        /// </summary>
        internal abstract void WriteTo(IVirtualControllerSink sink);

        protected virtual void OnTouchBegan(Vector2 localPosition)
        {
        }

        protected virtual void OnTouchMoved(Vector2 localPosition)
        {
        }

        protected virtual void OnTouchEnded()
        {
        }

        /// <summary>
        /// Hook for reflecting state visually. Called whenever the control's value changes.
        /// </summary>
        /// <remarks>
        /// Visuals are a separate concern from input on purpose: a project can drive its own art from this without the
        /// control knowing anything about how it is drawn.
        /// </remarks>
        protected virtual void OnVisualStateChanged()
        {
        }

        protected void RaiseVisualStateChanged() => OnVisualStateChanged();

        private Vector2 ToLocal(Vector2 screenPosition, Camera eventCamera)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                RectTransform, screenPosition, eventCamera, out var local);
            return local;
        }

        private void OnDisable()
        {
            // A control disabled mid-press must not leave its input latched on.
            if (IsPressed)
            {
                EndTouch();
            }
        }
    }
}
