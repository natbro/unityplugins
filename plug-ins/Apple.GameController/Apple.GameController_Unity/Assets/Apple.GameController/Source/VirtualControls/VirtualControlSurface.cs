using System.Collections.Generic;
using UnityEngine;

namespace Apple.GameController.Controller
{
    /// <summary>
    /// Routes touches to the on-screen controls beneath it and publishes their values once per frame.
    /// </summary>
    /// <remarks>
    /// Put one on the Canvas holding the controls. It connects the active <see cref="IVirtualControllerSink"/> while
    /// enabled, so the virtual controller exists only while the controls are on screen.
    ///
    /// Finger routing is the reason this exists rather than uGUI's event system. A finger is matched to a control when
    /// it goes down and stays with that control until it lifts, even if it slides outside the control's rect. That is
    /// what a thumbstick needs, it lets two sticks and a button work simultaneously, and it means a control cannot be
    /// stolen mid-gesture by something that happens to be drawn on top.
    /// </remarks>
    [AddComponentMenu("Apple/GameController/Virtual Control Surface")]
    [DisallowMultipleComponent]
    public class VirtualControlSurface : MonoBehaviour
    {
        [Tooltip("Controls routed by this surface. Left empty, every VirtualControl in this object's children is used.")]
        public List<VirtualControl> Controls = new List<VirtualControl>();

        [Tooltip("Camera used to convert screen points for a World Space or Screen Space - Camera canvas. Leave empty " +
                 "for a Screen Space - Overlay canvas.")]
        public Camera EventCamera;

        [Tooltip("Hide the controls while a physical controller is connected.")]
        public bool HideWhenControllerConnected = true;

        private readonly List<VirtualTouchPoint> _touches = new List<VirtualTouchPoint>();
        private readonly Dictionary<int, VirtualControl> _fingerToControl = new Dictionary<int, VirtualControl>();
        private readonly HashSet<int> _seenThisFrame = new HashSet<int>();
        private readonly List<int> _stale = new List<int>();

        private IVirtualControllerSink _sink;

        protected virtual void OnEnable()
        {
            if (Controls == null || Controls.Count == 0)
            {
                Controls = new List<VirtualControl>(GetComponentsInChildren<VirtualControl>(includeInactive: true));
            }

            _sink = VirtualControllerSinks.Current;
            if (!_sink.IsAvailable)
            {
                Debug.LogWarning($"[Apple.GameController] No virtual controller sink is available on this platform, so " +
                                 $"the on-screen controls will not produce input. Sink: {_sink.Name}", this);
                return;
            }

            _sink.Connect();
        }

        protected virtual void OnDisable()
        {
            // Release every finger before disconnecting, so no control is left reporting a press that never ended.
            foreach (var pair in _fingerToControl)
            {
                if (pair.Value != null)
                {
                    pair.Value.EndTouch();
                }
            }

            _fingerToControl.Clear();

            if (_sink != null && _sink.IsConnected)
            {
                PublishValues();
                _sink.Commit();
                _sink.Disconnect();
            }

            _sink = null;
        }

        protected virtual void Update()
        {
            if (_sink == null || !_sink.IsConnected)
            {
                return;
            }

            RouteTouches();
            PublishValues();
            _sink.Commit();
        }

        private void RouteTouches()
        {
            _touches.Clear();
            VirtualTouch.Source.GetTouches(_touches);
            _seenThisFrame.Clear();

            foreach (var touch in _touches)
            {
                switch (touch.Phase)
                {
                    case VirtualTouchPhase.Began:
                        _seenThisFrame.Add(touch.FingerId);
                        Claim(touch);
                        break;

                    case VirtualTouchPhase.Moved:
                        _seenThisFrame.Add(touch.FingerId);
                        // A finger that began outside every control is ignored for its whole life rather than being
                        // reconsidered each frame, so dragging across the screen cannot grab a stick in passing.
                        if (_fingerToControl.TryGetValue(touch.FingerId, out var held) && held != null)
                        {
                            held.MoveTouch(touch.ScreenPosition, EventCamera);
                        }
                        break;

                    case VirtualTouchPhase.Ended:
                        Release(touch.FingerId);
                        break;
                }
            }

            ReleaseFingersThatVanished();
        }

        private void Claim(VirtualTouchPoint touch)
        {
            // Later siblings draw on top, so walk backwards and let the topmost control win.
            for (var i = Controls.Count - 1; i >= 0; i--)
            {
                var control = Controls[i];
                if (control == null || control.IsPressed || !control.Contains(touch.ScreenPosition, EventCamera))
                {
                    continue;
                }

                _fingerToControl[touch.FingerId] = control;
                control.BeginTouch(touch.FingerId, touch.ScreenPosition, EventCamera);
                return;
            }
        }

        private void Release(int fingerId)
        {
            if (_fingerToControl.TryGetValue(fingerId, out var control))
            {
                if (control != null)
                {
                    control.EndTouch();
                }

                _fingerToControl.Remove(fingerId);
            }
        }

        private void ReleaseFingersThatVanished()
        {
            // Not every backend reports an Ended phase in every situation, and a lost touch would otherwise latch a
            // control on forever. Anything not seen this frame is treated as lifted.
            _stale.Clear();
            foreach (var pair in _fingerToControl)
            {
                if (!_seenThisFrame.Contains(pair.Key))
                {
                    _stale.Add(pair.Key);
                }
            }

            foreach (var fingerId in _stale)
            {
                Release(fingerId);
            }
        }

        private void PublishValues()
        {
            // Every control writes every frame, pressed or not, so releasing one reports zero rather than latching.
            foreach (var control in Controls)
            {
                if (control != null)
                {
                    control.WriteTo(_sink);
                }
            }
        }
    }
}
