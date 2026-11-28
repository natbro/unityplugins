using System.Collections.Generic;
using System.IO;
using System.Linq;
using Apple.GameController.Controller;
using UnityEditor;
using UnityEngine;

namespace Apple.GameController.Editor
{
    /// <summary>
    /// Builds <see cref="ControllerGlyphMap"/> and <see cref="ControllerGlyphCollection"/> assets from Kenney's
    /// Input Prompts artwork.
    /// </summary>
    /// <remarks>
    /// Kenney's pack is CC0 and names every file predictably, so the mapping from an input to a file is a table rather
    /// than something anyone should wire by hand across four controller families. Import the "Kenney Input Glyphs" sample
    /// through the Package Manager, then run Apple &gt; GameController &gt; Build Kenney Glyph Assets.
    ///
    /// The generated assets live next to the artwork, in the project rather than in the package, so they are the project's
    /// to edit, re-point at different art, or delete.
    /// </remarks>
    public static class KenneyGlyphImporter
    {
        private const string SampleFolderName = "Kenney Input Glyphs";
        private const string MenuPath = "Apple/GameController/Build Kenney Glyph Assets";

        /// <summary>
        /// Which Kenney file represents each input, per controller family.
        /// </summary>
        /// <remarks>
        /// A null entry means that controller genuinely has no such input: an Xbox pad has no touchpad, so those rows are
        /// absent rather than pointed at stand-in art that would mislead a player.
        /// </remarks>
        private static readonly Dictionary<GCControllerType, Dictionary<GCControllerInputName, string>> GlyphNames =
            new Dictionary<GCControllerType, Dictionary<GCControllerInputName, string>>
            {
                [GCControllerType.XboxOne] = new Dictionary<GCControllerInputName, string>
                {
                    [GCControllerInputName.ButtonHome] = "xbox_guide",
                    [GCControllerInputName.ButtonMenu] = "xbox_button_menu",
                    [GCControllerInputName.ButtonOptions] = "xbox_button_view",
                    [GCControllerInputName.ButtonSouth] = "xbox_button_a",
                    [GCControllerInputName.ButtonEast] = "xbox_button_b",
                    [GCControllerInputName.ButtonNorth] = "xbox_button_y",
                    [GCControllerInputName.ButtonWest] = "xbox_button_x",
                    [GCControllerInputName.ShoulderLeftFront] = "xbox_lb",
                    [GCControllerInputName.ShoulderLeftBack] = "xbox_lt",
                    [GCControllerInputName.ShoulderRightFront] = "xbox_rb",
                    [GCControllerInputName.ShoulderRightBack] = "xbox_rt",
                    [GCControllerInputName.DpadHorizontal] = "xbox_dpad_horizontal",
                    [GCControllerInputName.DpadVertical] = "xbox_dpad_vertical",
                    [GCControllerInputName.DpadLeft] = "xbox_dpad_left",
                    [GCControllerInputName.DpadRight] = "xbox_dpad_right",
                    [GCControllerInputName.DpadUp] = "xbox_dpad_up",
                    [GCControllerInputName.DpadDown] = "xbox_dpad_down",
                    [GCControllerInputName.ThumbstickLeftHorizontal] = "xbox_stick_l_horizontal",
                    [GCControllerInputName.ThumbstickLeftVertical] = "xbox_stick_l_vertical",
                    [GCControllerInputName.ThumbstickLeftButton] = "xbox_stick_l_press",
                    [GCControllerInputName.ThumbstickRightHorizontal] = "xbox_stick_r_horizontal",
                    [GCControllerInputName.ThumbstickRightVertical] = "xbox_stick_r_vertical",
                    [GCControllerInputName.ThumbstickRightButton] = "xbox_stick_r_press",
                },

                // DualShock 4. Share and Options are the PS4 names for the pair either side of the touchpad.
                [GCControllerType.DualShock] = PlayStationGlyphs("playstation4_button_share", "playstation4_button_options", "playstation4_touchpad_press", "playstation4_touchpad"),

                // DualSense. Sony renamed Share to Create on PS5, and the artwork follows.
                [GCControllerType.DualSense] = PlayStationGlyphs("playstation5_button_create", "playstation5_button_options", "playstation5_touchpad_press", "playstation5_touchpad"),

                // Anything unrecognized. Kenney's generic set has no d-pad or face-button art, so this covers only the
                // inputs it can honestly depict and leaves the rest to return null.
                [GCControllerType.Unknown] = new Dictionary<GCControllerInputName, string>
                {
                    [GCControllerInputName.ThumbstickLeftHorizontal] = "generic_stick_horizontal",
                    [GCControllerInputName.ThumbstickLeftVertical] = "generic_stick_vertical",
                    [GCControllerInputName.ThumbstickLeftButton] = "generic_stick_press",
                    [GCControllerInputName.ThumbstickRightHorizontal] = "generic_stick_horizontal",
                    [GCControllerInputName.ThumbstickRightVertical] = "generic_stick_vertical",
                    [GCControllerInputName.ThumbstickRightButton] = "generic_stick_press",
                    [GCControllerInputName.ButtonSouth] = "generic_button",
                    [GCControllerInputName.ButtonEast] = "generic_button",
                    [GCControllerInputName.ButtonNorth] = "generic_button",
                    [GCControllerInputName.ButtonWest] = "generic_button",
                    [GCControllerInputName.ShoulderLeftFront] = "generic_button_trigger_a",
                    [GCControllerInputName.ShoulderLeftBack] = "generic_button_trigger_b",
                    [GCControllerInputName.ShoulderRightFront] = "generic_button_trigger_a",
                    [GCControllerInputName.ShoulderRightBack] = "generic_button_trigger_b",
                },
            };

