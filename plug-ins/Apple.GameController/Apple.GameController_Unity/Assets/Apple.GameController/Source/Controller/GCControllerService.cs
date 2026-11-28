using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AOT;
using UnityEngine;

namespace Apple.GameController.Controller
{
    #region Delegate Type Definitions
    public delegate void ControllerConnectionStateChangedCallback(GCControllerHandle handle);
    #endregion

    /// <summary>
    /// Tracks connected game controllers and their input state.
    /// </summary>
    /// <remarks>
    /// Controllers are read through an <c>IGameControllerBackend</c> selected by <c>GameControllerBackend</c>. On Apple
    /// platforms that is the GameController framework; elsewhere it is the Unity Input System when that package is present,
    /// and otherwise a backend that reports no controllers. This type therefore compiles and runs on every build target, so
    /// game code calling it does not need platform directives. Features that not every backend can provide -- input glyphs,
    /// battery state, wireless discovery -- degrade rather than fail; check the corresponding <c>Supports</c> property on
    /// <c>GameControllerBackend.Current</c> when the difference matters.
    /// </remarks>
    public static partial class GCControllerService
    {
        private static Dictionary<string, GCController> _controllers = new Dictionary<string, GCController>();

        public static event EventHandler<ControllerConnectedEventArgs> ControllerConnected;
        public static event EventHandler<ControllerConnectedEventArgs> ControllerDisconnected;

        #region Initialize
        public static void Initialize()
        {
            GameControllerBackend.Current.SetConnectionHandlers(OnControllerConnected, OnControllerDisconnected);
        }

        /// <summary>
        /// Drops all tracked controllers. Call after replacing the backend so that stale handles are not polled.
        /// </summary>
        public static void Reset()
        {
            _controllers.Clear();
        }

        [MonoPInvokeCallback(typeof(ControllerConnectionStateChangedCallback))]
        private static void OnControllerConnected(GCControllerHandle handle)
        {
            TryConnectController(handle);
        }

        private static void TryConnectController(GCControllerHandle handle)
        {
            // Add controller if not already tracked...
            if (!_controllers.ContainsKey(handle.UniqueId))
            {
                _controllers[handle.UniqueId] = new GCController(handle);

                // Update the handle with latest info...
                _controllers[handle.UniqueId].Handle = handle;
                _controllers[handle.UniqueId].NotifiyConnectedStateChanged(new ConnectionStateChangeEventArgs(true));

                // Notify connected...
                ControllerConnected?.Invoke(null, new ControllerConnectedEventArgs(_controllers[handle.UniqueId]));
            }
        }

        [MonoPInvokeCallback(typeof(ControllerConnectionStateChangedCallback))]
        private static void OnControllerDisconnected(GCControllerHandle handle)
        {
            TryDisconnectController(handle);
        }

        private static void TryDisconnectController(GCControllerHandle handle)
        {
            if (_controllers.ContainsKey(handle.UniqueId))
            {
                _controllers[handle.UniqueId].Handle = handle;
                _controllers[handle.UniqueId].NotifiyConnectedStateChanged(new ConnectionStateChangeEventArgs(false));

                // Notify disconnected...
                ControllerDisconnected?.Invoke(null, new ControllerConnectedEventArgs(_controllers[handle.UniqueId]));

                // Remove the tracked controller...
                _controllers.Remove(handle.UniqueId);
            }
        }
        #endregion

        #region Poll All Controllers
        public static void PollAllControllers()
        {
            foreach(var pair in _controllers)
            {
                if(pair.Value.IsConnected)
                {
                    pair.Value.Poll();
                }
            }
        }
        #endregion

        #region Get Connected Controllers
        public static IEnumerable<GCController> GetConnectedControllers()
        {
            // Ensure existing controllers are "connected"...
            foreach(var handle in GetConnectedControllerHandles())
            {
                TryConnectController(handle);
            }

            return _controllers.Values;
        }
        #endregion

        #region Start Wireless Discovery
        private static TaskCompletionSource<bool> _startWirelessDiscoveryTCS;

        public static Task StartWirelessDiscovery()
        {
            if (_startWirelessDiscoveryTCS != null)
                throw new InvalidOperationException("An operation is already in progress.");

            _startWirelessDiscoveryTCS = new TaskCompletionSource<bool>();

            GameControllerBackend.Current.StartWirelessDiscovery().ContinueWith(_ =>
            {
                var tcs = _startWirelessDiscoveryTCS;
                _startWirelessDiscoveryTCS = null;
                tcs?.TrySetResult(true);
            });

            return _startWirelessDiscoveryTCS.Task;
        }
        #endregion

        #region Stop Wireless Discovery
        public static void StopWirelessDiscovery()
        {
            GameControllerBackend.Current.StopWirelessDiscovery();
        }
        #endregion

        #region Get Connected Controller Handles
        public static GCControllerHandle[] GetConnectedControllerHandles()
        {
            // TODO: Instead of returning the handle, return a GCController based on the unique id...
            return GameControllerBackend.Current.GetConnectedControllerHandles();
        }
        #endregion

        #region Poll Controller
        public static GCControllerInputState PollController(GCControllerHandle controllerHandle)
        {
            return GameControllerBackend.Current.PollController(controllerHandle);
        }
        #endregion

        #region Controller Light Color
        public static void SetControllerLightColor(GCControllerHandle controllerHandle, float red, float green, float blue)
        {
            GameControllerBackend.Current.SetControllerLightColor(controllerHandle, red, green, blue);
        }
        #endregion

        #region Get Symbol for Input Name
        /// <summary>
        /// Retrieves the glyph representing an input on this controller.
        /// </summary>
        /// <returns>
        /// The glyph, or null when the current backend cannot supply one. Check
        /// <c>GameControllerBackend.Current.SupportsSymbols</c> to distinguish that from a symbol that simply does not exist.
        /// </returns>
        public static Texture2D GetSymbolForInputName(GCControllerHandle controllerHandle, GCControllerInputName inputName, GCControllerSymbolScale symbolScale, GCControllerRenderingMode renderingMode)
        {
            return GameControllerBackend.Current.GetSymbolForInputName(controllerHandle, inputName, symbolScale, renderingMode);
        }
        #endregion
    }
}
