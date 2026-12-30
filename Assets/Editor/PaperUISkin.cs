using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

/// <summary>
/// Paper style of the approved mockup 9: torn stained paper panels, chamfered buttons, Fredoka SemiBold.
/// Paper and stains are separate layers (stains are masked by the sheet), so resizing a panel never stretches a stain.
/// Sprites are drawn at 2x CSS pixels: pixelsPerUnitMultiplier = 2 / scale. Every step is idempotent (finds by name).
/// Run in order from Tools/Cute Carnage/UI Skin. The Fence/Tower panel is laid out by StructureActionPanelUIBuilder.
/// </summary>
public static class PaperUISkin
{
    public enum ButtonKind { Main, Normal, Danger }

    private const string Art = "Assets/Art/UI/Paper/";
    private const string FontDir = "Assets/Art/UI/Fonts/";
    private const string FontAssetPath = FontDir + "Fredoka-SemiBold SDF.asset";
    private const string BarTextMaterialPath = FontDir + "Fredoka-SemiBold Bar Text.mat";
    private const string LogoBackMaterialPath = FontDir + "Fredoka-SemiBold Logo Back.mat";
    private const string HudPath = "Assets/Prefabs/UI/HUDCanvas.prefab";
    private const string UiRootPath = "Assets/Prefabs/UI/UIRoot.prefab";
    private const string MainMenuPath = "Assets/Scenes/MainMenu.unity";
    private const int SemiBoldFace = 4 << 16; // named instance 4 of the variable font
    private const float K = 1.2f;             // mockup CSS px -> 1920x1080 canvas units for the HUD

    public static readonly Color Ink = new Color32(0x33, 0x29, 0x1F, 0xFF);
    public static readonly Color DarkBrown = new Color32(0x3B, 0x25, 0x18, 0xFF);
    public static readonly Color Cream = new Color32(0xFF, 0xF3, 0xDF, 0xFF);
    public static readonly Color Well = new Color32(0xD9, 0xC3, 0x8F, 0xFF);
    public static readonly Color Gold = new Color32(0xFF, 0xD0, 0x6A, 0xFF);
    public static readonly Color HpRed = new Color32(0xE8, 0x68, 0x5C, 0xFF);
    private static readonly Color HungerGold = new Color32(0xF0, 0xA7, 0x3A, 0xFF);
    private static readonly Color BaseTeal = new Color32(0x43, 0xA9, 0x9F, 0xFF);
    private static readonly Color DayStain = new Color32(134, 84, 30, 56);

    public static Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(Art + name + ".png");
    public static TMP_FontAsset Font => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
    private static Material BarTextMaterial => AssetDatabase.LoadAssetAtPath<Material>(BarTextMaterialPath);

    // ---------- 1. assets ----------

