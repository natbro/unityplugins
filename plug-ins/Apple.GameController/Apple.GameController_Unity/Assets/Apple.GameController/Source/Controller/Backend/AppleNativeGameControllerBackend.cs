#if (UNITY_EDITOR_OSX || ((UNITY_IOS || UNITY_TVOS || UNITY_VISIONOS || UNITY_STANDALONE_OSX) && !UNITY_EDITOR))
#define APPLE_GAMECONTROLLER_NATIVE_AVAILABLE
#endif

using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using AOT;
using UnityEngine;

namespace Apple.GameController.Controller
{
    /// <summary>
    /// Backend that reads controllers through Apple's GameController framework via the plug-in's native library.
    /// </summary>
    /// <remarks>
    /// This is the full-fidelity backend: it is the only one that can produce SF Symbol glyphs for a controller's inputs and
    /// the only one that reports battery state. It is compiled out entirely on build targets where the native library does
    /// not exist, so that this assembly still builds for those targets.
    /// </remarks>
    public sealed class AppleNativeGameControllerBackend : IGameControllerBackend
    {
        /// <summary>
        /// True when the plug-in's native library exists for the current build target, and therefore when this backend can be used.
        /// </summary>
#if APPLE_GAMECONTROLLER_NATIVE_AVAILABLE
        public const bool IsSupportedOnThisPlatform = true;
#else
        public const bool IsSupportedOnThisPlatform = false;
#endif

        /// <summary>
        /// The same value as <see cref="IsSupportedOnThisPlatform"/>, for use in runtime branches.
        /// </summary>
        /// <remarks>
        /// Branching on the const directly makes the other arm unreachable, which the compiler reports as CS0162 and puts
        /// a warning in the Unity console on every platform. Going through a property avoids that while still folding to a
        /// constant once inlined.
        /// </remarks>
        public static bool IsSupported => IsSupportedOnThisPlatform;

        public string Name => "Apple GameController";
        public bool SupportsSymbols => true;
        public bool SupportsBattery => true;
        public bool SupportsWirelessDiscovery => true;

#if APPLE_GAMECONTROLLER_NATIVE_AVAILABLE
        #region Interop
        [DllImport(InteropUtility.DLLName)]
        private static extern void GameControllerWrapper_SetConnectionHandlers(ControllerConnectionStateChangedCallback onConnected, ControllerConnectionStateChangedCallback onDisconnected);

        [DllImport(InteropUtility.DLLName)]
        private static extern GCGetConnectedControllersResponse GameControllerWrapper_GetConnectedControllers();

        [DllImport(InteropUtility.DLLName)]
        private static extern GCControllerInputState GameControllerWrapper_PollController(string uniqueId);

        [DllImport(InteropUtility.DLLName)]
        private static extern void GameControllerWrapper_SetControllerLightColor(string uniqueId, float red, float green, float blue);

        [DllImport(InteropUtility.DLLName)]
        private static extern GCGetSymbolForInputNameResponse GameControllerWrapper_GetSymbolForInputName(string uniqueId, GCControllerInputName inputName, GCControllerSymbolScale symbolScale, GCControllerRenderingMode renderingMode);

        [DllImport(InteropUtility.DLLName)]
        private static extern void GameControllerWrapper_StartWirelessDiscovery(SuccessCallback onComplete);

        [DllImport(InteropUtility.DLLName)]
        private static extern void GameControllerWrapper_StopWirelessDiscovery();
        #endregion

        // Native code holds these for the lifetime of the process, so the managed delegates must be rooted here. Passing the
        // handlers straight through would let the garbage collector reclaim them and leave native calling into freed memory.
        private static ControllerConnectionStateChangedCallback _onConnected;
        private static ControllerConnectionStateChangedCallback _onDisconnected;
        private static readonly SuccessCallback _onWirelessDiscoveryComplete = OnWirelessDiscoveryComplete;

        private static TaskCompletionSource<bool> _startWirelessDiscoveryTCS;

        public void SetConnectionHandlers(ControllerConnectionStateChangedCallback onConnected, ControllerConnectionStateChangedCallback onDisconnected)
        {
            _onConnected = onConnected;
            _onDisconnected = onDisconnected;
            GameControllerWrapper_SetConnectionHandlers(_onConnected, _onDisconnected);
        }

        public GCControllerHandle[] GetConnectedControllerHandles()
        {
            return GameControllerWrapper_GetConnectedControllers().GetControllers();
        }

        public GCControllerInputState PollController(GCControllerHandle controllerHandle)
        {
            return GameControllerWrapper_PollController(controllerHandle.UniqueId);
        }

        public void SetControllerLightColor(GCControllerHandle controllerHandle, float red, float green, float blue)
        {
            GameControllerWrapper_SetControllerLightColor(controllerHandle.UniqueId, red, green, blue);
        }

        public Texture2D GetSymbolForInputName(GCControllerHandle controllerHandle, GCControllerInputName inputName, GCControllerSymbolScale symbolScale, GCControllerRenderingMode renderingMode)
        {
            return GameControllerWrapper_GetSymbolForInputName(controllerHandle.UniqueId, inputName, symbolScale, renderingMode).GetTexture();
        }

        public Task StartWirelessDiscovery()
        {
            if (_startWirelessDiscoveryTCS != null)
            {
                throw new InvalidOperationException("An operation is already in progress.");
            }

            _startWirelessDiscoveryTCS = new TaskCompletionSource<bool>();
            GameControllerWrapper_StartWirelessDiscovery(_onWirelessDiscoveryComplete);

            return _startWirelessDiscoveryTCS.Task;
        }

        public void StopWirelessDiscovery()
        {
            GameControllerWrapper_StopWirelessDiscovery();
        }

        [MonoPInvokeCallback(typeof(SuccessCallback))]
        private static void OnWirelessDiscoveryComplete()
        {
            var tcs = _startWirelessDiscoveryTCS;
            _startWirelessDiscoveryTCS = null;
            tcs?.SetResult(true);
        }
#else
        public void SetConnectionHandlers(ControllerConnectionStateChangedCallback onConnected, ControllerConnectionStateChangedCallback onDisconnected) => throw NotSupported();
        public GCControllerHandle[] GetConnectedControllerHandles() => throw NotSupported();
        public GCControllerInputState PollController(GCControllerHandle controllerHandle) => throw NotSupported();
        public void SetControllerLightColor(GCControllerHandle controllerHandle, float red, float green, float blue) => throw NotSupported();
        public Texture2D GetSymbolForInputName(GCControllerHandle controllerHandle, GCControllerInputName inputName, GCControllerSymbolScale symbolScale, GCControllerRenderingMode renderingMode) => throw NotSupported();
        public Task StartWirelessDiscovery() => throw NotSupported();
        public void StopWirelessDiscovery() => throw NotSupported();

        private static NotSupportedException NotSupported() =>
            new NotSupportedException("The Apple GameController native library is not available on this build target. GameControllerBackend should not have selected this backend.");
#endif
    }
}
