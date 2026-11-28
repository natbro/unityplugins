using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Apple.GameController.Controller
{
    /// <summary>
    /// Turns on-screen control values into a synthesized Input System gamepad.
    /// </summary>
    /// <remarks>
    /// This is the non-Apple half of the on-screen controls story, and it works the same way the Apple half does: the
    /// values become a real controller that the ordinary read path picks up. A device added here appears in
    /// <c>Gamepad.all</c>, so <c>InputSystemGameControllerBackend</c> enumerates and polls it with no changes, exactly
    /// as it would a physical pad.
    ///
    /// The device carries the <c>OnScreen</c> usage, matching what Unity's own on-screen controls set, so anything that
    /// already distinguishes a synthesized pad from a real one keeps working.
    ///
    /// State is accumulated and published once per <c>Commit</c> rather than per control, which keeps a frame of input
    /// to a single event no matter how many controls moved.
    /// </remarks>
    public sealed class InputSystemVirtualControllerSink : IVirtualControllerSink
    {
        private const string DeviceName = "AppleVirtualController";
        private const string OnScreenUsage = "OnScreen";

        private Gamepad _gamepad;
        private GamepadState _state;
        private bool _dirty;

        public string Name => "Input System (synthesized gamepad)";
        public bool IsAvailable => true;
        public bool IsConnected => _gamepad != null && _gamepad.added;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            // Runs before any scene loads, so a control surface in the first scene finds a sink already in place.
            // Registering does not displace a sink assigned explicitly, and on Apple platforms the native sink
            // registers too and wins.
            VirtualControllerSinks.Register(new InputSystemVirtualControllerSink());
            VirtualTouch.Register(new InputSystemTouchSource());
        }

        public void Connect()
        {
            if (IsConnected)
            {
                return;
            }

            _gamepad = InputSystem.AddDevice<Gamepad>(DeviceName);
            InputSystem.AddDeviceUsage(_gamepad, OnScreenUsage);

            _state = default;
            _dirty = true;
        }

        public void Disconnect()
        {
            if (_gamepad == null)
            {
                return;
            }

            if (_gamepad.added)
            {
                // Zero the pad before removing it, so nothing observes a control stuck down because a finger was
                // still on it when the controls were dismissed.
                _state = default;
                InputSystem.QueueStateEvent(_gamepad, _state);
                InputSystem.RemoveDevice(_gamepad);
            }

            _gamepad = null;
            _dirty = false;
        }

        public void SetButton(GCControllerInputName input, float value)
        {
            value = Mathf.Clamp01(value);

            switch (input)
            {
                // Triggers are the two analog "buttons", and carry a value rather than a bit.
                case GCControllerInputName.ShoulderLeftBack:
                    SetTrigger(ref _state.leftTrigger, value, GamepadButton.LeftTrigger);
                    return;
                case GCControllerInputName.ShoulderRightBack:
                    SetTrigger(ref _state.rightTrigger, value, GamepadButton.RightTrigger);
                    return;
            }

            if (TryGetButton(input, out var button))
            {
                SetButtonBit(button, value >= 0.5f);
            }
        }

        public void SetDirectionPad(GCControllerInputName input, Vector2 position)
        {
            position = new Vector2(Mathf.Clamp(position.x, -1f, 1f), Mathf.Clamp(position.y, -1f, 1f));

            switch (input)
            {
                case GCControllerInputName.ThumbstickLeftHorizontal:
                case GCControllerInputName.ThumbstickLeftVertical:
                    if (_state.leftStick != position)
                    {
                        _state.leftStick = position;
                        _dirty = true;
                    }
                    return;

                case GCControllerInputName.ThumbstickRightHorizontal:
                case GCControllerInputName.ThumbstickRightVertical:
                    if (_state.rightStick != position)
                    {
                        _state.rightStick = position;
                        _dirty = true;
                    }
                    return;

                case GCControllerInputName.DpadHorizontal:
                case GCControllerInputName.DpadVertical:
                    // A gamepad d-pad is four bits rather than an axis pair, so a position has to be thresholded back
                    // into directions. Half deflection matches what the Input System's own stick-to-dpad conversion uses.
                    SetButtonBit(GamepadButton.DpadLeft, position.x <= -0.5f);
                    SetButtonBit(GamepadButton.DpadRight, position.x >= 0.5f);
                    SetButtonBit(GamepadButton.DpadDown, position.y <= -0.5f);
                    SetButtonBit(GamepadButton.DpadUp, position.y >= 0.5f);
                    return;
            }
        }

        public void Commit()
        {
            if (!_dirty || !IsConnected)
            {
                return;
            }

            InputSystem.QueueStateEvent(_gamepad, _state);
            _dirty = false;
        }

        #region Helpers
        private static bool TryGetButton(GCControllerInputName input, out GamepadButton button)
        {
            switch (input)
            {
                case GCControllerInputName.ButtonSouth: button = GamepadButton.South; return true;
                case GCControllerInputName.ButtonEast: button = GamepadButton.East; return true;
                case GCControllerInputName.ButtonNorth: button = GamepadButton.North; return true;
                case GCControllerInputName.ButtonWest: button = GamepadButton.West; return true;
                case GCControllerInputName.ButtonMenu: button = GamepadButton.Start; return true;
                case GCControllerInputName.ButtonOptions: button = GamepadButton.Select; return true;
                case GCControllerInputName.ShoulderLeftFront: button = GamepadButton.LeftShoulder; return true;
                case GCControllerInputName.ShoulderRightFront: button = GamepadButton.RightShoulder; return true;
                case GCControllerInputName.ThumbstickLeftButton: button = GamepadButton.LeftStick; return true;
                case GCControllerInputName.ThumbstickRightButton: button = GamepadButton.RightStick; return true;
                case GCControllerInputName.DpadUp: button = GamepadButton.DpadUp; return true;
                case GCControllerInputName.DpadDown: button = GamepadButton.DpadDown; return true;
                case GCControllerInputName.DpadLeft: button = GamepadButton.DpadLeft; return true;
                case GCControllerInputName.DpadRight: button = GamepadButton.DpadRight; return true;

                // No synthesized equivalent: a gamepad has no Home bit, and the touchpad belongs to a DualShock layout
                // rather than the generic one this device uses.
                default: button = default; return false;
            }
        }

        private void SetButtonBit(GamepadButton button, bool pressed)
        {
            var mask = 1u << (int)button;
            var updated = pressed ? (_state.buttons | mask) : (_state.buttons & ~mask);

            if (updated != _state.buttons)
            {
                _state.buttons = updated;
                _dirty = true;
            }
        }

        private void SetTrigger(ref float trigger, float value, GamepadButton button)
        {
            if (!Mathf.Approximately(trigger, value))
            {
                trigger = value;
                _dirty = true;
            }

            // A gamepad reports triggers as both an axis and a bit, and code that reads the bit should see a pull.
            SetButtonBit(button, value >= 0.5f);
        }
        #endregion
    }
}
