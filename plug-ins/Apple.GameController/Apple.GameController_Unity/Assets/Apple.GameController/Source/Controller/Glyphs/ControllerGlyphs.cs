using UnityEngine;

namespace Apple.GameController.Controller
{
    /// <summary>
    /// The glyph artwork used on platforms where the operating system does not supply input symbols.
    /// </summary>
    /// <remarks>
    /// On Apple platforms the GameController framework returns SF Symbols drawn for the exact controller in the player's
    /// hands, and nothing here is consulted. Elsewhere there is no such service, so a game that wants to show "press A"
    /// has to bring its own art. Assign a collection and <c>GCController.GetSymbolForInputName</c> starts answering on
    /// those platforms too.
    ///
    /// Assign it either by dropping a <see cref="ControllerGlyphSource"/> component into the first scene, or from code
    /// before the first glyph request:
    /// <code>
    /// ControllerGlyphs.Collection = myCollection;
    /// </code>
    /// Leaving it unassigned is a supported state: glyph requests return null, callers fall back to text prompts, and
    /// because nothing references the art Unity strips it from the build.
    /// </remarks>
    public static class ControllerGlyphs
    {
        /// <summary>
        /// The active glyph collection, or null when the game supplies no artwork.
        /// </summary>
        public static ControllerGlyphCollection Collection { get; set; }

        /// <summary>
        /// True when artwork is available, which is what a backend reports through <c>SupportsSymbols</c>.
        /// </summary>
        public static bool HasCollection => Collection != null;

        /// <summary>
        /// Retrieves artwork for an input as a sprite, for UI that wants one rather than a texture.
        /// </summary>
        /// <remarks>
        /// Used by the on-screen controls to label themselves from the same collection a game uses for its prompts,
        /// so an on-screen button matches whatever family the rest of the interface is showing.
        /// </remarks>
        public static Sprite GetSpriteForInputName(GCControllerType controllerType, GCControllerInputName inputName, GCControllerRenderingMode renderingMode)
        {
            var collection = Collection;
            return collection != null ? collection.GetSprite(controllerType, inputName, renderingMode) : null;
        }

        /// <summary>
        /// Retrieves artwork for an input on a specific controller, or null when none is available.
        /// </summary>
        /// <remarks>
        /// <paramref name="symbolScale"/> is accepted so that this matches the shape of the Apple native call, but it does
        /// not select between sizes: a collection holds one resolution per input and the UI scales it. The bundled Kenney
        /// sample is 128 pixels square, which scales down cleanly to any prompt size in use.
        /// </remarks>
        public static Texture2D GetSymbolForInputName(GCControllerHandle controllerHandle, GCControllerInputName inputName, GCControllerSymbolScale symbolScale, GCControllerRenderingMode renderingMode)
        {
            var collection = Collection;
            if (collection == null)
            {
                return null;
            }

            return collection.GetGlyph(controllerHandle.GetControllerType(), inputName, renderingMode);
        }
    }
}