    [MenuItem("Tools/Cute Carnage/UI Skin/1 Import Sprites + Font")]
    public static void ImportAssets()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Art.TrimEnd('/') }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            // left, bottom, right, top in texture px
            Vector4 border = name == "Paper_Shadow" ? new Vector4(64, 60, 64, 60)
                : name.StartsWith("Paper_") ? new Vector4(40, 36, 40, 36)
                : name.StartsWith("Btn_") ? new Vector4(36, 36, 36, 36)
                : name == "Chamfer_White" ? new Vector4(24, 24, 24, 24)
                : Vector4.zero;
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.spriteBorder = border;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = name.StartsWith("Stain_Cloud") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed; // DXT leaves blocks in the soft stains
            importer.maxTextureSize = 512;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        BuildFont();
    }

    private static void BuildFont()
    {
        if (Font != null)
            return;

        var source = AssetDatabase.LoadAssetAtPath<Font>(FontDir + "Fredoka.ttf");
        // The public overloads always take face 0 (Light); the private one takes a face index.
        MethodInfo create = typeof(TMP_FontAsset).GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
            .First(m => m.Name == "CreateFontAsset" && m.GetParameters()[0].ParameterType == typeof(Font)
                && m.GetParameters().Length > 1 && m.GetParameters()[1].ParameterType == typeof(int)
                && m.GetParameters().Any(p => p.Name == "faceIndex"));
        object[] args = create.GetParameters().Select(p => p.Name switch
        {
            "font" => (object)source,
            "faceIndex" => SemiBoldFace,
            "samplingPointSize" => 90,
            "atlasPadding" => 9,
            "renderMode" => GlyphRenderMode.SDFAA,
            "atlasWidth" => 1024,
            "atlasHeight" => 1024,
            "atlasPopulationMode" => AtlasPopulationMode.Dynamic,
            "enableMultiAtlasSupport" => false,
            _ => p.HasDefaultValue ? p.DefaultValue : null,
        }).ToArray();
        var font = (TMP_FontAsset)create.Invoke(null, args);
        font.name = "Fredoka-SemiBold SDF";
        AssetDatabase.CreateAsset(font, FontAssetPath);
        font.atlasTexture.name = font.name + " Atlas";
        font.material.name = font.name + " Material";
        AssetDatabase.AddObjectToAsset(font.atlasTexture, font);
        AssetDatabase.AddObjectToAsset(font.material, font);

        string chars = new string(Enumerable.Range(32, 95).Select(i => (char)i).ToArray()) + "\u00B7\u2014\u2013\u2019\u00D7";
        font.TryAddCharacters(chars, out string missing);
        if (!string.IsNullOrEmpty(missing))
            Debug.LogWarning("[PaperUISkin] Fredoka has no glyph for: " + missing);
        // Static: nothing is added in play mode, so the asset never changes by itself. Other glyphs (arrow) use the fallback.
        font.atlasPopulationMode = AtlasPopulationMode.Static;
        font.fallbackFontAssetTable = new List<TMP_FontAsset> { TMP_Settings.defaultFontAsset };

        var bar = new Material(font.material) { name = "Fredoka-SemiBold Bar Text" };
        bar.EnableKeyword("OUTLINE_ON");
        bar.SetColor(ShaderUtilities.ID_OutlineColor, DarkBrown);
        bar.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.22f);
        bar.SetFloat(ShaderUtilities.ID_FaceDilate, 0.12f);
        AssetDatabase.CreateAsset(bar, BarTextMaterialPath);
        EditorUtility.SetDirty(font);
        AssetDatabase.SaveAssets();
    }

    // ---------- 2. buttons ----------

    [MenuItem("Tools/Cute Carnage/UI Skin/2 Buttons (UIRoot + MainMenu)")]
    public static void SkinButtons()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(UiRootPath);
        try
        {
            SkinAll(root.transform.Find("PauseMenuCanvas"));
            ApplyFont(root.transform);
            PrefabUtility.SaveAsPrefabAsset(root, UiRootPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        Scene loaded = SceneManager.GetSceneByPath(MainMenuPath);
        bool wasLoaded = loaded.isLoaded;
        Scene scene = wasLoaded ? loaded : EditorSceneManager.OpenScene(MainMenuPath, OpenSceneMode.Additive);
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            SkinAll(go.transform);
            ApplyFont(go.transform);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (!wasLoaded)
            EditorSceneManager.CloseScene(scene, true);
    }

    private static void SkinAll(Transform root)
    {
        foreach (Button button in root.GetComponentsInChildren<Button>(true))
        {
            ButtonKind kind = button.name switch
            {
                "ContinueButton" or "ResumeButton" => ButtonKind.Main,
                "QuitButton" or "YesButton" => ButtonKind.Danger,
                _ => ButtonKind.Normal,
            };
            SkinButton(button, kind, 1.4f);
            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            label.color = kind == ButtonKind.Danger ? Cream : Ink;
            label.rectTransform.offsetMin = new Vector2(0f, 8f); // sit on the face, above the bottom lip
            label.rectTransform.offsetMax = Vector2.zero;
        }
    }

    /// <summary>One look for every button: sprite swap for the four states + UIButtonFeel for the motion.</summary>
    public static void SkinButton(Button button, ButtonKind kind, float scale)
    {
        Image image = button.GetComponent<Image>();
        image.sprite = Load("Btn_" + kind);
        image.type = Image.Type.Sliced;
        image.color = Color.white;
        image.pixelsPerUnitMultiplier = 2f / scale;
        button.targetGraphic = image;
        button.transition = Selectable.Transition.SpriteSwap;
        bool danger = kind == ButtonKind.Danger;
        button.spriteState = new SpriteState
        {
            highlightedSprite = Load(danger ? "Btn_DangerHover" : "Btn_Hover"),
            pressedSprite = Load(danger ? "Btn_DangerPressed" : "Btn_Pressed"),
            selectedSprite = Load("Btn_" + kind), // a clicked button must not stay lit
            disabledSprite = Load("Btn_Disabled"),
        };
        if (button.GetComponent<UIButtonFeel>() == null)
            button.gameObject.AddComponent<UIButtonFeel>();
    }

    /// <summary>Fredoka on every text under root, except objects that belong to a nested prefab.</summary>
    public static void ApplyFont(Transform root)
    {
        foreach (TextMeshProUGUI text in root.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (PrefabUtility.IsPartOfPrefabInstance(text))
                continue;
            SetFont(text, Font.material);
        }
    }

    private static void SetFont(TextMeshProUGUI text, Material material)
    {
        text.font = Font;
        text.fontSharedMaterial = material;
        text.fontStyle &= ~FontStyles.Bold; // SemiBold already; TMP's fake bold smears it
    }

    // ---------- paper panel ----------

    /// <summary>Paper background as the first child of parent: shadow, sheet (mask), stains, optional tape.</summary>
    public static RectTransform Paper(RectTransform parent, float scale, bool cupRing, bool tape)
    {
        RectTransform paper = Child(parent, "Paper");
        paper.SetAsFirstSibling();
        Stretch(paper, 0f);
        LayoutElement ignore = Get<LayoutElement>(paper);
        ignore.ignoreLayout = true;
        float ppu = 2f / scale;

        Image shadow = Draw(Child(paper, "Shadow"), "Paper_Shadow", Image.Type.Sliced, Color.white, ppu);
        shadow.rectTransform.anchorMin = Vector2.zero;
        shadow.rectTransform.anchorMax = Vector2.one;
        shadow.rectTransform.offsetMin = new Vector2(-12f, -16f) * scale;
        shadow.rectTransform.offsetMax = new Vector2(12f, 8f) * scale;

        Image sheet = Draw(Child(paper, "Sheet"), "Paper_Day", Image.Type.Sliced, Color.white, ppu);
        Stretch(sheet.rectTransform, 0f);
        Get<Mask>(sheet.rectTransform).showMaskGraphic = true;

        Image cloud = Draw(Child(sheet.transform, "Cloud"), "Stain_Cloud_Day", Image.Type.Tiled, Color.white, ppu);
        Stretch(cloud.rectTransform, 0f);
        Blot(sheet.transform, "Blot1", new Vector2(0.04f, 0.94f), 0f, scale);
        Blot(sheet.transform, "Blot2", new Vector2(0.98f, 0.62f), 90f, scale);
        Blot(sheet.transform, "Blot3", new Vector2(0.25f, -0.03f), 0f, scale);
        if (cupRing)
        {
            Image ring = Draw(Child(sheet.transform, "CupRing"), "Stain_CupRing", Image.Type.Simple,
                new Color(DayStain.r, DayStain.g, DayStain.b, 0.3f), 1f);
            Place(ring.rectTransform, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-34f, 26f) * scale, new Vector2(92f, 92f) * scale);
        }

        if (tape)
        {
            Image strip = Draw(Child(paper, "Tape"), "Tape", Image.Type.Simple, Color.white, 1f);
            Place(strip.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -2f) * scale, new Vector2(136f, 40f) * scale);
        }

        return paper;
    }

    private static void Blot(Transform sheet, string name, Vector2 anchor, float angle, float scale)
    {
        Image blot = Draw(Child(sheet, name), "Stain_Blot", Image.Type.Simple, DayStain, 1f);
        Place(blot.rectTransform, anchor, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(190f, 100f) * scale);
        blot.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    // ---------- 3. HUD ----------

    [MenuItem("Tools/Cute Carnage/UI Skin/3 HUD")]
    public static void BuildHud()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(HudPath);
        try
        {
            Transform hud = root.transform.Find("HUDRoot");
            var controller = new SerializedObject(hud.GetComponent<HUDController>());
            var papers = new List<RectTransform>();
            var inkTexts = new List<TextMeshProUGUI>();
            ApplyFont(root.transform);

            // Vitals (top left): HP, hunger.
            var vitals = (RectTransform)hud.Find("VitalsGroup");
            Place(vitals, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(324f, 106f) * K);
            papers.Add(Paper(vitals, K, false, false));
            BarRow((RectTransform)vitals.Find("HealthRow"), "HealthIcon", 32f, HpRed, controller, "hpText");
            BarRow((RectTransform)vitals.Find("HungerRow"), "HungerIcon", 74f, HungerGold, controller, "hungerText");

            // Homebase (bottom centre, no paper): title over the bar, icon hanging off its left end.
            var home = (RectTransform)(hud.Find("HomebaseHealthHUD") ?? vitals.Find("HomebaseHealthHUD"));
            home.SetParent(hud, false);
            BarRow(home, "HomebaseIcon", 0f, BaseTeal, controller, "baseHpText");
            Place(home, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(450f, 61f));
            Place((RectTransform)home.Find("BarRoot"), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(450f, 34f));
            Place((RectTransform)home.Find("HomebaseIcon"), Vector2.zero, new Vector2(1f, 0.5f), new Vector2(-12f, 17f), new Vector2(56f, 56f));
            var title = home.Find("TitleText").GetComponent<TextMeshProUGUI>();
            title.gameObject.SetActive(true);
            SetFont(title, BarTextMaterial); // outlined: there is no panel behind it
            title.color = Color.white;

            // Resources (top right).
            var resources = (RectTransform)hud.Find("ResourcesGroup");
            Place(resources, Vector2.one, Vector2.one, new Vector2(-28f, -24f), new Vector2(310f, 66f) * K);
            papers.Add(Paper(resources, K, false, false));
            resources.Find("ResourcesBackground").gameObject.SetActive(false);
            var slots = (RectTransform)resources.Find("SlotsRoot");
            Stretch(slots, 0f);
            slots.offsetMin = new Vector2(16f * K, 0f);
            slots.offsetMax = new Vector2(-6f * K, 0f);
            string[] names = { "WoodSlot", "ScrapSlot", "FoodSlot" };
            for (int i = 0; i < names.Length; i++)
            {
                var slot = (RectTransform)slots.Find(names[i]);
                slot.anchorMin = new Vector2(i / 3f, 0f);
                slot.anchorMax = new Vector2((i + 1) / 3f, 1f);
                slot.offsetMin = slot.offsetMax = Vector2.zero;
                Place((RectTransform)slot.Find("Icon"), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f) * K, new Vector2(34f, 34f) * K);
                var count = slot.Find("CountText").GetComponent<TextMeshProUGUI>();
                count.rectTransform.offsetMin = new Vector2(47f * K, 0f);
                count.rectTransform.offsetMax = Vector2.zero;
                count.fontSize = 25f * K;
                count.alignment = TextAlignmentOptions.MidlineLeft;
                inkTexts.Add(count);
            }

            // Day/night (top centre): dial in the middle, a paper tag on each side, gauge below (low enough for the night runner to pass under the dial).
            var status = (RectTransform)hud.Find("TopCenterStatus");
            Place(status, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(540f, 151f));
            Transform oldSheet = status.Find("Paper");
            if (oldSheet != null)
                Object.DestroyImmediate(oldSheet.gameObject);
            var dial = (RectTransform)status.Find("Dial");
            Place(dial, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -58f), dial.sizeDelta);
            dial.localScale = Vector3.one * 0.7f; // the sun/moon orbit is tuned for the 164px dial
            papers.Add(StatusTag(status, "LabelTag", "PhaseLabel", -169f, 28f, inkTexts));
            papers.Add(StatusTag(status, "DetailTag", "DetailText", 169f, 20f, inkTexts)); // 20 = widest "ZOMBIES LEFT 123" fits
            var gauge = (RectTransform)status.Find("GaugeTrack");
            Place(gauge, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -141f), new Vector2(300f, 20f));
            Draw(gauge, "Chamfer_White", Image.Type.Sliced, DarkBrown, 3f);

            var theme = Get<PaperHudTheme>((RectTransform)hud);
            var so = new SerializedObject(theme);
            Fill(so, "sheets", papers.Select(p => (Object)p.Find("Sheet").GetComponent<Image>()));
            Fill(so, "clouds", papers.Select(p => (Object)p.Find("Sheet/Cloud").GetComponent<Image>()));
            Fill(so, "stains", papers.SelectMany(p => p.Find("Sheet").Cast<Transform>())
                .Where(t => t.name.StartsWith("Blot")).Select(t => (Object)t.GetComponent<Graphic>()));
            Fill(so, "texts", inkTexts);
            so.FindProperty("daySheet").objectReferenceValue = Load("Paper_Day");
            so.FindProperty("nightSheet").objectReferenceValue = Load("Paper_Night");
            so.FindProperty("dayCloud").objectReferenceValue = Load("Stain_Cloud_Day");
            so.FindProperty("nightCloud").objectReferenceValue = Load("Stain_Cloud_Night");
            so.ApplyModifiedPropertiesWithoutUndo();
            controller.ApplyModifiedPropertiesWithoutUndo();
            theme.Apply(false);
            PrefabUtility.SaveAsPrefabAsset(root, HudPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        RevertHudOverridesInUiRoot();
    }

    /// <summary>Small paper tag beside the dial, with its text centred on it. Returns the paper.</summary>
    private static RectTransform StatusTag(RectTransform status, string tagName, string textName, float x, float fontSize, List<TextMeshProUGUI> inkTexts)
    {
        var top = new Vector2(0.5f, 1f);
        var centre = new Vector2(0.5f, 0.5f);
        RectTransform tag = Child(status, tagName);
        tag.SetAsFirstSibling();
        Place(tag, top, centre, new Vector2(x, -50f), new Vector2(200f, 54f));
        var text = status.Find(textName).GetComponent<TextMeshProUGUI>();
        Place(text.rectTransform, top, centre, new Vector2(x, -50f), new Vector2(184f, 40f));
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        inkTexts.Add(text);
        return Paper(tag, K, false, false);
    }

    private static void BarRow(RectTransform row, string iconName, float y, Color color, SerializedObject controller, string textField)
    {
        Place(row, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(22f, -y) * K, new Vector2(280f, 34f) * K);
        Place((RectTransform)row.Find(iconName), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(34f, 34f) * K);
        var bar = (RectTransform)row.Find("BarRoot");
        Place(bar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(44f * K, 0f), new Vector2(236f, 26f) * K);
        Draw((RectTransform)bar.Find("BarBackground"), "Chamfer_White", Image.Type.Sliced, DarkBrown, 2.4f);
        Image fill = Draw((RectTransform)bar.Find("Fill"), "Bar_Fill", Image.Type.Filled, color, 1f);
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        Stretch(fill.rectTransform, 4f);

        // A fresh text object: Day.unity overrides the old HP text's material with a LiberationSans one.
        Transform old = bar.Find("ValueText");
        if (old != null)
            Object.DestroyImmediate(old.gameObject);
        var value = Get<TextMeshProUGUI>(Child(bar, "BarValueText"));
        SetFont(value, BarTextMaterial);
        Stretch(value.rectTransform, 0f);
        value.fontSize = 17f * K;
        value.color = Color.white;
        value.alignment = TextAlignmentOptions.Center;
        value.textWrappingMode = TextWrappingModes.NoWrap;
        value.raycastTarget = false;
        value.text = "100 / 100";
        value.transform.SetAsLastSibling();
        controller.FindProperty(textField).objectReferenceValue = value;
    }

    // UIRoot carried old per-object tweaks (text tint/material, resource position) on the nested HUDCanvas.
    private static void RevertHudOverridesInUiRoot()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(UiRootPath);
        try
        {
            Transform hud = root.GetComponentInChildren<HUDController>(true).transform.parent;
            foreach (Component c in hud.GetComponentsInChildren<Component>(true))
            {
                if (c is TextMeshProUGUI || c is Image || (c is RectTransform && c.transform != hud))
                    PrefabUtility.RevertObjectOverride(c, InteractionMode.AutomatedAction);
            }
            PrefabUtility.SaveAsPrefabAsset(root, UiRootPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // ---------- 4. menu screens ----------

    // Run after step 2 (it resets the logo's outline material).
    [MenuItem("Tools/Cute Carnage/UI Skin/4 Menu Screens (UIRoot + MainMenu)")]
    public static void BuildMenus()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(UiRootPath);
        try
        {
            var pause = (RectTransform)root.transform.Find("PauseMenuCanvas/Root");
            pause.GetComponent<Image>().color = Dim;
            var menu = (RectTransform)pause.Find("MenuPanel");
            RectTransform window = Window(menu, Centre, Centre, Vector2.zero, new Vector2(540f, 610f), true);
            MenuText(Adopt(window, menu, "Header"), "Paused", 64f, Ink, new Vector2(0f, -78f), new Vector2(440f, 80f));
            Buttons(Adopt(window, menu, "Buttons"), -136f);
            LayoutSettings((RectTransform)pause.Find("SettingsPanel"), Centre, Vector2.zero);
            LayoutConfirm((RectTransform)pause.Find("ConfirmPanel/Box"), 0f);

            // Game over / victory: the whole screen stays the button, the paper only carries the text.
            var over = root.GetComponentInChildren<GameOverPanelUI>(true);
            var overSo = new SerializedObject(over);
            var overRoot = (RectTransform)((GameObject)overSo.FindProperty("panelRoot").objectReferenceValue).transform;
            var dim = overRoot.GetComponent<Image>();
            dim.sprite = null;
            dim.color = Dim;
            window = Window(overRoot, Centre, Centre, Vector2.zero, new Vector2(920f, 300f), true);
            var title = (TextMeshProUGUI)overSo.FindProperty("titleText").objectReferenceValue;
            title.transform.SetParent(window, false);
            MenuText(title.rectTransform, title.text, 72f, LossRed, new Vector2(0f, -125f), new Vector2(860f, 100f));
            var hint = (RectTransform)((GameObject)overSo.FindProperty("continueHint").objectReferenceValue).transform;
            hint.SetParent(window, false);
            MenuText(hint, "Click to continue", 34f, Ink, new Vector2(0f, -215f), new Vector2(860f, 50f));
            overSo.FindProperty("victoryTitleColor").colorValue = WinGreen; // light gold is unreadable on paper
            BuildDeathScreen(over, overSo, overRoot, window, root.GetComponentInChildren<HUDController>(true).GetComponentInParent<Canvas>(true));
            overSo.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, UiRootPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        Scene loaded = SceneManager.GetSceneByPath(MainMenuPath);
        bool wasLoaded = loaded.isLoaded;
        Scene scene = wasLoaded ? loaded : EditorSceneManager.OpenScene(MainMenuPath, OpenSceneMode.Additive);
        var ui = scene.GetRootGameObjects().Select(g => g.GetComponentInChildren<MainMenuUI>(true)).First(m => m != null);
        Camera cam = scene.GetRootGameObjects().Select(g => g.GetComponentInChildren<Camera>(true)).First(m => m != null);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = MenuBackground;
        LayoutMainMenu(ui);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (!wasLoaded)
            EditorSceneManager.CloseScene(scene, true);
    }

    private const string EndArt = "Assets/Art/UI/EndScreens/";

    /// <summary>"YOU DIED": no paper, blood runs over the live scene (DeathScreenUI) while PlayerDeathScene stages it.</summary>
    private static void BuildDeathScreen(GameOverPanelUI over, SerializedObject overSo, RectTransform overRoot, RectTransform window, Canvas hudCanvas)
    {
        RectTransform death = Child(overRoot, "DeathContent");
        Stretch(death, 0f);
        Material flow = AssetDatabase.LoadAssetAtPath<Material>(EndArt + "BloodFlow.mat");
        if (flow == null)
        {
            flow = new Material(Shader.Find("UI/BloodFlow"));
            AssetDatabase.CreateAsset(flow, EndArt + "BloodFlow.mat");
        }

        Image shade = EndImage(death, "Shade", "DeathShade", null, new Color32(0x12, 0x02, 0x04, 0xFF));
        Stretch(shade.rectTransform, 0f);
        Image top = EndImage(death, "BloodTop", "BloodTop", flow, Color.white);
        top.rectTransform.anchorMin = new Vector2(0f, 1f); // full width on any screen
        top.rectTransform.anchorMax = Vector2.one;
        top.rectTransform.pivot = new Vector2(0.5f, 1f);
        top.rectTransform.anchoredPosition = Vector2.zero;
        top.rectTransform.sizeDelta = new Vector2(0f, 720f);
        Image title = EndImage(death, "Title", "BloodTitle_YouDied", flow, Color.white);
        Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(1080f, 420f));
        Image left = EndImage(death, "SplatLeft", "BloodCorner", flow, Color.white);
        Place(left.rectTransform, Vector2.zero, Centre, new Vector2(210f, 220f), CornerSize(left));
        Image right = EndImage(death, "SplatRight", "BloodCorner", flow, Color.white);
        Place(right.rectTransform, new Vector2(1f, 0f), Centre, new Vector2(-160f, 260f), CornerSize(right));
        right.rectTransform.localScale = new Vector3(-0.92f, 0.92f, 1f);
        RectTransform hint = Child(death, "Hint");
        TextMeshProUGUI hintText = MenuText(hint, "Click to continue", 38f, new Color32(0xE2, 0xC4, 0xBC, 0xFF), Vector2.zero, Vector2.zero);
        hintText.fontSharedMaterial = BarTextMaterial;
        Place(hint, new Vector2(0.5f, 0f), Centre, new Vector2(0f, 95f), new Vector2(700f, 60f));
        death.gameObject.SetActive(false);

        var ui = new SerializedObject(Get<DeathScreenUI>(death));
        ui.FindProperty("shade").objectReferenceValue = shade;
        ui.FindProperty("bloodTop").objectReferenceValue = top;
        ui.FindProperty("title").objectReferenceValue = title;
        SerializedProperty splats = ui.FindProperty("splats");
        splats.arraySize = 2;
        splats.GetArrayElementAtIndex(0).objectReferenceValue = left;
        splats.GetArrayElementAtIndex(1).objectReferenceValue = right;
        ui.ApplyModifiedPropertiesWithoutUndo();

        overSo.FindProperty("defaultWindow").objectReferenceValue = window.gameObject;
        overSo.FindProperty("deathContent").objectReferenceValue = death.gameObject;
        overSo.FindProperty("deathHint").objectReferenceValue = hint.gameObject;
        overSo.FindProperty("hudCanvas").objectReferenceValue = hudCanvas;

        var scene = new SerializedObject(Get<PlayerDeathScene>((RectTransform)over.transform));
        const string clips = "Assets/Animations/ZombiePack/";
        scene.FindProperty("fallClip").objectReferenceValue = LoadClip(clips + "zombie death.fbx");
        scene.FindProperty("biteClip").objectReferenceValue = LoadClip(clips + "zombie biting (2).fbx");
        scene.FindProperty("walkClip").objectReferenceValue = LoadClip(clips + "zombie walk.fbx");
        scene.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Vector2 CornerSize(Image image) => image.sprite.rect.size;

    private static AnimationClip LoadClip(string path) => AssetDatabase.LoadAllAssetsAtPath(path)
        .OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));

    private static Image EndImage(RectTransform parent, string name, string file, Material material, Color color)
    {
        string path = EndArt + file + ".png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        bool data = material != null; // flow maps hold numbers, not colours
        if (importer.textureType != TextureImporterType.Sprite || importer.sRGBTexture == data)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.sRGBTexture = !data;
            importer.alphaIsTransparency = !data;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }
        Image image = Get<Image>(Child(parent, name));
        image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        image.material = material;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static readonly Vector2 Centre = new Vector2(0.5f, 0.5f);
    private static readonly Vector2 TopLeft = new Vector2(0f, 1f);
    private static readonly Vector2 MenuCorner = new Vector2(88f, -446f); // top-left corner of the title-screen windows
    private static readonly Color MenuBackground = new Color32(0xC4, 0x66, 0x3C, 0xFF);
    private static readonly Color Dim = new Color32(0x1C, 0x12, 0x0C, 0xB8);
    public static readonly Color LossRed = new Color32(0xA3, 0x36, 0x2A, 0xFF);
    private static readonly Color WinGreen = new Color32(0x3F, 0x6B, 0x2A, 0xFF);

    private static void LayoutMainMenu(MainMenuUI ui)
    {
        var canvas = (RectTransform)ui.transform;
        canvas.GetComponent<CanvasScaler>().matchWidthOrHeight = 1f; // the logo + window column needs the full 1080 height on wide screens
        var titlePanel = (RectTransform)canvas.Find("TitlePanel");
        var menu = (RectTransform)canvas.Find("MenuPanel");

        // One logo behind every panel, so it does not jump between "press any key" and the menu.
        foreach (RectTransform panel in new[] { titlePanel, menu })
        {
            Transform oldLogo = panel.Find("Logo");
            if (oldLogo != null)
                Object.DestroyImmediate(oldLogo.gameObject);
        }
        RectTransform logo = Child(canvas, "Logo");
        logo.SetAsFirstSibling();
        Place(logo, TopLeft, TopLeft, new Vector2(88f, -36f), new Vector2(900f, 320f));
        LogoText(logo, "Shade", LogoBackMaterial(), DarkBrown, new Vector2(0f, -9f), false);
        LogoText(logo, "Outline", LogoBackMaterial(), DarkBrown, Vector2.zero, false);
        LogoText(logo, "Face", Font.material, Color.white, Vector2.zero, true);

        var press = (RectTransform)titlePanel.Find("PressAnyKey");
        MenuText(press, "Press any key", 44f, Cream, Vector2.zero, new Vector2(600f, 60f));
        press.GetComponent<TextMeshProUGUI>().alignment = TextAlignmentOptions.MidlineLeft;
        Place(press, TopLeft, TopLeft, new Vector2(96f, -430f), new Vector2(600f, 60f));

        RectTransform window = Window(menu, TopLeft, TopLeft, MenuCorner, new Vector2(524f, 590f), true);
        RectTransform day = Child(window, "SaveText");
        TextMeshProUGUI dayText = MenuText(day, "Day 1", 42f, Ink, Vector2.zero, Vector2.zero);
        dayText.alignment = TextAlignmentOptions.MidlineLeft;
        Place(day, TopLeft, new Vector2(0f, 0.5f), new Vector2(54f, -76f), new Vector2(300f, 56f));
        RectTransform badge = Child(window, "SavedBadge");
        Draw(badge, "Chamfer_White", Image.Type.Sliced, DarkBrown, 2f);
        Place(badge, Vector2.one, new Vector2(1f, 0.5f), new Vector2(-54f, -76f), new Vector2(98f, 44f));
        MenuText(Child(badge, "Label"), "Saved", 23f, Gold, Vector2.zero, Vector2.zero);
        Stretch((RectTransform)badge.Find("Label"), 0f);
        Buttons(Adopt(window, menu, "Buttons"), -124f);

        LayoutSettings((RectTransform)canvas.Find("SettingsPanel"), TopLeft, MenuCorner);
        canvas.Find("OverwriteConfirmPanel").GetComponent<Image>().color = Dim;
        LayoutConfirm((RectTransform)canvas.Find("OverwriteConfirmPanel/Box"), -140f); // below the logo

        var so = new SerializedObject(ui);
        so.FindProperty("saveText").objectReferenceValue = dayText;
        so.FindProperty("savedBadge").objectReferenceValue = badge.gameObject;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void LogoText(RectTransform logo, string name, Material material, Color color, Vector2 offset, bool twoTone)
    {
        RectTransform rect = Child(logo, name);
        string text = twoTone
            ? $"<color=#{ColorUtility.ToHtmlStringRGB(Cream)}>Cute</color>\n<color=#{ColorUtility.ToHtmlStringRGB(LogoGold)}>Carnage</color>"
            : "Cute\nCarnage";
        TextMeshProUGUI t = MenuText(rect, text, 156f, color, Vector2.zero, Vector2.zero);
        t.fontSharedMaterial = material;
        t.alignment = TextAlignmentOptions.TopLeft;
        t.lineSpacing = -30f;
        Stretch(rect, 0f);
        rect.anchoredPosition = offset;
    }

    private static readonly Color LogoGold = new Color32(0xFF, 0xC2, 0x5C, 0xFF);

    private static Material LogoBackMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(LogoBackMaterialPath);
        if (mat == null)
        {
            mat = new Material(Font.material) { name = "Fredoka-SemiBold Logo Back" };
            AssetDatabase.CreateAsset(mat, LogoBackMaterialPath);
        }
        mat.SetFloat(ShaderUtilities.ID_FaceDilate, 1f); // fattest the SDF padding allows: the thick dark rim
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>Paper window inside a full-screen panel; the panel keeps the show/hide role.</summary>
    private static RectTransform Window(RectTransform panel, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size, bool cupRing)
    {
        RectTransform window = Child(panel, "Window");
        Place(window, anchor, pivot, position, size);
        Paper(window, 1.5f, cupRing, true);
        return window;
    }

    // Moves an existing, referenced object into the window (second run: it is already there).
    private static RectTransform Adopt(RectTransform window, RectTransform panel, string name)
    {
        var t = (RectTransform)(panel.Find(name) ?? window.Find(name));
        t.SetParent(window, false);
        return t;
    }

    private static void Buttons(RectTransform buttons, float y)
    {
        Place(buttons, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(420f, 408f));
        var layout = buttons.GetComponent<VerticalLayoutGroup>();
        layout.spacing = 24f;
        layout.childAlignment = TextAnchor.UpperCenter;
    }

    private static void LayoutSettings(RectTransform panel, Vector2 anchor, Vector2 position)
    {
        RectTransform window = Window(panel, anchor, anchor, position, new Vector2(700f, 590f), true);
        MenuText(Adopt(window, panel, "Header"), "Settings", 60f, Ink, new Vector2(0f, -78f), new Vector2(560f, 80f));
        string[] rows = { "Volume", "Fullscreen", "ScreenShake" };
        for (int i = 0; i < rows.Length; i++)
        {
            float y = -178f - i * 84f;
            RectTransform label = Adopt(window, panel, rows[i] + "Label");
            var text = label.GetComponent<TextMeshProUGUI>();
            MenuText(label, text.text, 36f, Ink, Vector2.zero, Vector2.zero);
            text.alignment = TextAlignmentOptions.MidlineLeft;
            Place(label, TopLeft, new Vector2(0f, 0.5f), new Vector2(64f, y), new Vector2(300f, 56f));
            RectTransform control = Adopt(window, panel, rows[i] + (i == 0 ? "Slider" : "Toggle"));
            Place(control, Vector2.one, new Vector2(1f, 0.5f), new Vector2(-64f, y), i == 0 ? new Vector2(270f, 40f) : new Vector2(56f, 56f));
            if (i == 0) SkinSlider(control);
            else SkinToggle(control);
        }
        RectTransform back = Adopt(window, panel, "BackButton");
        Place(back, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(420f, 84f));
    }

    private static void SkinSlider(RectTransform slider)
    {
        Image track = Draw(slider.Find("Background"), "Chamfer_White", Image.Type.Sliced, DarkBrown, 2.4f);
        track.raycastTarget = true; // a click on the bar jumps there
        Stretch(track.rectTransform, 0f);
        track.rectTransform.offsetMin = new Vector2(0f, 8f);
        track.rectTransform.offsetMax = new Vector2(0f, -8f);
        var area = (RectTransform)slider.Find("Fill Area");
        Stretch(area, 0f);
        area.offsetMin = new Vector2(4f, 12f);
        area.offsetMax = new Vector2(-14f, -12f);
        Image fill = Draw(area.Find("Fill"), "Bar_Fill", Image.Type.Simple, HungerGold, 1f);
        fill.rectTransform.sizeDelta = Vector2.zero;
        var handles = (RectTransform)slider.Find("Handle Slide Area");
        Stretch(handles, 0f);
        handles.offsetMin = new Vector2(14f, 0f);
        handles.offsetMax = new Vector2(-14f, 0f);
        Image handle = Draw(handles.Find("Handle"), "Btn_Normal", Image.Type.Sliced, Color.white, 3f);
        handle.raycastTarget = true;
        handle.rectTransform.sizeDelta = new Vector2(28f, 0f);
    }

    private static void SkinToggle(RectTransform toggle)
    {
        Image box = Draw(toggle.Find("Background"), "Btn_Normal", Image.Type.Sliced, Color.white, 2f);
        box.raycastTarget = true;
        Stretch(box.rectTransform, 0f);
        var check = (RectTransform)box.transform.Find("Checkmark");
        check.GetComponent<Image>().color = Ink;
        Place(check, Centre, Centre, new Vector2(0f, 3f), new Vector2(48f, 48f));
    }

    private static void LayoutConfirm(RectTransform box, float y)
    {
        box.GetComponent<Image>().enabled = false; // replaced by the paper
        Place(box, Centre, Centre, new Vector2(0f, y), new Vector2(920f, 400f));
        Paper(box, 1.5f, false, true);
        var header = (RectTransform)box.Find("Header");
        MenuText(header, header.GetComponent<TextMeshProUGUI>().text, 54f, Ink, new Vector2(0f, -92f), new Vector2(840f, 80f));
        var body = (RectTransform)box.Find("Body");
        MenuText(body, body.GetComponent<TextMeshProUGUI>().text, 32f, Ink, new Vector2(0f, -172f), new Vector2(840f, 60f));
        Place((RectTransform)box.Find("YesButton"), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-170f, 62f), new Vector2(300f, 84f));
        Place((RectTransform)box.Find("NoButton"), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(170f, 62f), new Vector2(300f, 84f));
    }

    /// <summary>Centred one-line text placed from the top centre of its parent.</summary>
    private static TextMeshProUGUI MenuText(RectTransform rect, string value, float size, Color color, Vector2 position, Vector2 area)
    {
        var text = Get<TextMeshProUGUI>(rect);
        SetFont(text, Font.material);
        text.text = value;
        text.fontSize = size;
        text.enableAutoSizing = false;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        Place(rect, new Vector2(0.5f, 1f), Centre, position, area);
        return text;
    }

    // ---------- helpers ----------

    private static void Fill(SerializedObject so, string field, IEnumerable<Object> values)
    {
        SerializedProperty array = so.FindProperty(field);
        Object[] items = values.ToArray();
        array.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++)
            array.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }

    public static Image Draw(Transform target, string sprite, Image.Type type, Color color, float ppuMultiplier)
    {
        Image image = Get<Image>((RectTransform)target);
        image.sprite = Load(sprite);
        image.type = type;
        image.color = color;
        image.pixelsPerUnitMultiplier = ppuMultiplier;
        image.raycastTarget = false;
        return image;
    }

    private static T Get<T>(RectTransform target) where T : Component
    {
        T c = target.GetComponent<T>();
        return c != null ? c : target.gameObject.AddComponent<T>();
    }

    private static RectTransform Child(Transform parent, string name)
    {
        Transform t = parent.Find(name);
        if (t == null)
        {
            t = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer }.transform;
            t.SetParent(parent, false);
        }
        return (RectTransform)t;
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }
}
