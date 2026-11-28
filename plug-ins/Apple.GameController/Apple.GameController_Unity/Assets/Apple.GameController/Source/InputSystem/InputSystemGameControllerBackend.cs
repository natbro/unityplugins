using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.Haptics;
using UnityEngine.InputSystem.XInput;

namespace Apple.GameController.Controller
{
    /// <summary>
    /// Reads controllers through the Unity Input System, so that <c>GCControllerService</c> works on build targets without
    /// Apple's GameController framework.
    /// </summary>
    /// <remarks>
    /// This assembly only compiles when the com.unity.inputsystem package is installed; the plug-in does not depend on it.
    /// The backend registers itself as a fallback, so it is used on non-Apple targets and stands aside on Apple ones, where
    /// the native backend reports strictly more (SF Symbol glyphs, battery state, Siri Remote).
    ///
    /// Known gaps relative to the native backend, all of which report zero rather than failing:
    ///   - input glyphs only when the game supplies artwork through ControllerGlyphs, since SF Symbols are an operating
    ///     system service with no equivalent here;
    ///   - no battery level or state, which the Input System does not model across devices;
    ///   - touchpad coordinates, which are exposed only on some DualShock/DualSense layouts, though the touchpad button works;
    ///   - the Home/system button, which is not part of the standard Gamepad layout.
    /// </remarks>
    public sealed class InputSystemGameControllerBackend : IGameControllerBackend
    {
        // Product category strings that GCControllerHandle.GetControllerType recognizes. Matching them here means calling
        // code gets the same GCControllerType on every platform.
        private const string XboxProductCategory = "Xbox One";
        private const string DualShockProductCategory = "DualShock 4";
        private const string DualSenseProductCategory = "DualSense";

        private ControllerConnectionStateChangedCallback _onConnected;
        private ControllerConnectionStateChangedCallback _onDisconnected;
        private bool _subscribed;

        public string Name => "Unity Input System";

        /// <summary>
        /// True once the game supplies glyph artwork, since this platform has no SF Symbols equivalent to draw on.
        /// </summary>
        public bool SupportsSymbols => ControllerGlyphs.HasCollection;

        public bool SupportsBattery => false;
        public bool SupportsWirelessDiscovery => false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            // Runs before any scene loads, so the backend is in place before game code can reach GCControllerService.
            // RegisterFallback does not displace the Apple native backend where that one is available.
            GameControllerBackend.RegisterFallback(new InputSystemGameControllerBackend());
        }

        public void SetConnectionHandlers(ControllerConnectionStateChangedCallback onConnected, ControllerConnectionStateChangedCallback onDisconnected)
        {
            _onConnected = onConnected;
            _onDisconnected = onDisconnected;

            if (!_subscribed)
            {
                InputSystem.onDeviceChange += OnDeviceChange;
                _subscribed = true;
            }
        }

        private void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (!(device is Gamepad gamepad))
            {
                return;
            }

