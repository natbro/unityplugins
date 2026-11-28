using System;
using System.Collections.Generic;
using UnityEngine;

namespace Apple.GameController.Controller
{
    /// <summary>
    /// Input glyphs for one family of controllers, such as Xbox or DualSense.
    /// </summary>
    /// <remarks>
    /// Apple platforms get glyphs from the operating system through SF Symbols, so this exists to cover the platforms that
    /// have no such service. Build these with Assets &gt; Create &gt; Apple &gt; GameController &gt; Controller Glyph Map, or let
    /// the Kenney glyph sample generate them.
    ///
    /// Nothing here belongs in a Resources folder. Assets under Resources are included in every player build whether or not
    /// anything references them, which would add the art to games that never show a glyph. Referenced normally, from a scene
    /// or from a component, Unity includes the art only in builds that can actually reach it.
    /// </remarks>
    [CreateAssetMenu(fileName = "ControllerGlyphMap", menuName = "Apple/GameController/Controller Glyph Map")]
    public class ControllerGlyphMap : ScriptableObject
    {
        /// <summary>
        /// One input and the artwork that represents it.
        /// </summary>
        [Serializable]
        public struct Entry
        {
            [Tooltip("The input this artwork represents.")]
            public GCControllerInputName InputName;

            [Tooltip("Solid artwork. Used for Automatic and AlwaysOriginal rendering modes.")]
            public Texture2D Filled;

            [Tooltip("Outline artwork. Used for the AlwaysTemplate rendering mode; falls back to Filled when empty.")]
            public Texture2D Outline;

            [Tooltip("Sprite for the same artwork as Filled. Populated automatically when glyph assets are generated.")]
            public Sprite FilledSprite;

            [Tooltip("Sprite for the same artwork as Outline. Populated automatically when glyph assets are generated.")]
            public Sprite OutlineSprite;
        }

        [Tooltip("The controller family these glyphs depict. Matched against GCControllerHandle.GetControllerType().")]
        public GCControllerType ControllerType = GCControllerType.Unknown;

        [Tooltip("Artwork for each input. Inputs with no entry return null, which callers should treat as 'no glyph'.")]
        public Entry[] Entries = Array.Empty<Entry>();

        private Dictionary<GCControllerInputName, Entry> _lookup;

        /// <summary>
        /// Retrieves the artwork for an input, or null when this map has no entry for it.
        /// </summary>
        /// <remarks>
        /// A null result is normal rather than an error. Not every input exists on every controller: an Xbox pad has no
        /// touchpad, so a map for it legitimately has nothing for the touchpad inputs.
        /// </remarks>
        public Texture2D GetGlyph(GCControllerInputName inputName, GCControllerRenderingMode renderingMode)
        {
            if (_lookup == null)
            {
                BuildLookup();
            }

            if (!_lookup.TryGetValue(inputName, out var entry))
            {
                return null;
            }

            // Outline artwork is optional, so a template request falls back to the solid art rather than returning nothing.
            return renderingMode == GCControllerRenderingMode.AlwaysTemplate && entry.Outline != null
                ? entry.Outline
                : entry.Filled;
        }

        /// <summary>
        /// Retrieves the artwork for an input as a sprite, or null when this map has no entry for it.
        /// </summary>
        /// <remarks>
        /// The same artwork as <see cref="GetGlyph"/>, in the form UI components want. Both come from one authored
        /// file, so nothing is duplicated and nothing is built at runtime. A map authored before sprites were carried,
        /// or wired to textures that were not imported as sprites, returns null here while still returning a texture.
        /// </remarks>
        public Sprite GetSprite(GCControllerInputName inputName, GCControllerRenderingMode renderingMode)
        {
            if (_lookup == null)
            {
                BuildLookup();
            }

            if (!_lookup.TryGetValue(inputName, out var entry))
            {
                return null;
            }

            return renderingMode == GCControllerRenderingMode.AlwaysTemplate && entry.OutlineSprite != null
                ? entry.OutlineSprite
                : entry.FilledSprite;
        }

        private void BuildLookup()
        {
            _lookup = new Dictionary<GCControllerInputName, Entry>(Entries.Length);
            foreach (var entry in Entries)
            {
                // Last entry wins, matching how the inspector list reads top to bottom.
                _lookup[entry.InputName] = entry;
            }
        }

        private void OnValidate()
        {
            // Entries are editable in the inspector, so discard the cache whenever the asset changes.
            _lookup = null;
        }
    }
}
