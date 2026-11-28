#if (UNITY_EDITOR_OSX || (UNITY_IOS && !UNITY_EDITOR))
#define APPLE_VIRTUAL_CONTROLLER_NATIVE_AVAILABLE
#endif

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using AOT;
using UnityEngine;

namespace Apple.GameController.Controller
{
    /// <summary>
    /// Turns on-screen control values into a <c>GCVirtualController</c> running in its hidden mode.
    /// </summary>
    /// <remarks>
    /// Hidden mode means the framework draws nothing and only translates the values it is handed into
    /// <c>GCController</c> events, which is what lets the engine own the drawing. The alternative, the system's own
    /// overlay, is a UIView above the game's surface: it pulls the Apple compositor into the frame path, and UIKit can
    /// draw the control's feedback out of step with the input that caused it, which a player reads as input lag even
    /// though the input itself is on time.
    ///
    /// The controller this produces is a real <c>GCController</c>, so it arrives through the connection handler
    /// <c>GCControllerService</c> already installs and is polled by the existing native backend. Nothing downstream
    /// needs to know the controller is on-screen.
    ///
    /// iOS 17 and later only. <c>setValue</c> and <c>setPosition</c> arrived in 17, and without them hidden mode has no
    /// way to receive input; earlier versions report unavailable rather than falling back to the overlay.
    /// </remarks>
    public sealed class AppleVirtualControllerSink : IVirtualControllerSink
    {
        public string Name => "GCVirtualController (hidden)";

        private bool _connected;
        private bool _created;
        private readonly Dictionary<GCControllerInputName, float> _buttons = new Dictionary<GCControllerInputName, float>();
        private readonly Dictionary<GCControllerInputName, Vector2> _directionPads = new Dictionary<GCControllerInputName, Vector2>();

        /// <summary>
        /// Elements the virtual controller is created with. The framework only accepts values for elements it has.
        /// </summary>
        private static readonly GCControllerInputName[] DefaultElements =
        {
            GCControllerInputName.ButtonSouth,
            GCControllerInputName.ButtonEast,
            GCControllerInputName.ButtonWest,
            GCControllerInputName.ButtonNorth,
            GCControllerInputName.DpadHorizontal,
            GCControllerInputName.ThumbstickLeftHorizontal,
            GCControllerInputName.ThumbstickRightHorizontal,
            GCControllerInputName.ShoulderLeftFront,
            GCControllerInputName.ShoulderRightFront,
            GCControllerInputName.ShoulderLeftBack,
            GCControllerInputName.ShoulderRightBack,
            GCControllerInputName.ButtonMenu,
        };

        /// <summary>
        /// True when the running OS can host a hidden virtual controller.
        /// </summary>
        public static bool IsSupported
        {
            get
            {
#if APPLE_VIRTUAL_CONTROLLER_NATIVE_AVAILABLE
                try
                {
                    return GameControllerWrapper_VirtualController_IsSupported();
                }
                catch (Exception exception) when (exception is DllNotFoundException || exception is EntryPointNotFoundException)
                {
                    // Built against a plug-in whose native library predates virtual controller support.
                    return false;
                }
#else
                return false;
#endif
            }
        }

        public bool IsAvailable => IsSupported;
        public bool IsConnected => _connected;

        public void Connect()
        {
#if APPLE_VIRTUAL_CONTROLLER_NATIVE_AVAILABLE
            if (_connected || !IsSupported)
            {
                return;
            }

            if (!_created)
            {
                var elements = BuildElementList();
                if (!GameControllerWrapper_VirtualController_Create(elements))
                {
                    Debug.LogWarning($"[Apple.GameController] Could not create a virtual controller for elements: {elements}");
                    return;
                }

                _created = true;
            }

            _connected = true;
            GameControllerWrapper_VirtualController_Connect(OnConnectComplete);
#endif
        }

        public void Disconnect()
        {
#if APPLE_VIRTUAL_CONTROLLER_NATIVE_AVAILABLE
            if (!_created)
            {
                return;
            }

            // Zero everything first, so nothing observes a control stuck down because a finger was still on it when
            // the controls were dismissed.
            foreach (var input in _buttons.Keys)
            {
                SetButtonNative(input, 0f);
            }

            foreach (var input in _directionPads.Keys)
            {
                SetDirectionPadNative(input, Vector2.zero);
            }

            GameControllerWrapper_VirtualController_Disconnect();
#endif
            _buttons.Clear();
            _directionPads.Clear();
            _connected = false;
            _created = false;
        }

        public void SetButton(GCControllerInputName input, float value)
        {
            value = Mathf.Clamp01(value);

            // The framework is told only about changes; a value written every frame regardless would cross the interop
            // boundary for every control on every frame, most of them unchanged.
            if (_buttons.TryGetValue(input, out var previous) && Mathf.Approximately(previous, value))
            {
                return;
            }

            _buttons[input] = value;
            SetButtonNative(input, value);
        }

