using UnityEditor;
using UnityEngine;

namespace Apple.GameController.Editor
{
    /// <summary>
    /// Gives glyph artwork import settings suited to input prompts, so it looks right at whatever size a game draws it.
    /// </summary>
    /// <remarks>
    /// Unity's defaults are tuned for 3D surfaces and leave glyphs aliasing badly when a 512px source is drawn at 48px in
    /// a UI, which is the common case for a prompt. The settings applied here fix that, and in particular mipmaps are on
    /// so the GPU has something sensible to sample when the glyph is drawn far below its native size. That is what makes
    /// rasterizing at 256 or 512 safe: the same asset serves a small inline prompt and a large remapping screen, and the
    /// texture importer's per-platform Max Size can scale the whole set down at build time without touching the source.
    ///
    /// Applied only on first import, when a texture has no meta file yet. Anything a project changes afterwards is left
    /// alone rather than reverted on the next reimport.
    /// </remarks>
    public class ControllerGlyphTexturePostprocessor : AssetPostprocessor
    {
        private const string GlyphFolderName = "Kenney Input Glyphs";

        private void OnPreprocessTexture()
        {
            if (!assetPath.Contains(GlyphFolderName))
            {
                return;
            }

            var textureImporter = (TextureImporter)assetImporter;

            // importSettingsMissing is true only before a meta file exists, so this seeds defaults for newly imported
            // artwork and never overrides a choice someone made later.
            if (!textureImporter.importSettingsMissing)
            {
                return;
            }

            // Imported as sprites so the same authored file serves both consumers. The Texture2D stays the main
            // asset, which keeps GetSymbolForInputName's signature, and a Sprite sub-asset appears alongside it for
            // UI that wants one. Deriving a sprite at runtime instead would allocate, and storing only a sprite would
            // break the texture accessor the moment anyone packed these into an atlas.
            textureImporter.textureType = TextureImporterType.Sprite;
            textureImporter.spriteImportMode = SpriteImportMode.Single;

            // Glyphs are white on transparent and are meant to be tinted, so the alpha channel carries the shape.
            textureImporter.alphaSource = TextureImporterAlphaSource.FromInput;
            textureImporter.alphaIsTransparency = true;

            // The reason a higher-resolution source is worth rasterizing: with mipmaps, drawing a 512px glyph at 48px
            // stays smooth instead of shimmering on edges.
            textureImporter.mipmapEnabled = true;

            textureImporter.wrapMode = TextureWrapMode.Clamp;
            textureImporter.filterMode = FilterMode.Bilinear;

            // These are line art with hard edges, where block compression leaves visible artifacts around the glyph.
            // They are small enough that staying uncompressed costs little.
            textureImporter.textureCompression = TextureImporterCompression.Uncompressed;

            // Left at Unity's default so the full source resolution survives import. Projects that want smaller builds
            // lower Max Size per platform in the inspector, which is the right place for that decision.
        }
    }
}
