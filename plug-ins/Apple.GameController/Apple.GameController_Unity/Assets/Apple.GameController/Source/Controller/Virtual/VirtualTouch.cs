using System.Collections.Generic;
using UnityEngine;

namespace Apple.GameController.Controller
{
    /// <summary>
    /// What a control surface needs to know about one finger, independent of which input backend reported it.
    /// </summary>
    public enum VirtualTouchPhase
    {
        Began,
        Moved,
        Ended,
    }

    /// <summary>
    /// One finger, in screen coordinates.
    /// </summary>
    public readonly struct VirtualTouchPoint
    {
        /// <summary>
        /// Stable for the life of the touch, so a control can hold onto the finger that started on it.
        /// </summary>
        public readonly int FingerId;

        public readonly Vector2 ScreenPosition;
        public readonly VirtualTouchPhase Phase;

        public VirtualTouchPoint(int fingerId, Vector2 screenPosition, VirtualTouchPhase phase)
        {
            FingerId = fingerId;
            ScreenPosition = screenPosition;
            Phase = phase;
        }
    }

    /// <summary>
    /// Supplies touches to the on-screen control surface.
    /// </summary>
    /// <remarks>
    /// Abstracted because the two Unity input backends report touches differently, and because a project may be
    /// configured for either or both. Keeping it behind an interface also lets the Editor drive the controls with a
    /// mouse, which is what makes the control UI developable without a device.
    /// </remarks>
    public interface IVirtualTouchSource
    {
        /// <summary>
        /// Appends this frame's touches. The surface clears the list before each call.
        /// </summary>
        void GetTouches(List<VirtualTouchPoint> results);
    }

    /// <summary>
    /// Touch source built on <c>UnityEngine.Input</c>, with the mouse standing in for a single finger.
    /// </summary>
    /// <remarks>
    /// Works whenever the legacy input backend is enabled, which includes projects set to "Both". A project set to
    /// "Input System Package (New)" only will see nothing here; the Input System integration registers a source that
    /// works in that configuration, and it takes precedence.
    ///
    /// Mouse support is deliberate rather than incidental: it is what lets the whole control UI be built and iterated
    /// in the Editor before any device or native code exists.
    /// </remarks>
    public sealed class LegacyInputTouchSource : IVirtualTouchSource
    {
        // Distinct from any real finger id, so mouse and touch can coexist without colliding.
        private const int MouseFingerId = -1;

        private bool _mouseWasDown;

        public void GetTouches(List<VirtualTouchPoint> results)
        {
#if !ENABLE_LEGACY_INPUT_MANAGER
            // The legacy backend is switched off, so UnityEngine.Input has nothing to report and reading it is an
            // error in some Unity versions. Returning nothing keeps this harmless; VirtualTouch explains the cause.
            return;
#else
#pragma warning disable CS0618 // Legacy input is intentional here; this type exists to support that backend.
            var touchCount = Input.touchCount;
            for (var i = 0; i < touchCount; i++)
            {
                var touch = Input.GetTouch(i);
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

                results.Add(new VirtualTouchPoint(touch.fingerId, touch.position, phase));
            }

            // Only stand in for a finger when there is no real touch, so a device with both does not double-report.
            if (touchCount == 0 && Input.mousePresent)
            {
                var isDown = Input.GetMouseButton(0);
                if (isDown || _mouseWasDown)
                {
                    var phase = isDown
                        ? (_mouseWasDown ? VirtualTouchPhase.Moved : VirtualTouchPhase.Began)
                        : VirtualTouchPhase.Ended;

                    results.Add(new VirtualTouchPoint(MouseFingerId, Input.mousePosition, phase));
                }

                _mouseWasDown = isDown;
            }
#pragma warning restore CS0618
#endif
        }
    }

    /// <summary>
    /// The touch source the on-screen control surface reads from.
    /// </summary>
    public static class VirtualTouch
    {
        private static IVirtualTouchSource _source;
        private static IVirtualTouchSource _registered;

        /// <summary>
        /// The source in use, resolved on first access. Falls back to legacy input when nothing has registered.
        /// </summary>
        public static IVirtualTouchSource Source
        {
            get => _source ??= _registered ?? CreateFallback();
            set => _source = value;
        }

        /// <summary>
        /// Builds the source used when nothing registered, and says so when that source cannot work.
        /// </summary>
        /// <remarks>
        /// The combination this warns about -- nothing registered, legacy input disabled -- produces on-screen
        /// controls that draw correctly and never receive a touch, with nothing logged anywhere to explain it. The
        /// usual cause is that <c>Apple.GameController.InputSystem</c> was stripped from the build because no type in
        /// it is referenced; it carries <c>[assembly: AlwaysLinkAssembly]</c> to prevent exactly that, so seeing this
        /// message means either an older build of the plug-in or a project that strips it some other way.
        /// </remarks>
        private static IVirtualTouchSource CreateFallback()
        {
#if !ENABLE_LEGACY_INPUT_MANAGER
            Debug.LogWarning(
                "[Apple.GameController] No touch source is registered and the legacy input backend is disabled, so " +
                "on-screen controls will not receive any touches. Apple.GameController.InputSystem registers a " +
                "source that works in this configuration -- check it is present in the build -- or assign " +
                "VirtualTouch.Source yourself.");
#endif
            return new LegacyInputTouchSource();
        }

        /// <summary>
        /// Registers the source to use when nothing has been assigned explicitly.
        /// </summary>
        public static void Register(IVirtualTouchSource source)
        {
            _registered = source;
        }
    }
}
