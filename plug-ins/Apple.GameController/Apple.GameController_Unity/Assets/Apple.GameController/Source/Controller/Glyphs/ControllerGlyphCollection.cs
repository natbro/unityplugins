using System;
using UnityEngine;

namespace Apple.GameController.Controller
{
    /// <summary>
    /// A set of <see cref="ControllerGlyphMap"/> assets covering several controller families, with a generic fallback.
    /// </summary>
    /// <remarks>
    /// Lookup narrows from specific to general, the same way Apple's SF Symbols do and the same way Rewired's glyph sets
    /// behave: the map for the exact controller family first, then the generic map. A controller nobody has art for still
    /// shows something recognizable rather than nothing.
    /// </remarks>
    [CreateAssetMenu(fileName = "ControllerGlyphCollection", menuName = "Apple/GameController/Controller Glyph Collection")]
    public class ControllerGlyphCollection : ScriptableObject
    {
        [Tooltip("Per-family glyph maps. The first map whose ControllerType matches the connected controller is used.")]
        public ControllerGlyphMap[] Maps = Array.Empty<ControllerGlyphMap>();

        [Tooltip("Used when no map matches the controller family, or when the matching map has no art for the input.")]
        public ControllerGlyphMap GenericFallback;

        /// <summary>
        /// Retrieves artwork for an input as a sprite, narrowing the same way <see cref="GetGlyph"/> does.
        /// </summary>
        public Sprite GetSprite(GCControllerType controllerType, GCControllerInputName inputName, GCControllerRenderingMode renderingMode)
        {
            foreach (var map in Maps)
            {
                if (map == null || map.ControllerType != controllerType)
                {
                    continue;
                }

                var sprite = map.GetSprite(inputName, renderingMode);
                if (sprite != null)
                {
                    return sprite;
                }

                break;
            }

            return GenericFallback != null ? GenericFallback.GetSprite(inputName, renderingMode) : null;
        }

        /// <summary>
        /// Retrieves artwork for an input on a given controller family, or null when nothing in this collection covers it.
        /// </summary>
        public Texture2D GetGlyph(GCControllerType controllerType, GCControllerInputName inputName, GCControllerRenderingMode renderingMode)
        {
            foreach (var map in Maps)
            {
                if (map == null || map.ControllerType != controllerType)
                {
                    continue;
                }

                var glyph = map.GetGlyph(inputName, renderingMode);
                if (glyph != null)
                {
                    return glyph;
                }

                // The family matched but has no art for this input. Keep going: another map for the same family may
                // cover it, and the generic fallback below is better than returning nothing.
                break;
            }

            return GenericFallback != null ? GenericFallback.GetGlyph(inputName, renderingMode) : null;
        }
    }
}
