using Apple.GameController.Controller;
using UnityEngine;
using UnityEngine.UI;

namespace Apple.GameController.Samples
{
    /// <summary>
    /// Puts a resolved control glyph onto a uGUI Image.
    /// </summary>
    /// <remarks>
    /// The adapter the plug-in deliberately does not ship. VirtualControlGlyph publishes a sprite without knowing what
    /// draws it, because uGUI is an optional package and a project may be using UI Toolkit or its own renderer. This is
    /// the uGUI half, and it is short enough to show what the equivalent costs for any other renderer.
    ///
    /// The Image is hidden when no glyph resolves, which happens when no glyph collection is installed or when the
    /// input genuinely does not exist on the family being shown -- an Image with no sprite draws a solid white box,
    /// which reads as a broken control rather than an unlabelled one. <see cref="Fallback"/> is shown instead, so a
    /// button without artwork still says which button it is.
    /// </remarks>
    [RequireComponent(typeof(VirtualControlGlyph))]
    public class GlyphImageBinder : MonoBehaviour
    {
        [Tooltip("Image to draw the glyph into. Defaults to an Image on this object.")]
        public Image Target;

        [Tooltip("Shown only while no glyph resolves. A text label, usually, so an unlabelled button is still "
                 + "identifiable rather than blank.")]
        public GameObject Fallback;

        private VirtualControlGlyph _glyph;

        private void Awake()
        {
            _glyph = GetComponent<VirtualControlGlyph>();

            if (Target == null)
            {
                Target = GetComponent<Image>();
            }
        }

        private void OnEnable()
        {
            _glyph.GlyphChanged.AddListener(Apply);
            Apply(_glyph.Glyph);
        }

        private void OnDisable()
        {
            _glyph.GlyphChanged.RemoveListener(Apply);
        }

        private void Apply(Sprite sprite)
        {
            if (Target == null)
            {
                return;
            }

            Target.sprite = sprite;
            Target.enabled = sprite != null;

            if (Fallback != null)
            {
                Fallback.SetActive(sprite == null);
            }
        }
    }
}