        public void SetDirectionPad(GCControllerInputName input, Vector2 position)
        {
            position = new Vector2(Mathf.Clamp(position.x, -1f, 1f), Mathf.Clamp(position.y, -1f, 1f));

            if (_directionPads.TryGetValue(input, out var previous) && previous == position)
            {
                return;
            }

            _directionPads[input] = position;
            SetDirectionPadNative(input, position);
        }

        public void Commit()
        {
            // Values reach the framework as they are written, so there is nothing to publish here. The method exists
            // because the Input System sink genuinely does batch, and the control surface should not have to know
            // which kind of sink it is talking to.
        }

        #region Element names
        /// <summary>
        /// Maps an input onto the token the native side translates into a <c>GCInput</c> constant.
        /// </summary>
        /// <remarks>
        /// Tokens rather than the constants themselves, so their actual spelling stays in the framework rather than
        /// being duplicated here where it could drift. Inputs with no virtual-controller element return null: the
        /// axis-pair names are collapsed onto the pair the framework models, and Home and the touchpad have no element.
        /// </remarks>
        internal static string TokenFor(GCControllerInputName input)
        {
            switch (input)
            {
                case GCControllerInputName.ButtonSouth: return "ButtonA";
                case GCControllerInputName.ButtonEast: return "ButtonB";
                case GCControllerInputName.ButtonWest: return "ButtonX";
                case GCControllerInputName.ButtonNorth: return "ButtonY";
                case GCControllerInputName.ButtonMenu: return "ButtonMenu";
                case GCControllerInputName.ButtonOptions: return "ButtonOptions";
                case GCControllerInputName.ShoulderLeftFront: return "LeftShoulder";
                case GCControllerInputName.ShoulderRightFront: return "RightShoulder";
                case GCControllerInputName.ShoulderLeftBack: return "LeftTrigger";
                case GCControllerInputName.ShoulderRightBack: return "RightTrigger";
                case GCControllerInputName.ThumbstickLeftButton: return "LeftThumbstickButton";
                case GCControllerInputName.ThumbstickRightButton: return "RightThumbstickButton";

                case GCControllerInputName.DpadHorizontal:
                case GCControllerInputName.DpadVertical:
                case GCControllerInputName.DpadUp:
                case GCControllerInputName.DpadDown:
                case GCControllerInputName.DpadLeft:
                case GCControllerInputName.DpadRight:
                    return "DirectionPad";

                case GCControllerInputName.ThumbstickLeftHorizontal:
                case GCControllerInputName.ThumbstickLeftVertical:
                    return "LeftThumbstick";

                case GCControllerInputName.ThumbstickRightHorizontal:
                case GCControllerInputName.ThumbstickRightVertical:
                    return "RightThumbstick";

                default:
                    return null;
            }
        }

        private static string BuildElementList()
        {
            var builder = new StringBuilder();
            var seen = new HashSet<string>();

            foreach (var input in DefaultElements)
            {
                var token = TokenFor(input);
                if (token == null || !seen.Add(token))
                {
                    continue;
                }

                if (builder.Length > 0)
                {
                    builder.Append(',');
                }

                builder.Append(token);
            }

            return builder.ToString();
        }
        #endregion

        #region Interop
#if APPLE_VIRTUAL_CONTROLLER_NATIVE_AVAILABLE
        [DllImport(InteropUtility.DLLName)]
        private static extern bool GameControllerWrapper_VirtualController_IsSupported();

        [DllImport(InteropUtility.DLLName)]
        private static extern bool GameControllerWrapper_VirtualController_Create(string elements);

        [DllImport(InteropUtility.DLLName)]
        private static extern void GameControllerWrapper_VirtualController_Connect(SuccessCallback onComplete);

        [DllImport(InteropUtility.DLLName)]
        private static extern void GameControllerWrapper_VirtualController_Disconnect();

        [DllImport(InteropUtility.DLLName)]
        private static extern void GameControllerWrapper_VirtualController_SetButton(string element, float value);

        [DllImport(InteropUtility.DLLName)]
        private static extern void GameControllerWrapper_VirtualController_SetDirectionPad(string element, float x, float y);

        // Native holds this for the duration of the connect call, so it must be rooted rather than passed inline.
        private static readonly SuccessCallback OnConnectComplete = HandleConnectComplete;

        [MonoPInvokeCallback(typeof(SuccessCallback))]
        private static void HandleConnectComplete()
        {
            // The controller itself arrives through the connection handler GCControllerService already installed,
            // the same way a physical one does, so there is nothing to do but note that the attempt finished.
        }
#endif

        private void SetButtonNative(GCControllerInputName input, float value)
        {
#if APPLE_VIRTUAL_CONTROLLER_NATIVE_AVAILABLE
            var token = TokenFor(input);
            if (token != null)
            {
                GameControllerWrapper_VirtualController_SetButton(token, value);
            }
#endif
        }

        private void SetDirectionPadNative(GCControllerInputName input, Vector2 position)
        {
#if APPLE_VIRTUAL_CONTROLLER_NATIVE_AVAILABLE
            var token = TokenFor(input);
            if (token != null)
            {
                GameControllerWrapper_VirtualController_SetDirectionPad(token, position.x, position.y);
            }
#endif
        }
        #endregion
    }
}
