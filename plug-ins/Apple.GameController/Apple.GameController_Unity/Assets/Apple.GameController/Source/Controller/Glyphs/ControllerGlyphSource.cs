using UnityEngine;

namespace Apple.GameController.Controller
{
    /// <summary>
    /// Installs a <see cref="ControllerGlyphCollection"/> so input glyphs are available on non-Apple platforms.
    /// </summary>
    /// <remarks>
    /// Put one in the first scene that needs input prompts and assign the collection. Doing it through a component rather
    /// than a Resources lookup is deliberate: it gives the build pipeline a real reference to follow, so the artwork ships
    /// only in games that actually wire it up, and it leaves the choice of art to the project.
    /// </remarks>
    [AddComponentMenu("Apple/GameController/Controller Glyph Source")]
    [DisallowMultipleComponent]
    public class ControllerGlyphSource : MonoBehaviour
    {
        [Tooltip("Glyph artwork to use on platforms where the OS does not supply input symbols. Ignored on Apple platforms, which use SF Symbols.")]
        public ControllerGlyphCollection Collection;

        [Tooltip("Keep this object alive across scene loads. Turn off if the first scene is the only one that needs prompts.")]
        public bool PersistAcrossScenes = true;

        private void Awake()
        {
            if (Collection == null)
            {
                Debug.LogWarning($"[Apple.GameController] {nameof(ControllerGlyphSource)} on '{name}' has no collection assigned, so input glyphs will be unavailable on platforms without SF Symbols.", this);
                return;
            }

            ControllerGlyphs.Collection = Collection;

            if (PersistAcrossScenes)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        private void OnDestroy()
        {
            // Only retract the collection if it is still the one in use, so a later source that replaced it is left alone.
            if (ControllerGlyphs.Collection == Collection)
            {
                ControllerGlyphs.Collection = null;
            }
        }
    }
}
