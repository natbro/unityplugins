using UnityEngine;

namespace Apple.GameController.Controller
{
    /// <summary>
    /// Chooses and exposes the <see cref="IVirtualControllerSink"/> that on-screen controls feed.
    /// </summary>
    /// <remarks>
    /// Mirrors how <c>GameControllerBackend</c> picks a read path, and for the same reason: the platform-specific piece
    /// registers itself, and everything else talks to whatever is current. Selection prefers an explicitly assigned
    /// sink, then the registered platform sink, then one that discards.
    /// </remarks>
    public static class VirtualControllerSinks
    {
        private static IVirtualControllerSink _current;
        private static IVirtualControllerSink _registered;

        /// <summary>
        /// The sink currently in use, resolved on first access.
        /// </summary>
        public static IVirtualControllerSink Current
        {
            get
            {
                if (_current == null)
                {
                    _current = Resolve();
                    Debug.Log($"[Apple.GameController] Using virtual controller sink: {_current.Name}");
                }

                return _current;
            }
        }

        /// <summary>
        /// Replaces the sink. Intended for tests and for projects supplying their own.
        /// </summary>
        /// <remarks>
        /// Disconnects whatever was in use first, so a controller created by the previous sink does not outlive it.
        /// Passing null restores automatic selection on next access.
        /// </remarks>
        public static void SetSink(IVirtualControllerSink sink)
        {
            if (_current != null && _current != sink && _current.IsConnected)
            {
                _current.Disconnect();
            }

            _current = sink;
        }

        private static IVirtualControllerSink Resolve()
        {
            // Checked directly rather than left to registration order. Both sinks would otherwise register during
            // subsystem registration, where the order between them is not defined, and the winner would vary. On
            // Apple platforms this one is preferred because it produces a real GCController that the native backend
            // reads, rather than a synthesized gamepad standing in for one.
            if (AppleVirtualControllerSink.IsSupported)
            {
                return new AppleVirtualControllerSink();
            }

            return _registered ?? new NullVirtualControllerSink();
        }

        /// <summary>
        /// Registers the sink to use when nothing has been assigned explicitly.
        /// </summary>
        /// <remarks>
        /// Platform integrations call this during subsystem registration, which runs before any game code can reach a
        /// control surface.
        /// </remarks>
        public static void Register(IVirtualControllerSink sink)
        {
            _registered = sink;
        }
    }
}
