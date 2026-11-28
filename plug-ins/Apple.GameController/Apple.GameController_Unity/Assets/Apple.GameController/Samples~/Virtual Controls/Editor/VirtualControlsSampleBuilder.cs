using Apple.GameController.Controller;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Apple.GameController.Samples.Editor
{
    /// <summary>
    /// Builds the on-screen controls sample scene: a steerable capsule, a field of landmarks, and a gamepad layout.
    /// </summary>
    /// <remarks>
    /// The scene is generated rather than shipped as hand-authored YAML so that it can be read, changed and rebuilt.
    /// It also keeps the scene free of references to imported artwork: asset references are stored as GUIDs, and the
    /// artwork gets fresh ones each time the sample is imported into a project, so a scene that pointed at sprites
    /// directly would arrive broken. Everything visual here is either a built-in Unity asset or resolved at runtime
    /// through <c>VirtualControlGlyph</c>.
    ///
    /// Designed for landscape. A twin-stick layout needs two sticks, a face cluster and four shoulders along one
    /// edge, and on a phone held upright there is no arrangement of those that leaves a thumb able to reach them all.
    /// Rather than compromise both orientations, the sample asks for landscape and lays out for it.
    /// </remarks>
    public static class VirtualControlsSampleBuilder
    {
        private const string MenuPath = "Apple/GameController/Rebuild Virtual Controls Sample Scene";
        private const string SceneName = "VirtualControlsSample";

        // Sizes and positions below are in units of a seventy-second of an inch, because the canvas is scaled to a
        // constant physical size rather than to the screen. Touch controls have a correct physical size -- a thumb's
        // -- so asking for that directly is both simpler than picking a reference resolution and right on every
        // device; a reference resolution has to pick an orientation, and matching height shrinks a portrait design to
        // nothing when it is rotated to landscape.
        //
        // These are NOT iOS points. Unity's Unit.Points is a seventy-second of an inch; an iOS point is about a
        // hundred and sixtieth, so an iPhone in landscape is around 400 by 185 units, not 852 by 393. Writing the
        // layout in iOS points makes everything a bit over twice its intended size, which is how the readout ended up
        // wider than the screen and clipped at both edges.
        private const float StickArea = 96f;
        private const float StickBase = 68f;
        private const float StickKnob = 34f;
        private const float StickRadius = 36f;
        private const float ShoulderWidth = 50f;
        private const float ShoulderHeight = 24f;
        private const float ReadoutMargin = 62f;
        // Sized so the panel still clears the sticks on the shortest landscape screen worth supporting,
        // an SE at 166 units tall, where there is only about 60 units of room above them.
        private const float ReadoutHeight = 56f;
        private const float ReadoutTop = 4f;

        [MenuItem(MenuPath)]
        public static void Build()
        {
            if (Circle == null || RoundedRect == null)
            {
                // Silent nulls here would just draw every control as a white box, which reads as a broken layout
                // rather than as a missing asset.
                Debug.LogError("[Apple.GameController] Unity's built-in UI skin did not resolve; controls would draw " +
                               "as plain boxes. Aborting rather than building a scene that looks broken.");
                return;
            }

            var path = ResolveScenePath();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var actor = CreateWorld();
            var canvas = CreateCanvas();
            var surface = canvas.gameObject.AddComponent<VirtualControlSurface>();

            // One stick per thumb, in the bottom corners. No face cluster: with four buttons crowded in beside the
            // right stick there was nothing left to show that the two sticks do different things, which is the whole
            // point of a twin-stick layout.
            CreateStick(canvas, "Left Stick", GCControllerInputName.ThumbstickLeftHorizontal,
                new Vector2(60f, 54f), TextAnchor.LowerLeft);
            CreateStick(canvas, "Right Stick", GCControllerInputName.ThumbstickRightHorizontal,
                new Vector2(60f, 54f), TextAnchor.LowerRight);

            // Shoulders and triggers in the top corners, where they are under the fingers already wrapped around the
            // device. Left ones on the left, which an earlier layout got wrong by anchoring everything to one corner
            // and then taking the absolute value of the offset, so LB and RB resolved to the same point.
            CreateButton(canvas, "LB", GCControllerInputName.ShoulderLeftFront,
                new Vector2(30f, 17f), TextAnchor.UpperLeft, ShoulderWidth, ShoulderHeight);
            CreateButton(canvas, "RB", GCControllerInputName.ShoulderRightFront,
                new Vector2(30f, 17f), TextAnchor.UpperRight, ShoulderWidth, ShoulderHeight);

            // Ramped so the analog range is reachable by holding, which is the only way a touch control can express one.
            CreateButton(canvas, "LT", GCControllerInputName.ShoulderLeftBack,
                new Vector2(30f, 45f), TextAnchor.UpperLeft, ShoulderWidth, ShoulderHeight, 0.35f);
            CreateButton(canvas, "RT", GCControllerInputName.ShoulderRightBack,
                new Vector2(30f, 45f), TextAnchor.UpperRight, ShoulderWidth, ShoulderHeight, 0.35f);

            CreateButton(canvas, "Menu", GCControllerInputName.ButtonMenu,
                new Vector2(0f, 26f), TextAnchor.LowerCenter, 46f, 22f);

            var readout = CreateReadout(canvas);

            var driver = new GameObject("Sample", typeof(VirtualControlsSample));
            var sample = driver.GetComponent<VirtualControlsSample>();
            sample.Readout = readout;
            sample.Actor = actor;
            sample.PresentGlyphsAs = GCControllerType.XboxOne;

            // Left empty so the surface collects every control beneath it on enable.
            surface.Controls.Clear();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, path);
            AssetDatabase.Refresh();

            Debug.Log($"[Apple.GameController] Built the on-screen controls sample scene at {path}.");
            EditorUtility.FocusProjectWindow();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        }

        private static string ResolveScenePath()
        {
            // Written beside this script, wherever the sample was imported to.
            var script = AssetDatabase.FindAssets($"t:MonoScript {nameof(VirtualControlsSampleBuilder)}");
            if (script.Length > 0)
            {
                var editorFolder = System.IO.Path.GetDirectoryName(AssetDatabase.GUIDToAssetPath(script[0]));
                var sampleRoot = System.IO.Path.GetDirectoryName(editorFolder);
                if (!string.IsNullOrEmpty(sampleRoot))
                {
                    return $"{sampleRoot}/{SceneName}.unity";
                }
            }

            return $"Assets/{SceneName}.unity";
        }

        #region World
        /// <summary>
        /// Builds something to steer and something to steer it past.
        /// </summary>
        /// <remarks>
        /// The landmarks are not decoration. A capsule crossing a bare plane has nothing to be measured against and
        /// looks like it is standing still, so a scene with working controls and no landmarks reads as broken.
        /// </remarks>
        private static VirtualControlsSampleActor CreateWorld()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(12f, 1f, 12f);

            var posts = new GameObject("Landmarks");
            for (var x = -4; x <= 4; x++)
            {
                for (var z = -4; z <= 4; z++)
                {
                    // A gap in the middle, so the capsule starts in open ground rather than inside a post.
                    if (x == 0 && z == 0)
                    {
                        continue;
                    }

                    var height = 1.5f + Mathf.Abs(x + z) * 0.35f;
                    var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    post.name = $"Post {x},{z}";
                    post.transform.SetParent(posts.transform, worldPositionStays: false);
                    post.transform.position = new Vector3(x * 12f, height * 0.5f, z * 12f);
                    post.transform.localScale = new Vector3(1.6f, height, 1.6f);

                    // Colliders would need the movement to resolve against them, and the sample is about input, not
                    // about character physics.
                    Object.DestroyImmediate(post.GetComponent<Collider>());
                }
            }

            Object.DestroyImmediate(ground.GetComponent<Collider>());

            var player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "Player";
            player.transform.position = new Vector3(0f, 1f, 0f);
            Object.DestroyImmediate(player.GetComponent<Collider>());

            // A nose, so which way the capsule is facing is visible at all -- a capsule alone is rotationally
            // symmetric, and steering it would look like sliding.
            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nose.name = "Facing";
            nose.transform.SetParent(player.transform, worldPositionStays: false);
            nose.transform.localPosition = new Vector3(0f, 0.25f, 0.6f);
            nose.transform.localScale = new Vector3(0.4f, 0.4f, 0.6f);
            Object.DestroyImmediate(nose.GetComponent<Collider>());

            var actor = player.AddComponent<VirtualControlsSampleActor>();
            actor.Player = player.transform;
            actor.Highlight = player.GetComponent<Renderer>();

            var camera = UnityEngine.Camera.main;
            if (camera != null)
            {
                actor.Camera = camera.transform;
                camera.farClipPlane = 400f;
            }

            return actor;
        }
        #endregion

        #region Controls
        private static Canvas CreateCanvas()
        {
            var go = new GameObject("Controls Canvas", typeof(Canvas), typeof(CanvasScaler));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = go.GetComponent<CanvasScaler>();

            // Constant physical size, not a reference resolution. A reference resolution has to pick an orientation:
            // matching height makes the controls shrink to nothing when a portrait design is rotated to landscape,
            // and matching width does the reverse. Touch controls have a correct physical size -- a thumb's -- so
            // asking for that directly is both simpler and right on every device.
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPhysicalSize;
            scaler.physicalUnit = CanvasScaler.Unit.Points;
            scaler.fallbackScreenDPI = 160f;
            scaler.defaultSpriteDPI = 96f;

            return canvas;
        }

        private static VirtualStick CreateStick(Canvas canvas, string name, GCControllerInputName input,
            Vector2 inset, TextAnchor corner)
        {
            // The touchable area is deliberately much larger than the knob: with Relative on, a thumb landing anywhere
            // in it becomes the stick's centre, which is what makes a touch stick feel placed rather than hunted for.
            var area = CreateRect(canvas.transform, name, new Vector2(StickArea, StickArea), inset, corner);
            var stick = area.gameObject.AddComponent<VirtualStick>();
            stick.Input = input;
            stick.Relative = true;
            stick.Radius = StickRadius;
            stick.TouchPadding = 0f;

            var baseRing = CreateRect(area, "Base", new Vector2(StickBase, StickBase), Vector2.zero, TextAnchor.MiddleCenter);
            AddImage(baseRing, new Color(1f, 1f, 1f, 0.16f), Circle);

            var knob = CreateRect(area, "Knob", new Vector2(StickKnob, StickKnob), Vector2.zero, TextAnchor.MiddleCenter);
            AddImage(knob, new Color(1f, 1f, 1f, 0.42f), Circle);

            stick.Base = baseRing;
            stick.Knob = knob;
            return stick;
        }

        private static VirtualButton CreateButton(Canvas canvas, string name, GCControllerInputName input,
            Vector2 inset, TextAnchor corner, float width, float height, float analogRamp = 0f)
        {
            var rect = CreateRect(canvas.transform, name, new Vector2(width, height), inset, corner);

            var button = rect.gameObject.AddComponent<VirtualButton>();
            button.Input = input;
            button.AnalogRampSeconds = analogRamp;

            // Round controls take the default elliptical touch area; a lozenge keeps its corners, because an ellipse
            // inscribed in one throws away about a fifth of the area and leaves the ends of the button dead.
            var round = Mathf.Approximately(width, height);
            button.Shape = round ? VirtualControlShape.Ellipse : VirtualControlShape.Rectangle;

            AddImage(rect, new Color(1f, 1f, 1f, 0.22f), round ? Circle : RoundedRect, sliced: !round);

            // The glyph sits on its own child so the button's own plate stays visible when no artwork resolves.
            var glyphRect = CreateRect(rect, "Glyph", new Vector2(width * 0.72f, height * 0.72f), Vector2.zero,
                TextAnchor.MiddleCenter);
            var image = AddImage(glyphRect, Color.white);
            image.preserveAspect = true;

            var glyph = glyphRect.gameObject.AddComponent<VirtualControlGlyph>();
            glyph.OverrideInput = true;
            glyph.Input = input;

            var label = CreateLabel(rect, name, Mathf.Min(width, height) * 0.42f);

            var binder = glyphRect.gameObject.AddComponent<GlyphImageBinder>();
            binder.Target = image;
            binder.Fallback = label.gameObject;

            // Nothing resolves until a glyph collection is installed, and an Image with no sprite draws a solid white
            // box, so the glyph starts off and the label starts on; the binder swaps them when artwork arrives.
            image.enabled = false;

            return button;
        }

        private static Text CreateReadout(Canvas canvas)
        {
            // Stretched between the shoulder columns rather than given a fixed width. A fixed width has to be chosen
            // for some screen, and the screen is narrower in these units than it looks: a panel sized for a phone
            // runs off both edges of a smaller one, taking the first characters of every line with it.
            var rect = CreateStretchedRect(canvas.transform, "Readout", ReadoutMargin, ReadoutHeight, ReadoutTop);

            var backdrop = AddImage(rect, new Color(0f, 0f, 0f, 0.55f), RoundedRect, sliced: true);
            backdrop.raycastTarget = false;

            var textRect = CreateStretchedRect(rect, "Text", 4f, ReadoutHeight - 6f, 3f);
            var text = textRect.gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 7;
            text.color = Color.white;
            text.alignment = TextAnchor.UpperLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.text = "waiting for input";

            return text;
        }

        /// <summary>
        /// Creates a rect pinned to the top edge and stretched across the width, inset by <paramref name="margin"/>.
        /// </summary>
        private static RectTransform CreateStretchedRect(Transform parent, string name, float margin, float height,
            float top)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, worldPositionStays: false);

            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(margin, -top - height);
            rect.offsetMax = new Vector2(-margin, -top);

            return rect;
        }

        private static Text CreateLabel(RectTransform parent, string content, float fontSize)
        {
            var rect = CreateRect(parent, "Label", parent.sizeDelta, Vector2.zero, TextAnchor.MiddleCenter);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = Mathf.Max(8, Mathf.RoundToInt(fontSize));
            text.color = new Color(1f, 1f, 1f, 0.75f);
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }
        #endregion

        #region Layout
        /// <summary>
        /// Creates a rect whose centre sits <paramref name="inset"/> points in from the anchored corner.
        /// </summary>
        /// <remarks>
        /// Positions are given as insets so the sign follows the corner rather than the caller having to remember
        /// which way is inward on each edge. The pivot deliberately stays centred even though the anchor moves:
        /// <c>VirtualStick</c> positions its knob in coordinates relative to the control's pivot, so moving the pivot
        /// to the corner would offset every knob by half the control.
        /// </remarks>
        private static RectTransform CreateRect(Transform parent, string name, Vector2 size, Vector2 inset,
            TextAnchor corner)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, worldPositionStays: false);

            var anchor = AnchorFor(corner);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;

            rect.anchoredPosition = new Vector2(
                Inward(anchor.x, inset.x),
                Inward(anchor.y, inset.y));

            return rect;
        }

        /// <summary>
        /// Turns an inset into an offset along one axis: inward from an edge anchor, or signed from a centred one.
        /// </summary>
        private static float Inward(float anchor, float inset)
        {
            if (anchor > 0.5f)
            {
                return -Mathf.Abs(inset);
            }

            if (anchor < 0.5f)
            {
                return Mathf.Abs(inset);
            }

            // Centred on this axis, so there is no inward: the caller's sign is the one that matters, which is how
            // the right stick sits a fixed distance right of centre.
            return inset;
        }

        private static Vector2 AnchorFor(TextAnchor corner)
        {
            switch (corner)
            {
                case TextAnchor.LowerLeft: return new Vector2(0f, 0f);
                case TextAnchor.LowerRight: return new Vector2(1f, 0f);
                case TextAnchor.UpperLeft: return new Vector2(0f, 1f);
                case TextAnchor.UpperRight: return new Vector2(1f, 1f);
                case TextAnchor.UpperCenter: return new Vector2(0.5f, 1f);
                case TextAnchor.LowerCenter: return new Vector2(0.5f, 0f);
                case TextAnchor.MiddleLeft: return new Vector2(0f, 0.5f);
                case TextAnchor.MiddleRight: return new Vector2(1f, 0.5f);
                default: return new Vector2(0.5f, 0.5f);
            }
        }

        /// <summary>
        /// A filled circle, and a rounded rectangle, from Unity's own built-in UI skin.
        /// </summary>
        /// <remarks>
        /// Built-ins rather than artwork of the sample's own. An imported texture gets a fresh GUID every time the
        /// sample is imported into a project, so a scene referencing one would arrive with the reference broken;
        /// built-in resources keep the same identity everywhere, which is the same reason the glyphs are resolved at
        /// runtime instead of being wired into the scene.
        ///
        /// <c>AssetDatabase.GetBuiltinExtraResource</c>, not <c>Resources.GetBuiltinResource</c>: the UI skin lives in
        /// the built-in *extra* resources, and the runtime call returns null for it without complaining, which shows
        /// up as a control drawn as a plain white box rather than as an error.
        /// </remarks>
        private static Sprite Circle => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

        private static Sprite RoundedRect => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        private static Image AddImage(RectTransform rect, Color color, Sprite sprite = null, bool sliced = false)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.sprite = sprite;
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;

            if (!sliced && sprite != null)
            {
                image.preserveAspect = true;
            }

            // Controls hit-test themselves through VirtualControlSurface, so nothing here needs to be a raycast target.
            image.raycastTarget = false;
            return image;
        }
        #endregion
    }
}
