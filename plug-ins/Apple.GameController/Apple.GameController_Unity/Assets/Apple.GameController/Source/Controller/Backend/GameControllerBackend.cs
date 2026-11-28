using UnityEngine;

namespace Apple.GameController.Controller
{
    /// <summary>
    /// Chooses and exposes the <c>IGameControllerBackend</c> that <c>GCControllerService</c> reads controllers through.
    /// </summary>
    /// <remarks>
    /// Selection order is: an explicitly assigned backend, then the Apple native backend when its library exists for this
    /// build target, then any backend registered by an optional integration assembly (the Unity Input System integration
    /// registers itself this way), and finally a backend that reports no controllers.
    ///
    /// The Apple native backend wins wherever it is available because it is the only one that produces SF Symbol glyphs and
    /// battery state, and because it sees Apple-specific hardware such as the Siri Remote that the Input System does not
    /// expose consistently.
    /// </remarks>
    public static class GameControllerBackend
    {
        private static IGameControllerBackend _current;
        private static IGameControllerBackend _registeredFallback;

        /// <summary>
        /// The backend currently in use, resolved on first access.
        /// </summary>
        public static IGameControllerBackend Current
        {
            get
            {
                if (_current == null)
                {
                    _current = Resolve();
                    Debug.Log($"[Apple.GameController] Using controller backend: {_current.Name}");
                }

                return _current;
            }
        }

        /// <summary>
        /// Replaces the backend. Intended for tests and for projects that supply their own controller source.
        /// </summary>
        /// <remarks>
        /// Call before <c>GCControllerService.Initialize</c>. Passing null restores automatic selection on next access.
        /// Any controllers already tracked by <c>GCControllerService</c> came from the previous backend and its handles will
        /// not be meaningful to the new one, so call <c>GCControllerService.Reset</c> afterwards if the service was running.
        /// </remarks>
        public static void SetBackend(IGameControllerBackend backend)
        {
            _current = backend;
        }

        /// <summary>
        /// Registers a backend to be used when the Apple native library is not available on this build target.
        /// </summary>
        /// <remarks>
        /// Optional integration assemblies call this from a <c>RuntimeInitializeOnLoadMethod</c> during subsystem
        /// registration, which runs before any game code can touch <c>GCControllerService</c>. Registering does not displace
        /// the Apple native backend, and does not displace a backend set explicitly through <c>SetBackend</c>.
        /// </remarks>
        public static void RegisterFallback(IGameControllerBackend backend)
        {
            _registeredFallback = backend;
        }

        private static IGameControllerBackend Resolve()
        {
            if (AppleNativeGameControllerBackend.IsSupported)
            {
                return new AppleNativeGameControllerBackend();
            }

            return _registeredFallback ?? new NullGameControllerBackend();
        }
    }
}
