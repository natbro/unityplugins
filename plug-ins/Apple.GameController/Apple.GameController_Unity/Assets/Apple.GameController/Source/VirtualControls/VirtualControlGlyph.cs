using UnityEngine;
using UnityEngine.Events;

namespace Apple.GameController.Controller
{
    /// <summary>
    /// Labels an on-screen control with the same glyph the game uses for its prompts.
    /// </summary>
    /// <remarks>
    /// Put this beside a <see cref="VirtualStick"/> or <see cref="VirtualButton"/> and it works out which input that
    /// control drives, asks the active <see cref="ControllerGlyphCollection"/> for the matching artwork, and publishes
    /// it. Nothing new to author: an on-screen button shows the same face as the prompt in the pause menu, and a
    /// project that swapped in its own art gets that art here too.
    ///
    /// Deliberately not bound to a particular renderer. uGUI is an optional package rather than a guaranteed one, and
    /// a project may be drawing its interface with UI Toolkit or something of its own, so forcing a dependency to set
    /// one field would be the wrong trade for a package. The sprite is exposed as a property and through
    /// <see cref="GlyphChanged"/>; wiring that to a uGUI Image is one line in the inspector, and the same event works
    /// for any other renderer.
    /// </remarks>
    [AddComponentMenu("Apple/GameController/Virtual Control Glyph")]
    public class VirtualControlGlyph : MonoBehaviour
    {
        [Tooltip("Control whose input this glyph represents. Left empty, the nearest one on this object or a parent " +
                 "is used, which is what lets the glyph live on a child of the control so it can be positioned and " +
                 "sized independently.")]
        public VirtualControl Control;

        [Tooltip("Which controller family's artwork to show. A virtual controller belongs to none of them, so this " +
                 "should match whatever family the rest of the game's prompts use. Unknown uses the collection's " +
                 "generic fallback.")]
        public GCControllerType PresentAs = GCControllerType.Unknown;

        [Tooltip("Automatic and AlwaysOriginal use the solid artwork; AlwaysTemplate prefers the outline.")]
        public GCControllerRenderingMode RenderingMode = GCControllerRenderingMode.Automatic;

        [Tooltip("Overrides the input taken from the control on this object. Leave as the control's own input unless " +
                 "this glyph should show something other than what the control drives.")]
        public bool OverrideInput;

        [Tooltip("Input to show artwork for, when Override Input is on.")]
        public GCControllerInputName Input = GCControllerInputName.ButtonSouth;

        [Tooltip("Raised whenever the glyph resolves or changes. Hook a uGUI Image's sprite setter here, or anything " +
                 "else that draws.")]
        public UnityEvent<Sprite> GlyphChanged = new UnityEvent<Sprite>();

        private VirtualControl _control;
        private Sprite _glyph;
        private bool _resolved;

        /// <summary>
        /// The artwork for this control, or null when no collection is installed or none covers this input.
        /// </summary>
        /// <remarks>
        /// Null is a normal answer rather than an error. Not every input exists on every controller, and a game that
        /// installs no glyph collection gets null throughout, which callers should treat as "draw a label instead".
        /// </remarks>
        public Sprite Glyph
        {
            get
            {
                if (!_resolved)
                {
                    Resolve();
                }

                return _glyph;
            }
        }

        /// <summary>
        /// The input this glyph represents, taken from the control unless overridden.
        /// </summary>
        public GCControllerInputName ResolvedInput
        {
            get
            {
                if (OverrideInput)
                {
                    return Input;
                }

                switch (ResolvedControl)
                {
                    case VirtualButton button:
                        return button.Input;
                    case VirtualStick stick:
                        return stick.Input;
                    default:
                        return Input;
                }
            }
        }

        /// <summary>
        /// The control this glyph reads its input from, searching upward so a glyph can sit on a child.
        /// </summary>
        private VirtualControl ResolvedControl
        {
            get
            {
                if (Control != null)
                {
                    return Control;
                }

                return _control != null ? _control : _control = GetComponentInParent<VirtualControl>();
            }
        }

        private void OnEnable() => Resolve();

        /// <summary>
        /// Looks the glyph up again and republishes it. Call after changing the collection or the family shown.
        /// </summary>
        public void Resolve()
        {
            _resolved = true;

            var glyph = ControllerGlyphs.GetSpriteForInputName(PresentAs, ResolvedInput, RenderingMode);
            if (glyph == _glyph)
            {
                return;
            }

            _glyph = glyph;
            GlyphChanged?.Invoke(_glyph);
        }

        private void OnValidate()
        {
            // Keep the inspector honest while someone is changing the family or input.
            if (isActiveAndEnabled && Application.isPlaying)
            {
                Resolve();
            }
        }
    }
}
