using UnityEngine;

namespace Apple.GameController.Controller
{
    /// <summary>
    /// Sink used where no platform mechanism exists to turn on-screen values into a controller.
    /// </summary>
    /// <remarks>
    /// Exists so the control UI is safe to leave in a scene on any platform. It accepts and discards everything, and
    /// reports <c>IsAvailable</c> false so a game can hide the controls rather than show ones that do nothing.
    /// </remarks>
    public sealed class NullVirtualControllerSink : IVirtualControllerSink
    {
        public string Name => "None";
        public bool IsAvailable => false;
        public bool IsConnected => false;

        public void Connect()
        {
        }

        public void Disconnect()
        {
        }

        public void SetButton(GCControllerInputName input, float value)
        {
        }

        public void SetDirectionPad(GCControllerInputName input, Vector2 position)
        {
        }

        public void Commit()
        {
        }
    }
}