        private static Dictionary<GCControllerInputName, string> PlayStationGlyphs(string optionsLeft, string optionsRight, string touchpadPress, string touchpad)
        {
            return new Dictionary<GCControllerInputName, string>
            {
                [GCControllerInputName.ButtonHome] = "playstation_button_analog",
                [GCControllerInputName.ButtonMenu] = optionsRight,
                [GCControllerInputName.ButtonOptions] = optionsLeft,
                [GCControllerInputName.ButtonSouth] = "playstation_button_cross",
                [GCControllerInputName.ButtonEast] = "playstation_button_circle",
                [GCControllerInputName.ButtonNorth] = "playstation_button_triangle",
                [GCControllerInputName.ButtonWest] = "playstation_button_square",
                [GCControllerInputName.ShoulderLeftFront] = "playstation_trigger_l1",
                [GCControllerInputName.ShoulderLeftBack] = "playstation_trigger_l2",
                [GCControllerInputName.ShoulderRightFront] = "playstation_trigger_r1",
                [GCControllerInputName.ShoulderRightBack] = "playstation_trigger_r2",
                [GCControllerInputName.DpadHorizontal] = "playstation_dpad_horizontal",
                [GCControllerInputName.DpadVertical] = "playstation_dpad_vertical",
                [GCControllerInputName.DpadLeft] = "playstation_dpad_left",
                [GCControllerInputName.DpadRight] = "playstation_dpad_right",
                [GCControllerInputName.DpadUp] = "playstation_dpad_up",
                [GCControllerInputName.DpadDown] = "playstation_dpad_down",
                [GCControllerInputName.ThumbstickLeftHorizontal] = "playstation_stick_l_horizontal",
                [GCControllerInputName.ThumbstickLeftVertical] = "playstation_stick_l_vertical",
                [GCControllerInputName.ThumbstickLeftButton] = "playstation_button_l3",
                [GCControllerInputName.ThumbstickRightHorizontal] = "playstation_stick_r_horizontal",
                [GCControllerInputName.ThumbstickRightVertical] = "playstation_stick_r_vertical",
                [GCControllerInputName.ThumbstickRightButton] = "playstation_button_r3",
                [GCControllerInputName.TouchpadButton] = touchpadPress,
                [GCControllerInputName.TouchpadPrimaryHorizontal] = touchpad,
                [GCControllerInputName.TouchpadPrimaryVertical] = touchpad,
                [GCControllerInputName.TouchpadSecondaryHorizontal] = touchpad,
                [GCControllerInputName.TouchpadSecondaryVertical] = touchpad,
            };
        }

        [MenuItem(MenuPath, isValidateFunction: true)]
        private static bool ValidateBuild() => FindSampleFolder() != null;

