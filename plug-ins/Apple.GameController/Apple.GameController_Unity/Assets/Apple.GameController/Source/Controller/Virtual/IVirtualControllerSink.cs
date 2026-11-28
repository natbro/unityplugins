using UnityEngine;

namespace Apple.GameController.Controller
{
    /// <summary>
    /// Where on-screen controls send the values they produce, so that the platform turns them into a real controller.
    /// </summary>
    /// <remarks>
    /// On-screen controls are only a source of numbers. Each platform already has a way to turn those numbers into a
    /// controller the rest of the system can read: on iOS 17 and later a <c>GCVirtualController</c> in its hidden mode
    /// accepts values through setValue/setPosition and reports a <c>GCController</c>; elsewhere a synthesized Input
    /// System gamepad does the same job. Both arrive back through the ordinary <c>IGameControllerBackend</c>, so the
    /// control UI never needs to know which platform it is on, and nothing downstream needs to know the controller is
    /// on-screen.
    ///
    /// Values are written with <c>SetButton</c> and <c>SetDirectionPad</c> and take effect on <c>Commit</c>, which a
    /// sink is free to turn into a single batched update.
    /// </remarks>
    public interface IVirtualControllerSink
    {
        /// <summary>
        /// Short human-readable name, used in diagnostic logging.
        /// </summary>
        string Name { get; }

        /// <summary>
        /// True when this sink can actually produce a controller on this platform and configuration.
        /// </summary>
        bool IsAvailable { get; }

        /// <summary>
        /// True between a successful <see cref="Connect"/> and a <see cref="Disconnect"/>.
        /// </summary>
        bool IsConnected { get; }

        /// <summary>
        /// Brings the virtual controller into existence. Safe to call when already connected.
        /// </summary>
        void Connect();

        /// <summary>
        /// Removes the virtual controller. Safe to call when not connected.
        /// </summary>
        void Disconnect();

        /// <summary>
        /// Sets a button or trigger value, clamped to 0..1 by the sink.
        /// </summary>
        void SetButton(GCControllerInputName input, float value);

        /// <summary>
        /// Sets a thumbstick or d-pad position, with each axis clamped to -1..1 by the sink.
        /// </summary>
        /// <remarks>
        /// Pass the axis-pair input name, such as <c>ThumbstickLeftHorizontal</c> or <c>DpadHorizontal</c>; the sink
        /// treats it as naming the whole pair rather than one axis.
        /// </remarks>
        void SetDirectionPad(GCControllerInputName input, Vector2 position);

        /// <summary>
        /// Publishes everything written since the last commit. Called once per frame by the control surface.
        /// </summary>
        void Commit();
    }
}