            switch (change)
            {
                case InputDeviceChange.Added:
                case InputDeviceChange.Reconnected:
                    _onConnected?.Invoke(CreateHandle(gamepad));
                    break;

                case InputDeviceChange.Removed:
                case InputDeviceChange.Disconnected:
                    _onDisconnected?.Invoke(CreateHandle(gamepad));
                    break;
            }
        }

        public GCControllerHandle[] GetConnectedControllerHandles()
        {
            var gamepads = Gamepad.all;
            var handles = new GCControllerHandle[gamepads.Count];

            for (var i = 0; i < gamepads.Count; i++)
            {
                handles[i] = CreateHandle(gamepads[i]);
            }

            return handles;
        }

        public GCControllerInputState PollController(GCControllerHandle controllerHandle)
        {
            var gamepad = FindGamepad(controllerHandle);
            if (gamepad == null)
            {
                return GCControllerInputState.None;
            }

            var leftStick = gamepad.leftStick.ReadValue();
            var rightStick = gamepad.rightStick.ReadValue();
            var dpad = gamepad.dpad.ReadValue();

            var state = new GCControllerInputState
            {
                // Face buttons. The struct names these by their Xbox labels while GCControllerInputName addresses them
                // positionally, and GCController.GetInputValue already maps North to Y and West to X.
                ButtonA = gamepad.buttonSouth.ReadValue(),
                ButtonB = gamepad.buttonEast.ReadValue(),
                ButtonY = gamepad.buttonNorth.ReadValue(),
                ButtonX = gamepad.buttonWest.ReadValue(),

                ButtonMenu = gamepad.startButton.ReadValue(),
                ButtonOptions = gamepad.selectButton.ReadValue(),
                ButtonHome = ReadOptionalButton(gamepad, "systemButton"),

                ShoulderLeftFront = gamepad.leftShoulder.ReadValue(),
                ShoulderLeftBack = gamepad.leftTrigger.ReadValue(),
                ShoulderRightFront = gamepad.rightShoulder.ReadValue(),
                ShoulderRightBack = gamepad.rightTrigger.ReadValue(),

                DpadHorizontal = dpad.x,
                DpadVertical = dpad.y,

                ThumbstickLeftHorizontal = leftStick.x,
                ThumbstickLeftVertical = leftStick.y,
                ThumbstickLeftButton = gamepad.leftStickButton.ReadValue(),
                ThumbstickRightHorizontal = rightStick.x,
                ThumbstickRightVertical = rightStick.y,
                ThumbstickRightButton = gamepad.rightStickButton.ReadValue(),

                TouchpadButton = gamepad is DualShockGamepad dualShock ? dualShock.touchpadButton.ReadValue() : 0f,

                // The Input System has no cross-device battery model. Unknown is -1 so that GCController.GetBatteryState
                // reports Unknown rather than defaulting to Discharging, which is what a zeroed struct would yield.
                BatteryLevel = 0f,
                BatteryState = (int)GCBatteryState.Unknown
            };

            return state;
        }

        public void SetControllerLightColor(GCControllerHandle controllerHandle, float red, float green, float blue)
        {
            if (FindGamepad(controllerHandle) is IDualShockHaptics haptics)
            {
                haptics.SetLightBarColor(new Color(red, green, blue));
            }
        }

        public Texture2D GetSymbolForInputName(GCControllerHandle controllerHandle, GCControllerInputName inputName, GCControllerSymbolScale symbolScale, GCControllerRenderingMode renderingMode)
        {
            return ControllerGlyphs.GetSymbolForInputName(controllerHandle, inputName, symbolScale, renderingMode);
        }

        public Task StartWirelessDiscovery() => Task.CompletedTask;

        public void StopWirelessDiscovery()
        {
        }

        #region Helpers
        private static GCControllerHandle CreateHandle(Gamepad gamepad)
        {
            return new GCControllerHandle
            {
                UniqueId = gamepad.deviceId.ToString(CultureInfo.InvariantCulture),
                ProductCategory = GetProductCategory(gamepad),
                VendorName = string.IsNullOrEmpty(gamepad.description.manufacturer) ? gamepad.name : gamepad.description.manufacturer,
                IsAttachedToDevice = false,
                HasHaptics = gamepad is IDualMotorRumble,
                HasLight = gamepad is IDualShockHaptics,
                HasBattery = false
            };
        }

        private static string GetProductCategory(Gamepad gamepad)
        {
            // DualSense is checked by name because the DualSenseGamepadHID layout is compiled in per-platform and is not
            // guaranteed to exist as a type in every Input System build.
            if (gamepad.GetType().Name.IndexOf("DualSense", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return DualSenseProductCategory;
            }

            if (gamepad is DualShockGamepad)
            {
                return DualShockProductCategory;
            }

            if (gamepad is XInputController)
            {
                return XboxProductCategory;
            }

            return gamepad.name;
        }

        private static Gamepad FindGamepad(GCControllerHandle controllerHandle)
        {
            if (string.IsNullOrEmpty(controllerHandle.UniqueId) || !int.TryParse(controllerHandle.UniqueId, NumberStyles.Integer, CultureInfo.InvariantCulture, out var deviceId))
            {
                return null;
            }

            return InputSystem.GetDeviceById(deviceId) as Gamepad;
        }

        private static float ReadOptionalButton(Gamepad gamepad, string controlName)
        {
            // Controls outside the standard Gamepad layout are present on some devices only, so this resolves by name and
            // reports zero when the device does not have one.
            return gamepad.TryGetChildControl<ButtonControl>(controlName)?.ReadValue() ?? 0f;
        }
        #endregion
    }
}