        [MenuItem(MenuPath)]
        public static void Build()
        {
            var sampleFolder = FindSampleFolder();
            if (sampleFolder == null)
            {
                EditorUtility.DisplayDialog(
                    "Kenney glyph artwork not found",
                    $"Could not find a folder named \"{SampleFolderName}\" in this project.\n\n" +
                    "Import it from the Package Manager: select Apple.GameController, open Samples, and import " +
                    "\"Kenney Input Glyphs\".",
                    "OK");
                return;
            }

            var textures = LoadTexturesByName(sampleFolder);
            if (textures.Count == 0)
            {
                Debug.LogError($"[Apple.GameController] Found \"{sampleFolder}\" but it contains no textures.");
                return;
            }

            // The postprocessor only seeds import settings on first import, so artwork brought in before glyphs
            // carried sprites still has none. Building glyph assets is an explicit request, which makes it the right
            // moment to correct that rather than leaving half the pipeline empty.
            EnsureSpriteImport(textures.Values);

            var maps = new List<ControllerGlyphMap>();
            ControllerGlyphMap genericMap = null;
            var missing = new List<string>();

            foreach (var family in GlyphNames)
            {
                var map = BuildMap(sampleFolder, family.Key, family.Value, textures, missing);
                if (family.Key == GCControllerType.Unknown)
                {
                    genericMap = map;
                }
                else
                {
                    maps.Add(map);
                }
            }

            var collectionPath = $"{sampleFolder}/KenneyGlyphCollection.asset";
            var collection = AssetDatabase.LoadAssetAtPath<ControllerGlyphCollection>(collectionPath);
            if (collection == null)
            {
                collection = ScriptableObject.CreateInstance<ControllerGlyphCollection>();
                AssetDatabase.CreateAsset(collection, collectionPath);
            }

            collection.Maps = maps.ToArray();
            collection.GenericFallback = genericMap;
            EditorUtility.SetDirty(collection);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (missing.Count > 0)
            {
                Debug.LogWarning($"[Apple.GameController] {missing.Count} glyph file(s) were not found and were skipped:\n  {string.Join("\n  ", missing.Take(20))}");
            }

            Debug.Log($"[Apple.GameController] Built {maps.Count + 1} glyph map(s) and a collection at {collectionPath}. " +
                      "Assign it to a Controller Glyph Source component, or set ControllerGlyphs.Collection from code.");
            Selection.activeObject = collection;
            EditorGUIUtility.PingObject(collection);
        }

        private static ControllerGlyphMap BuildMap(string folder, GCControllerType controllerType, Dictionary<GCControllerInputName, string> names, Dictionary<string, Texture2D> textures, List<string> missing)
        {
            var path = $"{folder}/KenneyGlyphMap_{controllerType}.asset";
            var map = AssetDatabase.LoadAssetAtPath<ControllerGlyphMap>(path);
            if (map == null)
            {
                map = ScriptableObject.CreateInstance<ControllerGlyphMap>();
                AssetDatabase.CreateAsset(map, path);
            }

            var entries = new List<ControllerGlyphMap.Entry>();
            foreach (var pair in names)
            {
                if (!textures.TryGetValue(pair.Value, out var filled))
                {
                    missing.Add(pair.Value);
                    continue;
                }

                // Kenney ships an "_outline" companion for most glyphs, which is the natural fit for template rendering.
                textures.TryGetValue(pair.Value + "_outline", out var outline);

                entries.Add(new ControllerGlyphMap.Entry
                {
                    InputName = pair.Key,
                    Filled = filled,
                    Outline = outline,
                    FilledSprite = LoadSprite(filled),
                    OutlineSprite = LoadSprite(outline),
                });
            }

            map.ControllerType = controllerType;
            map.Entries = entries.ToArray();
            EditorUtility.SetDirty(map);

            return map;
        }

        /// <summary>
        /// Re-imports any glyph texture that is not yet sprite-typed, so both halves of each entry can be filled.
        /// </summary>
        private static void EnsureSpriteImport(IEnumerable<Texture2D> textures)
        {
            var corrected = 0;

            foreach (var texture in textures)
            {
                var path = AssetDatabase.GetAssetPath(texture);
                if (AssetImporter.GetAtPath(path) is not TextureImporter importer ||
                    importer.textureType == TextureImporterType.Sprite)
                {
                    continue;
                }

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.SaveAndReimport();
                corrected++;
            }

            if (corrected > 0)
            {
                Debug.Log($"[Apple.GameController] Re-imported {corrected} glyph texture(s) as sprites so the generated maps can carry both forms.");
            }
        }

        /// <summary>
        /// The sprite sub-asset belonging to a glyph texture, or null if it has none.
        /// </summary>
        private static Sprite LoadSprite(Texture2D texture)
        {
            if (texture == null)
            {
                return null;
            }

            var path = AssetDatabase.GetAssetPath(texture);
            return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Dictionary<string, Texture2D> LoadTexturesByName(string folder)
        {
            var result = new Dictionary<string, Texture2D>();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (texture != null)
                {
                    result[Path.GetFileNameWithoutExtension(path)] = texture;
                }
            }

            return result;
        }

        private static string FindSampleFolder()
        {
            // The sample lands under Assets/Samples/... by default, but projects move samples around, so search for it.
            foreach (var guid in AssetDatabase.FindAssets(SampleFolderName))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetDatabase.IsValidFolder(path) && Path.GetFileName(path) == SampleFolderName)
                {
                    return path;
                }
            }

            return null;
        }
    }
}
