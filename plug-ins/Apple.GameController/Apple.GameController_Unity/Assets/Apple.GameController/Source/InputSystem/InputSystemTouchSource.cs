using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Apple.GameController.Controller
{
    /// <summary>
    /// Supplies touches from the Input System, so on-screen controls work in projects that have turned legacy input off.
    /// </summary>
    /// <remarks>
    /// Uses EnhancedTouch, which is the only Input System API that tracks a finger across frames with a stable id, and
    /// that is what a control needs in order to keep the finger that started on it. Support is enabled on first use and
    /// left on, since disabling it would break any other user of the same API.
    ///
    /// The mouse stands in for a single finger, as it does in the legacy source, so the controls can be driven in the
    /// Editor without a device.
    /// </remarks>
    public sealed class InputSystemTouchSource : IVirtualTouchSource
    {
        private const int MouseFingerId = -1;

        private bool _enhancedTouchEnabled;
        private bool _mouseWasDown;

        public void GetTouches(List<VirtualTouchPoint> results)
        {
            if (!_enhancedTouchEnabled)
            {
                EnhancedTouchSupport.Enable();
                _enhancedTouchEnabled = true;
            }

            var touches = Touch.activeTouches;
            for (var i = 0; i < touches.Count; i++)
            {
                var touch = touches[i];
                VirtualTouchPhase phase;

                switch (touch.phase)
                {
                    case TouchPhase.Began:
                        phase = VirtualTouchPhase.Began;
                        break;
                    case TouchPhase.Ended:
                    case TouchPhase.Canceled:
                        phase = VirtualTouchPhase.Ended;
                        break;
                    default:
                        phase = VirtualTouchPhase.Moved;
                        break;
                }

                results.Add(new VirtualTouchPoint(touch.finger.index, touch.screenPosition, phase));
            }

            // Only stand in for a finger when there is no real touch, so a device with both does not double-report.
            var mouse = Mouse.current;
            if (touches.Count == 0 && mouse != null)
            {
                var isDown = mouse.leftButton.isPressed;
                if (isDown || _mouseWasDown)
                {
                    var phase = isDown
                        ? (_mouseWasDown ? VirtualTouchPhase.Moved : VirtualTouchPhase.Began)
                        : VirtualTouchPhase.Ended;

                    results.Add(new VirtualTouchPoint(MouseFingerId, mouse.position.ReadValue(), phase));
                }

                _mouseWasDown = isDown;
            }
        }
    }
}
