using System.Threading.Tasks;
using UnityEngine;

namespace Apple.GameController.Controller
{
    /// <summary>
    /// The set of operations <c>GCControllerService</c> needs from whatever is actually reading controllers on this platform.
    /// </summary>
    /// <remarks>
    /// On Apple platforms this is backed by the GameController framework through the plug-in's native library, which is the
    /// only implementation that supports the full feature set. Elsewhere a backend may report reduced capability through
    /// <c>SupportsSymbols</c>, <c>SupportsBattery</c>, and <c>SupportsWirelessDiscovery</c>; callers should degrade rather
    /// than assume. Implementations must be safe to call on any platform and must never throw for an unsupported feature.
    /// </remarks>
    public interface IGameControllerBackend
    {
        /// <summary>
        /// Short human-readable name for the backend, used in diagnostic logging.
        /// </summary>
        string Name { get; }

        /// <summary>
        /// True when this backend can supply glyph textures from <c>GetSymbolForInputName</c>.
        /// </summary>
        bool SupportsSymbols { get; }

        /// <summary>
        /// True when this backend reports meaningful values from the battery fields of <c>GCControllerInputState</c>.
        /// </summary>
        bool SupportsBattery { get; }

        /// <summary>
        /// True when <c>StartWirelessDiscovery</c> does anything on this platform.
        /// </summary>
        bool SupportsWirelessDiscovery { get; }

        /// <summary>
        /// Registers the callbacks invoked when a controller connects or disconnects.
        /// </summary>
        void SetConnectionHandlers(ControllerConnectionStateChangedCallback onConnected, ControllerConnectionStateChangedCallback onDisconnected);

        /// <summary>
        /// Returns a handle for every controller currently connected. Returns an empty array when there are none.
        /// </summary>
        GCControllerHandle[] GetConnectedControllerHandles();

        /// <summary>
        /// Reads the current input state of a controller. Returns <c>GCControllerInputState.None</c> for an unknown handle.
        /// </summary>
        GCControllerInputState PollController(GCControllerHandle controllerHandle);

        /// <summary>
        /// Sets the controller's light color where the hardware has one. A no-op otherwise.
        /// </summary>
        void SetControllerLightColor(GCControllerHandle controllerHandle, float red, float green, float blue);

        /// <summary>
        /// Retrieves the glyph representing an input on this controller, or null when <c>SupportsSymbols</c> is false.
        /// </summary>
        Texture2D GetSymbolForInputName(GCControllerHandle controllerHandle, GCControllerInputName inputName, GCControllerSymbolScale symbolScale, GCControllerRenderingMode renderingMode);

        /// <summary>
        /// Begins discovery of wireless controllers. Completes immediately when <c>SupportsWirelessDiscovery</c> is false.
        /// </summary>
        Task StartWirelessDiscovery();

        /// <summary>
        /// Ends wireless controller discovery. A no-op when <c>SupportsWirelessDiscovery</c> is false.
        /// </summary>
        void StopWirelessDiscovery();
    }
}
