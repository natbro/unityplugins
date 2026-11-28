using System.Linq;
using System.Text;
using Apple.GameController.Controller;
using UnityEngine;
using UnityEngine.UI;

namespace Apple.GameController.Samples
{
    /// <summary>
    /// Drives the on-screen controls sample: installs glyph artwork, starts the controller service, shows what the
    /// controls are producing, and hands that state to the thing being steered.
    /// </summary>
    /// <remarks>
    /// Two halves, both needed. The readout is the diagnostic one: on-screen controls are easy to get subtly wrong --
    /// a stick that latches when a finger slides off, a second finger that steals the first control, a trigger that
    /// never reaches 1 -- and none of that is visible from the controls themselves. The actor is the one that makes
    /// the sample feel like anything: steering a capsule past landmarks shows whether the values are smooth and
    /// usable, which a column of numbers does not.
    ///
    /// Polling happens here and only here. <see cref="GCControllerService.PollAllControllers"/> is a per-frame
    /// operation, and letting each interested script call it would poll several times a frame and make what the
    /// readout showed depend on the order <c>Update</c> methods happened to run in.
    ///
    /// Note what is being exercised. The controls feed whichever <c>IVirtualControllerSink</c> is registered: on iOS
    /// 17 and later that is the Apple sink, so the values go out through <c>GCVirtualController</c> in its hidden mode
    /// and come back as a real <c>GCController</c>; everywhere else it is the Input System sink and they arrive as a
    /// synthesized gamepad. The <c>sink:</c> line says which path is live.
    /// </remarks>
    public class VirtualControlsSample : MonoBehaviour
    {
        [Tooltip("Glyph artwork for the on-screen controls. Leave empty to search the project for one, which is what " +
                 "makes the sample work straight after generating the Kenney glyph assets.")]
        public ControllerGlyphCollection Glyphs;

        [Tooltip("Which controller family the on-screen controls should label themselves as.")]
        public GCControllerType PresentGlyphsAs = GCControllerType.XboxOne;

        [Tooltip("Where the live input readout is written.")]
        public Text Readout;

        [Tooltip("Steered by whatever controller is connected. Optional; the readout works without it.")]
        public VirtualControlsSampleActor Actor;

        private readonly StringBuilder _builder = new StringBuilder(512);

        /// <summary>
        /// State of the first connected controller this frame, or all zeros when none is connected.
        /// </summary>
        public GCControllerInputState State { get; private set; }

        private void Awake()
        {
            if (Glyphs == null)
            {
                // Resources is the only way to find an asset at runtime without a direct reference, and the sample
                // deliberately holds none: a scene that referenced the artwork by GUID would break the moment the
                // sample was imported into a project, where those assets get new ones.
                Glyphs = Resources.Load<ControllerGlyphCollection>("KenneyGlyphCollection");
            }

            if (Glyphs != null)
            {
                ControllerGlyphs.Collection = Glyphs;
            }

            foreach (var glyph in FindObjectsOfType<VirtualControlGlyph>(includeInactive: true))
            {
                glyph.PresentAs = PresentGlyphsAs;
                glyph.Resolve();
            }

            GCControllerService.Initialize();
        }

        private void Update()
        {
            GCControllerService.PollAllControllers();
            var controllers = GCControllerService.GetConnectedControllers().ToArray();

            // First connected controller wins. A physical controller plugged in alongside the on-screen ones is worth
            // seeing in the readout, but steering from two at once would only be confusing.
            State = controllers.Length > 0 ? controllers[0].InputState : default;

            if (Actor != null)
            {
                Actor.Apply(State, Time.deltaTime);
            }

            WriteReadout(controllers);
        }

        private void WriteReadout(GCController[] controllers)
        {
            if (Readout == null)
            {
                return;
            }

            _builder.Clear();

            var sink = VirtualControllerSinks.Current;
            _builder.AppendLine($"sink: {sink.Name}");
            _builder.AppendLine($"avail {sink.IsAvailable}  conn {sink.IsConnected}  pads {controllers.Length}");

            if (Glyphs == null)
            {
                _builder.AppendLine("glyphs: none. Build Kenney Glyph Assets.");
            }

            if (controllers.Length == 0)
            {
                _builder.AppendLine("no controller: the sink never connected.");
            }

            // Lines are kept short on purpose: the panel is stretched to the screen, and in physical units a phone in
            // landscape is only around 400 wide, so a line written for a comfortable-looking editor width wraps.
            foreach (var controller in controllers)
            {
                var state = controller.InputState;
                _builder.AppendLine($"[{controller.Handle.VendorName}]");
                _builder.AppendLine($"  move {state.ThumbstickLeftHorizontal,5:F2},{state.ThumbstickLeftVertical,5:F2}" +
                                    $"   look {state.ThumbstickRightHorizontal,5:F2},{state.ThumbstickRightVertical,5:F2}");
                _builder.AppendLine($"  trig {state.ShoulderLeftBack,5:F2},{state.ShoulderRightBack,5:F2}" +
                                    $"   LB {Bit(state.ShoulderLeftFront)} RB {Bit(state.ShoulderRightFront)}" +
                                    $" menu {Bit(state.ButtonMenu)}");
            }

            Readout.text = _builder.ToString();
        }

        private static string Bit(float value) => value >= 0.5f ? "#" : ".";
    }
}
