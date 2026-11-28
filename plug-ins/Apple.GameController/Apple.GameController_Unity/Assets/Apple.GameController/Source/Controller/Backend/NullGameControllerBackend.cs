using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Apple.GameController.Controller
{
    /// <summary>
    /// Backend used on platforms with no controller support available, which reports that no controllers are ever connected.
    /// </summary>
    /// <remarks>
    /// This exists so that <c>GCControllerService</c> is safe to call from shared game code on any build target. A project
    /// running on a non-Apple platform without the Unity Input System package installed gets this backend, and every call
    /// succeeds while doing nothing.
    /// </remarks>
    public sealed class NullGameControllerBackend : IGameControllerBackend
    {
        public string Name => "None";
        public bool SupportsSymbols => false;
        public bool SupportsBattery => false;
        public bool SupportsWirelessDiscovery => false;

        public void SetConnectionHandlers(ControllerConnectionStateChangedCallback onConnected, ControllerConnectionStateChangedCallback onDisconnected)
        {
        }

        public GCControllerHandle[] GetConnectedControllerHandles() => Array.Empty<GCControllerHandle>();

        public GCControllerInputState PollController(GCControllerHandle controllerHandle) => GCControllerInputState.None;

        public void SetControllerLightColor(GCControllerHandle controllerHandle, float red, float green, float blue)
        {
        }

        public Texture2D GetSymbolForInputName(GCControllerHandle controllerHandle, GCControllerInputName inputName, GCControllerSymbolScale symbolScale, GCControllerRenderingMode renderingMode) => null;

        public Task StartWirelessDiscovery() => Task.CompletedTask;

        public void StopWirelessDiscovery()
        {
        }
    }
}
