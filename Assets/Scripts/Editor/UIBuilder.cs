using System.IO;
using System.Text;
using Mono;
using Mono.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EditorTools
{
    /// <summary>
    /// Builds the in-game UI in the shared style (UITheme): each player's HUD in Player.prefab, and
    /// the shared HUD, join screen and pause menu in MainGameScene. Safe to run again: it replaces
    /// what it built before and leaves everything else alone.
    /// </summary>
    public static class UIBuilder
    {
        private const string ThemePath = "Assets/Resources/UI Theme.asset";
        private const string SpritesFolder = "Assets/Art/Textures/Generated/UI";
        private const string FontsFolder = "Assets/Art/TextMesh Pro/Examples & Extras/Resources/Fonts & Materials/";
        private const string PlayerPrefabPath = "Assets/Prefabs/Player/Player.prefab";
        private const string MainScenePath = "Assets/Scenes/MainGameScene.unity";
        private const string GameOverScenePath = "Assets/Scenes/GameOverScene.unity";

        private const string ControlsList =
            "Attack<pos=34%>RT / Left Click\n" +
            "Jump<pos=34%>A / Space\n" +
            "Slam<pos=34%>Attack in the air\n" +
            "Devour<pos=34%>X / E / Right Click\n" +
            "Fire child<pos=34%>Devour again within 5s\n" +
            "Pause<pos=34%>Start / Esc";

        private static readonly StringBuilder Log = new();
        private static UITheme _theme;
        private static Material _titleShadowMaterial;

        [MenuItem("Tools/2 Kings/Build UI")]
        public static void BuildFromMenu() => Debug.Log(BuildAll());

        public static string BuildAll()
        {
            Log.Clear();
            BuildTheme();
            BuildPlayerHud();
            BuildMainSceneUI();
            BuildGameOverScreen();
            AssetDatabase.SaveAssets();
            return Log.ToString();
        }

        #region Theme

        /// <summary>
        /// The theme asset, built first if it doesn't exist yet.
        /// </summary>
        public static UITheme LoadTheme()
        {
            var theme = AssetDatabase.LoadAssetAtPath<UITheme>(ThemePath);
            return theme ? theme : BuildTheme();
        }

        public static UITheme BuildTheme()
        {
            Directory.CreateDirectory(SpritesFolder);
            Directory.CreateDirectory(Path.GetDirectoryName(ThemePath)!);

            var ring = WriteSprite("Ring", 256, (x, y) =>
            {
                var r = new Vector2(x, y).magnitude;
                return Mathf.Clamp01((r - 0.74f) / 0.03f) * Mathf.Clamp01((0.97f - r) / 0.03f);
            });
            var vignette = WriteSprite("Vignette", 512, (x, y) =>
            {
                var r = new Vector2(x, y * 1.15f).magnitude;
                return Mathf.Pow(Mathf.Clamp01((r - 0.55f) / 0.6f), 1.6f);
            });

            _theme = AssetDatabase.LoadAssetAtPath<UITheme>(ThemePath);
            if (!_theme)
            {
                _theme = ScriptableObject.CreateInstance<UITheme>();
                AssetDatabase.CreateAsset(_theme, ThemePath);
            }

            _theme.titleFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontsFolder + "Bangers SDF.asset");
            _theme.bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontsFolder + "Roboto-Bold SDF.asset");
            _theme.panelSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            _theme.circleSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            _theme.ringSprite = ring;
            _theme.vignetteSprite = vignette;
            EditorUtility.SetDirty(_theme);

            _titleShadowMaterial = AssetDatabase.LoadAssetAtPath<Material>(FontsFolder + "Bangers SDF - Drop Shadow.mat");

            Log.AppendLine($"Theme: {ThemePath}");
            return _theme;
        }

        /// <summary>
        /// A white sprite whose alpha comes from a function of the position, -1 to 1 on both axes.
        /// </summary>
        private static Sprite WriteSprite(string name, int size, System.Func<float, float, float> alpha)
        {
            var path = $"{SpritesFolder}/{name}.png";
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var a = alpha((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            texture.SetPixels32(pixels);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        #endregion

        #region Player HUD

        private static void BuildPlayerHud()
        {
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            var hud = root.GetComponentInChildren<UpdatePlayerUI>(true);
            var canvas = hud.transform;

            foreach (var oldName in new[] { "Score Text", "Devour Text", "Jump Cooldown Text", "Score Panel",
                         "Devour Prompt", "Jump Prompt", "Popup Layer" })
                DestroyChild(canvas, oldName);

            //Scale with the view's height: a side-by-side split keeps a full-size HUD in half the width.
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            var face = (canvas.Find("Elisha Face") ?? canvas.Find("Image")).GetComponent<Image>();
            face.name = "Elisha Face";
            DestroyChild(face.transform, "Elisha Arrow");
            DestroyChild(face.transform, "Mocked Ring");

            //Score, in a panel the script moves to the outer top corner.
            var scorePanel = Panel(canvas, "Score Panel", Corner(0f, 1f), Corner(0f, 1f), new Vector2(32f, -28f),
                new Vector2(340f, 100f));
            scorePanel.rectTransform.pivot = new Vector2(0f, 1f);
            var chip = Circle(scorePanel.transform, "Player Chip", new Vector2(0f, 0.5f), new Vector2(60f, 0f), new Vector2(76f, 76f));
            var playerLabel = NewText(chip.transform, "Player Label", "P1", _theme.titleFont, 40f, _theme.panel,
                TextAlignmentOptions.Center);
            Stretch(playerLabel.rectTransform);
            var scoreText = NewText(scorePanel.transform, "Score Text", "0", _theme.titleFont, 66f, _theme.text,
                TextAlignmentOptions.Left);
            Stretch(scoreText.rectTransform, new Vector2(112f, 4f), new Vector2(-16f, -4f));
            UseTitleShadow(scoreText);

            //Elisha's marker: a red ring while he is mocked, and a pointer when he is off screen.
            var mockedRing = NewImage(face.transform, "Mocked Ring", _theme.ringSprite, _theme.danger);
            Centered(mockedRing.rectTransform, Vector2.zero, new Vector2(150f, 150f));
            mockedRing.enabled = false;
            DestroyChild(face.transform, "Mocked Label");
            var mockedLabel = Panel(face.transform, "Mocked Label", Corner(0.5f, 0f), Corner(0.5f, 0f), new Vector2(0f, -30f),
                new Vector2(230f, 44f), _theme.danger);
            mockedLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            var mockedText = NewText(mockedLabel.transform, "Text", "MOCKED!", _theme.titleFont, 32f, _theme.text,
                TextAlignmentOptions.Center);
            Stretch(mockedText.rectTransform);
            mockedLabel.gameObject.SetActive(false);

            var arrow = new GameObject("Elisha Arrow", typeof(RectTransform)).GetComponent<RectTransform>();
            arrow.SetParent(face.transform, false);
            arrow.SetAsFirstSibling();
            arrow.sizeDelta = new Vector2(44f, 44f);
            var diamond = NewImage(arrow, "Diamond", null, _theme.gold);
            Centered(diamond.rectTransform, Vector2.zero, new Vector2(36f, 36f));
            diamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

            //Devour: a draining ring with the seconds left, and what to do.
            var devour = Panel(canvas, "Devour Prompt", Corner(0.5f, 0f), Corner(0.5f, 0f), new Vector2(0f, 170f),
                new Vector2(600f, 104f));
            var ringBack = Circle(devour.transform, "Ring Back", new Vector2(0f, 0.5f), new Vector2(58f, 0f), new Vector2(84f, 84f));
            ringBack.color = new Color(0f, 0f, 0f, 0.45f);
            var ring = NewImage(ringBack.transform, "Ring", _theme.ringSprite, _theme.gold);
            Stretch(ring.rectTransform, new Vector2(-6f, -6f), new Vector2(6f, 6f));
            ring.type = UnityEngine.UI.Image.Type.Filled;
            ring.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
            ring.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
            ring.fillClockwise = false;
            var seconds = NewText(ringBack.transform, "Seconds", "5", _theme.titleFont, 46f, _theme.text,
                TextAlignmentOptions.Center);
            Stretch(seconds.rectTransform);
            var devourLabel = NewText(devour.transform, "Label", $"Devour again to {_theme.Highlight("FIRE!")}",
                _theme.titleFont, 50f, _theme.text, TextAlignmentOptions.Left);
            Stretch(devourLabel.rectTransform, new Vector2(116f, 0f), new Vector2(-20f, 0f));

            //Jump cooldown after a slam.
            var jump = Panel(canvas, "Jump Prompt", Corner(0.5f, 0f), Corner(0.5f, 0f), new Vector2(0f, 76f),
                new Vector2(300f, 62f));
            var jumpText = NewText(jump.transform, "Jump Cooldown Text", "Jump in 2.0s", _theme.bodyFont, 30f,
                _theme.text, TextAlignmentOptions.Center);
            Stretch(jumpText.rectTransform);

            //Score pop-ups.
            var popupLayer = new GameObject("Popup Layer", typeof(RectTransform)).GetComponent<RectTransform>();
            popupLayer.SetParent(canvas, false);
            Stretch(popupLayer);
            var popup = NewText(popupLayer, "Popup Template", "+150\nSLAM!", _theme.titleFont, 64f, _theme.gold,
                TextAlignmentOptions.Center);
            Centered(popup.rectTransform, Vector2.zero, new Vector2(600f, 180f));
            popup.lineSpacing = -20f;
            UseTitleShadow(popup);

            //Behind everything else: the barrier bars, then Elisha. Pop-ups on top.
            canvas.Find("Barrier Health Bars")?.SetAsFirstSibling();
            popupLayer.SetAsLastSibling();

            var so = new SerializedObject(hud);
            so.FindProperty("elishaFace").objectReferenceValue = face;
            so.FindProperty("scorePanel").objectReferenceValue = scorePanel.rectTransform;
            so.FindProperty("scoreText").objectReferenceValue = scoreText;
            so.FindProperty("playerLabel").objectReferenceValue = playerLabel;
            var colored = so.FindProperty("playerColored");
            colored.arraySize = 1;
            colored.GetArrayElementAtIndex(0).objectReferenceValue = chip;
            so.FindProperty("devourPrompt").objectReferenceValue = devour.gameObject;
            so.FindProperty("devourRing").objectReferenceValue = ring;
            so.FindProperty("devourSecondsText").objectReferenceValue = seconds;
            so.FindProperty("jumpPrompt").objectReferenceValue = jump.gameObject;
            so.FindProperty("jumpCooldownText").objectReferenceValue = jumpText;
            so.FindProperty("popupTemplate").objectReferenceValue = popup;
            so.FindProperty("elishaArrow").objectReferenceValue = arrow;
            so.FindProperty("elishaMockedRing").objectReferenceValue = mockedRing;
            so.FindProperty("mockedLabel").objectReferenceValue = mockedLabel.gameObject;
            so.FindProperty("mockedText").objectReferenceValue = mockedText;
            so.FindProperty("edgeMarginBottom").floatValue = 0.14f;
            so.FindProperty("edgeMarginTop").floatValue = 0.22f;
            so.ApplyModifiedPropertiesWithoutUndo();

            var bars = root.GetComponentInChildren<BarrierHealthBars>(true);
            if (bars)
            {
                var barsSo = new SerializedObject(bars);
                barsSo.FindProperty("fullPipColor").colorValue = _theme.gold;
                barsSo.FindProperty("frameColor").colorValue = _theme.panel;
                barsSo.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
            Log.AppendLine($"Player HUD: {PlayerPrefabPath}");
        }

        #endregion

        #region Main scene

        private static void BuildMainSceneUI()
        {
            var scene = SceneManager.GetSceneByPath(MainScenePath);
            if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Additive);

            var globalUI = FindInScene<UpdateGlobalUI>(scene);
            BuildTopHud(globalUI);
            var overlay = BuildOverlayCanvas(scene, globalUI);
            BuildPauseMenu(overlay);
            RestyleJoinScreen(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Log.AppendLine($"Game scene UI: {MainScenePath}");
        }

        /// <summary>
        /// Faith bar, mocking warning, trail strip and the count of children mauled, at the top center.
        /// </summary>
        private static void BuildTopHud(UpdateGlobalUI globalUI)
        {
            var canvas = globalUI.transform;
            var slider = canvas.GetComponentInChildren<Slider>(true);

            //Keep the slider: put it back on the canvas before the old top HUD goes.
            slider.transform.SetParent(canvas, false);
            DestroyChild(canvas, "Top HUD");
            DestroyChild(canvas, "Gate Banner");

            var top = new GameObject("Top HUD", typeof(RectTransform)).GetComponent<RectTransform>();
            top.SetParent(canvas, false);
            top.anchorMin = top.anchorMax = top.pivot = new Vector2(0.5f, 1f);
            top.anchoredPosition = new Vector2(0f, -14f);
            top.sizeDelta = new Vector2(860f, 200f);

            var faithPanel = Panel(top, "Faith Panel", Corner(0.5f, 1f), Corner(0.5f, 1f), Vector2.zero, new Vector2(860f, 80f));
            faithPanel.rectTransform.pivot = new Vector2(0.5f, 1f);
            var label = NewText(faithPanel.transform, "Label", "FAITH", _theme.titleFont, 50f, _theme.gold,
                TextAlignmentOptions.Left);
            Stretch(label.rectTransform, new Vector2(24f, 0f), new Vector2(-700f, 0f));
            UseTitleShadow(label);

            //The slider: a rounded track, a gold fill, and ten segments.
            slider.name = "Faith Bar";
            slider.transform.SetParent(faithPanel.transform, false);
            var sliderRect = (RectTransform)slider.transform;
            sliderRect.anchorMin = new Vector2(0f, 0.5f);
            sliderRect.anchorMax = new Vector2(1f, 0.5f);
            sliderRect.pivot = new Vector2(0.5f, 0.5f);
            sliderRect.offsetMin = new Vector2(170f, -18f);
            sliderRect.offsetMax = new Vector2(-22f, 18f);
            slider.interactable = false;
            slider.transition = Selectable.Transition.None;

            var background = sliderRect.Find("Background").GetComponent<Image>();
            StylePanelImage(background, new Color(0f, 0f, 0f, 0.55f));
            var fill = sliderRect.Find("Fill Area/Fill").GetComponent<Image>();
            StylePanelImage(fill, _theme.gold);
            ((RectTransform)fill.transform.parent).offsetMin = Vector2.zero;
            ((RectTransform)fill.transform.parent).offsetMax = Vector2.zero;
            fill.rectTransform.offsetMin = Vector2.zero;
            fill.rectTransform.offsetMax = Vector2.zero;

            DestroyChild(sliderRect, "Segments");
            var segments = new GameObject("Segments", typeof(RectTransform)).GetComponent<RectTransform>();
            segments.SetParent(sliderRect, false);
            Stretch(segments);
            for (var i = 1; i < 10; i++)
            {
                var tick = NewImage(segments, $"Segment {i}", null, new Color(0f, 0f, 0f, 0.35f));
                tick.rectTransform.anchorMin = new Vector2(i / 10f, 0f);
                tick.rectTransform.anchorMax = new Vector2(i / 10f, 1f);
                tick.rectTransform.sizeDelta = new Vector2(3f, -8f);
            }

            //Builds before this one put the mocking warning on the bar. It is on Elisha's marker now.
            DestroyChild(sliderRect, "Mocked Tag");

            //Trail progress.
            var strip = Panel(top, "Trail Strip", Corner(0.5f, 1f), Corner(0.5f, 1f), new Vector2(0f, -88f), new Vector2(700f, 54f));
            strip.rectTransform.pivot = new Vector2(0.5f, 1f);
            var track = NewImage(strip.transform, "Track", _theme.panelSprite, new Color(0f, 0f, 0f, 0.5f));
            track.type = UnityEngine.UI.Image.Type.Sliced;
            track.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            track.rectTransform.offsetMin = new Vector2(40f, -5f);
            track.rectTransform.offsetMax = new Vector2(-56f, 5f);
            var trackFill = NewImage(track.transform, "Walked", null, _theme.goldDark);
            Stretch(trackFill.rectTransform);
            trackFill.type = UnityEngine.UI.Image.Type.Filled;
            trackFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            trackFill.fillAmount = 0f;

            var halfway = NewImage(track.transform, "Halfway", null, _theme.mutedText);
            halfway.rectTransform.anchorMin = halfway.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            halfway.rectTransform.sizeDelta = new Vector2(3f, 26f);

            var barrierTemplate = NewImage(track.transform, "Barrier Marker", _theme.panelSprite, Color.white);
            barrierTemplate.type = UnityEngine.UI.Image.Type.Sliced;
            barrierTemplate.rectTransform.sizeDelta = new Vector2(14f, 24f);

            var gate = NewImage(track.transform, "Gate Marker", _theme.panelSprite, _theme.mutedText);
            gate.type = UnityEngine.UI.Image.Type.Sliced;
            gate.rectTransform.anchorMin = gate.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            gate.rectTransform.anchoredPosition = new Vector2(16f, 0f);
            gate.rectTransform.sizeDelta = new Vector2(30f, 38f);
            var gateLabel = NewText(gate.transform, "Label", "GATE", _theme.bodyFont, 12f, _theme.panel, TextAlignmentOptions.Center);
            Stretch(gateLabel.rectTransform);

            var elisha = Circle(track.transform, "Elisha Marker", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(46f, 46f));
            elisha.color = _theme.gold;
            var faceSprite = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath)
                .GetComponentInChildren<UpdatePlayerUI>(true).transform.Find("Elisha Face")?.GetComponent<Image>()?.sprite;
            var elishaFace = NewImage(elisha.transform, "Face", faceSprite, Color.white);
            Stretch(elishaFace.rectTransform, new Vector2(3f, 3f), new Vector2(-3f, -3f));
            elishaFace.preserveAspect = true;

            var kills = NewText(top, "Kill Count", "0 children mauled", _theme.bodyFont, 28f, _theme.text,
                TextAlignmentOptions.Center);
            kills.rectTransform.anchorMin = kills.rectTransform.anchorMax = kills.rectTransform.pivot = new Vector2(0.5f, 1f);
            kills.rectTransform.anchoredPosition = new Vector2(0f, -146f);
            kills.rectTransform.sizeDelta = new Vector2(860f, 40f);
            kills.gameObject.AddComponent<Shadow>().effectColor = _theme.shadow;

            //The gate announcement, in the middle of the screen.
            var banner = new GameObject("Gate Banner", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            banner.SetParent(canvas, false);
            Centered(banner, new Vector2(0f, 40f), new Vector2(1400f, 240f));
            var bannerTitle = NewText(banner, "Title", "THE GATE OF BETHEL RISES!", _theme.titleFont, 120f, _theme.gold,
                TextAlignmentOptions.Center);
            Stretch(bannerTitle.rectTransform, new Vector2(0f, 70f), Vector2.zero);
            UseTitleShadow(bannerTitle);
            var bannerText = NewText(banner, "Subtitle", "Get Elisha to the end of the trail!", _theme.bodyFont, 44f,
                _theme.text, TextAlignmentOptions.Center);
            Stretch(bannerText.rectTransform, Vector2.zero, new Vector2(0f, -170f));
            bannerText.gameObject.AddComponent<Shadow>().effectColor = _theme.shadow;

            var trail = top.gameObject.AddComponent<TrailProgressUI>();
            var trailSo = new SerializedObject(trail);
            trailSo.FindProperty("track").objectReferenceValue = track.rectTransform;
            trailSo.FindProperty("trackFill").objectReferenceValue = trackFill;
            trailSo.FindProperty("elishaMarker").objectReferenceValue = elisha.rectTransform;
            trailSo.FindProperty("gateMarker").objectReferenceValue = gate;
            trailSo.FindProperty("barrierMarkerTemplate").objectReferenceValue = barrierTemplate;
            trailSo.FindProperty("gateBanner").objectReferenceValue = banner.GetComponent<CanvasGroup>();
            trailSo.ApplyModifiedPropertiesWithoutUndo();

            var so = new SerializedObject(globalUI);
            so.FindProperty("hudRoot").objectReferenceValue = top.gameObject;
            so.FindProperty("faithSlider").objectReferenceValue = slider;
            so.FindProperty("sliderImage").objectReferenceValue = fill;
            so.FindProperty("killCountText").objectReferenceValue = kills;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// A screen-space overlay canvas over every player's view, for the low-faith vignette and the pause menu.
        /// </summary>
        private static Transform BuildOverlayCanvas(Scene scene, UpdateGlobalUI globalUI)
        {
            foreach (var rootObject in scene.GetRootGameObjects())
                if (rootObject.name == "Overlay Canvas") Object.DestroyImmediate(rootObject);

            var overlay = new GameObject("Overlay Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            SceneManager.MoveGameObjectToScene(overlay, scene);
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var vignette = NewImage(overlay.transform, "Low Faith Vignette", _theme.vignetteSprite, _theme.danger);
            Stretch(vignette.rectTransform);
            vignette.enabled = false;

            var so = new SerializedObject(globalUI);
            so.FindProperty("lowFaithVignette").objectReferenceValue = vignette;
            so.ApplyModifiedPropertiesWithoutUndo();
            return overlay.transform;
        }

        private static void BuildPauseMenu(Transform overlay)
        {
            var root = NewImage(overlay, "Pause Menu", null, new Color(0f, 0f, 0f, 0.6f));
            Stretch(root.rectTransform);

            var panel = Panel(root.transform, "Panel", Corner(0.5f, 0.5f), Corner(0.5f, 0.5f), Vector2.zero, new Vector2(1120f, 640f));
            var title = NewText(panel.transform, "Title", "PAUSED", _theme.titleFont, 120f, _theme.gold, TextAlignmentOptions.Center);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(0f, -10f);
            title.rectTransform.sizeDelta = new Vector2(0f, 140f);
            UseTitleShadow(title);

            var labels = new[] { "Resume", "Restart", "Main menu", "Quit" };
            var buttons = new Button[labels.Length];
            for (var i = 0; i < labels.Length; i++)
            {
                var image = NewImage(panel.transform, labels[i] + " Button", _theme.panelSprite, _theme.brown);
                image.type = UnityEngine.UI.Image.Type.Sliced;
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0f, 1f);
                image.rectTransform.pivot = new Vector2(0f, 1f);
                image.rectTransform.anchoredPosition = new Vector2(60f, -170f - i * 100f);
                image.rectTransform.sizeDelta = new Vector2(380f, 84f);
                image.raycastTarget = true;
                var button = image.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                var navigation = button.navigation;
                navigation.mode = Navigation.Mode.None;
                button.navigation = navigation;
                var text = NewText(image.transform, "Label", labels[i], _theme.titleFont, 50f, _theme.text, TextAlignmentOptions.Center);
                Stretch(text.rectTransform);
                buttons[i] = button;
            }

            var controls = Panel(panel.transform, "Controls", Corner(1f, 1f), Corner(1f, 1f), new Vector2(-50f, -170f),
                new Vector2(560f, 384f), new Color(0f, 0f, 0f, 0.35f));
            controls.rectTransform.pivot = new Vector2(1f, 1f);
            var heading = NewText(controls.transform, "Heading", "CONTROLS", _theme.titleFont, 44f, _theme.gold, TextAlignmentOptions.Top);
            Stretch(heading.rectTransform, new Vector2(0f, 0f), new Vector2(0f, -14f));
            var list = NewText(controls.transform, "List", ControlsList, _theme.bodyFont, 28f, _theme.text, TextAlignmentOptions.TopLeft);
            list.lineSpacing = 18f;
            Stretch(list.rectTransform, new Vector2(30f, 20f), new Vector2(-20f, -80f));

            var hint = NewText(panel.transform, "Hint", "A / Space: choose      B / Esc: resume", _theme.bodyFont, 26f,
                _theme.mutedText, TextAlignmentOptions.Center);
            hint.rectTransform.anchorMin = new Vector2(0f, 0f);
            hint.rectTransform.anchorMax = new Vector2(1f, 0f);
            hint.rectTransform.pivot = new Vector2(0.5f, 0f);
            hint.rectTransform.anchoredPosition = new Vector2(0f, 24f);
            hint.rectTransform.sizeDelta = new Vector2(0f, 40f);

            var menu = overlay.gameObject.AddComponent<PauseMenu>();
            var so = new SerializedObject(menu);
            so.FindProperty("menuRoot").objectReferenceValue = root.gameObject;
            var buttonsProperty = so.FindProperty("buttons");
            buttonsProperty.arraySize = buttons.Length;
            for (var i = 0; i < buttons.Length; i++)
                buttonsProperty.GetArrayElementAtIndex(i).objectReferenceValue = buttons[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            root.gameObject.SetActive(false);
        }

        /// <summary>
        /// The screen before anyone joins: the verse, a loud join prompt, and the controls on a panel.
        /// </summary>
        private static void RestyleJoinScreen(Scene scene)
        {
            Transform canvas = null;
            foreach (var rootObject in scene.GetRootGameObjects())
            {
                canvas = rootObject.transform.Find("Start Camera UI Canvas");
                if (canvas) break;
            }
            if (!canvas) return;

            var verse = canvas.Find("Psalm Text")?.GetComponent<TextMeshProUGUI>();
            if (verse)
            {
                verse.font = _theme.bodyFont;
                verse.color = _theme.text;
            }

            var join = canvas.Find("Join Text")?.GetComponent<TextMeshProUGUI>();
            if (join)
            {
                join.font = _theme.titleFont;
                join.fontSize = 96f;
                join.color = _theme.gold;
                join.text = "PRESS ANY BUTTON TO JOIN!";
                //To the right of the controls panel.
                join.rectTransform.anchorMin = new Vector2(0.36f, 0.03f);
                join.rectTransform.anchorMax = new Vector2(0.98f, 0.2f);
                join.rectTransform.offsetMin = join.rectTransform.offsetMax = Vector2.zero;
                UseTitleShadow(join);
            }

            //The first version of this screen had the controls as a loose text; the panel replaces it.
            DestroyChild(canvas, "Controls Panel");
            DestroyChild(canvas, "Controls Text");

            var panel = Panel(canvas, "Controls Panel", Corner(0f, 0f), Corner(0f, 0f), new Vector2(40f, 40f), new Vector2(640f, 330f));
            panel.rectTransform.pivot = Vector2.zero;
            var heading = NewText(panel.transform, "Heading", "CONTROLS", _theme.titleFont, 40f, _theme.gold, TextAlignmentOptions.TopLeft);
            Stretch(heading.rectTransform, new Vector2(28f, 0f), new Vector2(-20f, -12f));

            var list = NewText(panel.transform, "Controls Text", ControlsList.Replace("\nPause<pos=34%>Start / Esc", string.Empty),
                _theme.bodyFont, 28f, _theme.text, TextAlignmentOptions.TopLeft);
            list.lineSpacing = 14f;
            Stretch(list.rectTransform, new Vector2(28f, 18f), new Vector2(-20f, -64f));
        }

        #endregion

        #region Game over

        /// <summary>
        /// The game over picture stays. The countdown and the prompt move to the theme, and the
        /// prompt offers Try again as well as the main menu.
        /// </summary>
        private static void BuildGameOverScreen()
        {
            var scene = SceneManager.GetSceneByPath(GameOverScenePath);
            var wasOpen = scene.isLoaded;
            if (!wasOpen) scene = EditorSceneManager.OpenScene(GameOverScenePath, OpenSceneMode.Additive);

            var restart = FindInScene<RestartGame>(scene);
            var so = new SerializedObject(restart);
            var timer = (TextMeshProUGUI)so.FindProperty("timerText").objectReferenceValue;
            var prompt = (TextMeshProUGUI)so.FindProperty("promptText").objectReferenceValue;

            timer.font = _theme.titleFont;
            timer.color = _theme.gold;
            timer.fontSize = 160f;
            UseTitleShadow(timer);

            prompt.font = _theme.titleFont;
            prompt.color = _theme.text;
            prompt.fontSize = 72f;
            prompt.enableAutoSizing = false;
            prompt.text = $"{_theme.Highlight("A / Space")}  Try again          {_theme.Highlight("B / Esc")}  Main menu";
            UseTitleShadow(prompt);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
            Log.AppendLine($"Game over screen: {GameOverScenePath}");
        }

        #endregion

        #region Helpers

        private static Vector2 Corner(float x, float y) => new(x, y);

        private static T FindInScene<T>(Scene scene) where T : UnityEngine.Component
        {
            foreach (var rootObject in scene.GetRootGameObjects())
            {
                var found = rootObject.GetComponentInChildren<T>(true);
                if (found) return found;
            }
            throw new System.InvalidOperationException($"No {typeof(T).Name} in {scene.path}");
        }

        private static void DestroyChild(Transform parent, string name)
        {
            for (var i = parent.childCount - 1; i >= 0; i--)
                if (parent.GetChild(i).name == name) Object.DestroyImmediate(parent.GetChild(i).gameObject);
        }

        private static Image NewImage(Transform parent, string name, Sprite sprite, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// A rounded panel with a drop shadow, in the theme's panel color unless told otherwise.
        /// </summary>
        private static Image Panel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 position,
            Vector2 size, Color? color = null)
        {
            var panel = NewImage(parent, name, _theme.panelSprite, color ?? _theme.panel);
            panel.type = UnityEngine.UI.Image.Type.Sliced;
            panel.rectTransform.anchorMin = anchorMin;
            panel.rectTransform.anchorMax = anchorMax;
            panel.rectTransform.anchoredPosition = position;
            panel.rectTransform.sizeDelta = size;
            var shadow = panel.gameObject.AddComponent<Shadow>();
            shadow.effectColor = _theme.shadow;
            shadow.effectDistance = new Vector2(5f, -5f);
            return panel;
        }

        private static Image Circle(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var circle = NewImage(parent, name, _theme.circleSprite, Color.white);
            circle.rectTransform.anchorMin = circle.rectTransform.anchorMax = anchor;
            circle.rectTransform.anchoredPosition = position;
            circle.rectTransform.sizeDelta = size;
            return circle;
        }

        private static void StylePanelImage(Image image, Color color)
        {
            image.sprite = _theme.panelSprite;
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.color = color;
        }

        private static TextMeshProUGUI NewText(Transform parent, string name, string content, TMP_FontAsset font, float size,
            Color color, TextAlignmentOptions alignment)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.transform.SetParent(parent, false);
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.text = content;
            text.enableAutoSizing = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }

        private static void UseTitleShadow(TMP_Text text)
        {
            if (_titleShadowMaterial && text.font == _theme.titleFont) text.fontSharedMaterial = _titleShadowMaterial;
        }

        private static void Stretch(RectTransform rect) => Stretch(rect, Vector2.zero, Vector2.zero);

        private static void Stretch(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        private static void Centered(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        #endregion
    }
}
