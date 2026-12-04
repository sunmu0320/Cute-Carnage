using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Lays out the shared Fence/Tower StructureActionPanel (UIRoot prefab) in the wood/parchment style of the
/// 2026-12-03 reference mock: dark frame + double line, dark header band (icon / title / tier badge), cream body,
/// one dark stats card (HP + Tower stats), Evolve bar, Upgrade/Repair side by side with key cap and cost well,
/// ESC tag on the top-right of the frame.
/// Placeholder flat colors only - real sprites come later: put them on the named Images (FrameLine, HeaderBG,
/// StatsCard, IconRoot/Img, Wood/ScrapIcon ...) and drop the color here.
/// Idempotent: every object is found through StructureActionPanelUI's SerializeFields (or by name under them),
/// referenced objects are never recreated. Run: Tools/UI Builders/Build Structure Action Panel.
/// </summary>
public static class StructureActionPanelUIBuilder
{
    private const string MenuPath = "Tools/UI Builders/Build Structure Action Panel";
    private const string PrefabPath = "Assets/Prefabs/UI/UIRoot.prefab";
    private const string FrameSpritePath = "Assets/Art/UI/kenney_fantasy-ui-borders/PNG/Double/Border/panel-border-014.png";

    private const float Width = 420f;
    private const float Frame = 10f; // StructureActionPanelUI.BackgroundBorderExtraHeight = Frame * 2
    private const int Pad = 16;
    private const float Gap = 14f;

    private static readonly Color FrameColor = Hex("4B3A2F");
    private static readonly Color FrameLineColor = Hex("CDB48C");
    private static readonly Color HeaderColor = Hex("574537");
    private static readonly Color BodyColor = Hex("EBDDBF");
    private static readonly Color CardColor = Hex("5E4E42");
    private static readonly Color LabelColor = Hex("E6D5B8");
    private static readonly Color HpTrackColor = Hex("3A2D25");
    private static readonly Color HpFillColor = Hex("E5735C");
    private static readonly Color EvolveColor = Hex("D8C8A6");
    private static readonly Color EvolveTextColor = Hex("8A7458");
    private static readonly Color UpgradeColor = Hex("7B5535");
    private static readonly Color UpgradeWellColor = Hex("5A3C24");
    private static readonly Color RepairColor = Hex("4F6A57");
    private static readonly Color RepairWellColor = Hex("3C5444");
    private static readonly Color KeyCapColor = Hex("F1E4C8");
    private static readonly Color DarkTextColor = Hex("3E2F25");
    private static readonly Color TierColor = Hex("CDA66E");
    private static readonly Color EscColor = Hex("3D3029");
    private static readonly Color WoodColor = Hex("B07A45");
    private static readonly Color ScrapColor = Hex("9AA3A8");

    [MenuItem(MenuPath)]
    public static void Build()
    {
        Sprite frameSprite = EnsureFrameSprite();
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            StructureActionPanelUI ui = root.GetComponentsInChildren<StructureActionPanelUI>(true)
                .FirstOrDefault(p => p.gameObject.name == "StructureActionPanel");
            if (ui == null)
            {
                Debug.LogError("StructureActionPanelUIBuilder: StructureActionPanel not found. Nothing saved.");
                return;
            }

            SerializedObject so = new SerializedObject(ui);
            T Ref<T>(string field) where T : Object => so.FindProperty(field).objectReferenceValue as T;

            RectTransform panel = (RectTransform)ui.transform;
            RectTransform background = Ref<RectTransform>("background");
            RectTransform border = Ref<RectTransform>("backgroundBorder");
            RectTransform content = Ref<RectTransform>("contentRoot");
            TextMeshProUGUI title = Ref<TextMeshProUGUI>("titleText");
            Transform hp = Ref<GameObject>("hpSection")?.transform;
            Transform stats = Ref<GameObject>("statsSection")?.transform;
            Button evolve = Ref<Button>("evolveButton");
            Button upgrade = Ref<Button>("upgradeButton");
            Button repair = Ref<Button>("repairButton");
            Button close = Ref<Button>("closeButton");
            if (background == null || border == null || content == null || title == null || hp == null || stats == null
                || evolve == null || upgrade == null || repair == null || close == null)
            {
                Debug.LogError("StructureActionPanelUIBuilder: a required StructureActionPanelUI reference is missing. Nothing saved.");
                return;
            }

            // Frame: dark border box with the double line on it, cream body inside.
            panel.sizeDelta = new Vector2(Width, panel.sizeDelta.y);
            Center(background, new Vector2(Width, background.sizeDelta.y));
            Paint(background, BodyColor);
            Center(border, new Vector2(Width + Frame * 2f, background.sizeDelta.y + Frame * 2f));
            Paint(border, FrameColor);
            Image line = Paint(Child(border, "FrameLine"), FrameLineColor);
            Stretch(line.rectTransform, 2f);
            line.sprite = frameSprite;
            line.type = Image.Type.Sliced;
            line.pixelsPerUnitMultiplier = 2f; // 4px source lines -> 2px

            VerticalLayoutGroup contentLayout = content.GetComponent<VerticalLayoutGroup>();
            contentLayout.padding = new RectOffset(Pad, Pad, Pad, Pad);
            contentLayout.spacing = Gap;
            contentLayout.childAlignment = TextAnchor.UpperCenter;
            // Every layout group drives its children's heights from LayoutElements (no nested ContentSizeFitters):
            // a nested fitter only sizes its section after the parent has already summed the old heights, so the
            // first open came out too short. Driven rects also ignore stale RectTransform overrides in Day.unity.
            SetControl(contentLayout, true, true);

            // Header: icon | title (flexible) | tier badge, on a band that reaches the panel edges.
            Transform titleStack = title.transform.parent;
            RectTransform header = (RectTransform)titleStack.parent;
            RemoveLayoutElement(header);
            Height(header, 64f + Gap);
            HorizontalLayoutGroup headerLayout = header.GetComponent<HorizontalLayoutGroup>();
            headerLayout.padding = new RectOffset(0, 0, 0, (int)Gap);
            headerLayout.spacing = 14f;
            headerLayout.childAlignment = TextAnchor.MiddleLeft;
            SetControl(headerLayout, true, true);

            Image headerBg = Paint(Child(header, "HeaderBG"), HeaderColor);
            headerBg.transform.SetAsFirstSibling();
            headerBg.rectTransform.anchorMin = Vector2.zero;
            headerBg.rectTransform.anchorMax = Vector2.one;
            headerBg.rectTransform.offsetMin = new Vector2(-Pad, 0f);
            headerBg.rectTransform.offsetMax = new Vector2(Pad, Pad);
            Layout(headerBg.transform).ignoreLayout = true;

            Transform icon = header.Find("IconRoot");
            if (icon != null)
            {
                FixedSize(icon, 64f, 64f);
            }

            LayoutElement titleSlot = Layout(titleStack);
            titleSlot.minWidth = 0f;
            titleSlot.flexibleWidth = 1f;
            Height(titleStack, 32f);
            VerticalLayoutGroup titleLayout = titleStack.GetComponent<VerticalLayoutGroup>();
            titleLayout.childAlignment = TextAnchor.MiddleLeft;
            SetControl(titleLayout, true, true);
            Text(title, 24f, Color.white, TextAlignmentOptions.MidlineLeft, 32f);
            Height(title.transform, 32f);
            TextMeshProUGUI subtitle = Ref<TextMeshProUGUI>("subtitleText");
            if (subtitle != null)
            {
                subtitle.gameObject.SetActive(false); // not in the mock; code still writes it
            }

            TextMeshProUGUI tierText = Ref<TextMeshProUGUI>("tierBadgeText");
            if (tierText != null)
            {
                Transform tierFill = tierText.transform.parent;
                Transform tierBadge = tierFill.parent;
                FixedSize(tierBadge, 40f, 28f);
                Paint(tierBadge, TierColor);
                Paint(tierFill, Color.clear);
                Stretch((RectTransform)tierFill, 0f);
                Text(tierText, 15f, DarkTextColor, TextAlignmentOptions.Center, 0f);
            }

            // Stats card: HP block + Tower stat rows (Fence hides the rows; StructureActionPanelUI hides the
            // whole card when both are hidden).
            RectTransform card = (RectTransform)Child(content, "StatsCard");
            card.SetSiblingIndex(header.GetSiblingIndex() + 1);
            Paint(card, CardColor);
            VerticalLayoutGroup cardLayout = Get<VerticalLayoutGroup>(card);
            cardLayout.padding = new RectOffset(14, 14, 12, 14);
            cardLayout.spacing = 10f;
            cardLayout.childAlignment = TextAnchor.UpperLeft;
            SetControl(cardLayout, true, true);
            RemoveFitter(card);
            hp.SetParent(card, false);
            stats.SetParent(card, false);
            hp.SetSiblingIndex(0);
            stats.SetSiblingIndex(1);
            so.FindProperty("statsCard").objectReferenceValue = card.gameObject;

            BuildHpSection(hp, Ref<TextMeshProUGUI>("hpText"), Ref<Image>("hpFill"));
            so.FindProperty("hpPreview").objectReferenceValue = BuildHpPreview(Ref<Image>("hpFill"));
            BuildStatsSection(stats);

            // Evolve: flat bar, its disabled look is the bar itself.
            RectTransform evolveRect = (RectTransform)evolve.transform;
            RemoveLayoutElement(evolveRect);
            evolveRect.SetSiblingIndex(card.GetSiblingIndex() + 1);
            Height(evolveRect, 34f);
            Flat(Paint(evolveRect, EvolveColor));
            ColorBlock evolveColors = evolve.colors;
            evolveColors.disabledColor = Color.white;
            evolve.colors = evolveColors;
            TextMeshProUGUI evolveText = Ref<TextMeshProUGUI>("evolveButtonText");
            if (evolveText != null)
            {
                Stretch(evolveText.rectTransform, 0f);
                Text(evolveText, 12f, EvolveTextColor, TextAlignmentOptions.Center, 0f);
                evolveText.characterSpacing = 4f;
            }

            // Upgrade | Repair, equal halves (Upgrade fills the row when Repair is hidden).
            RectTransform actions = (RectTransform)upgrade.transform.parent;
            RemoveLayoutElement(actions);
            actions.SetSiblingIndex(evolveRect.GetSiblingIndex() + 1);
            HorizontalLayoutGroup actionsLayout = actions.GetComponent<HorizontalLayoutGroup>();
            actionsLayout.spacing = 12f;
            actionsLayout.childAlignment = TextAnchor.UpperLeft;
            SetControl(actionsLayout, true, true);
            RemoveFitter(actions);
            BuildActionButton(upgrade, UpgradeColor, UpgradeWellColor, "UPGRADE");
            BuildActionButton(repair, RepairColor, RepairWellColor, "REPAIR");

            // ESC tag on the frame's top-right edge.
            RectTransform closeRect = (RectTransform)close.transform;
            closeRect.anchorMin = Vector2.one;
            closeRect.anchorMax = Vector2.one;
            closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.anchoredPosition = new Vector2(-14f, Frame);
            closeRect.sizeDelta = new Vector2(40f, 20f);
            Flat(Paint(closeRect, EscColor));
            Transform keyLabel = close.transform.Find("KeyLabel");
            if (keyLabel != null)
            {
                Stretch((RectTransform)keyLabel, 0f);
                Paint(keyLabel, Color.clear);
                TextMeshProUGUI escText = keyLabel.GetComponentInChildren<TextMeshProUGUI>(true);
                Stretch(escText.rectTransform, 0f);
                Text(escText, 10f, LabelColor, TextAlignmentOptions.Center, 0f);
                escText.text = "ESC";
            }
            closeRect.SetAsLastSibling();

            so.ApplyModifiedPropertiesWithoutUndo();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log("StructureActionPanelUIBuilder: StructureActionPanel laid out.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // "HP ......... 120 / 150" on top, bar along the bottom. No layout group inside: fixed 38px block.
    private static void BuildHpSection(Transform hp, TextMeshProUGUI value, Image fill)
    {
        RemoveFitter(hp);
        Height(hp, 38f);

        TextMeshProUGUI label = hp.GetComponentsInChildren<TextMeshProUGUI>(true).FirstOrDefault(t => t != value);
        if (label != null)
        {
            label.gameObject.name = "HpLabel";
            Corner(label.rectTransform, new Vector2(0f, 1f), new Vector2(120f, 20f));
            Text(label, 13f, LabelColor, TextAlignmentOptions.MidlineLeft, 20f);
            label.text = "HP";
        }

        if (value != null)
        {
            Corner(value.rectTransform, new Vector2(1f, 1f), new Vector2(160f, 20f));
            Text(value, 15f, Color.white, TextAlignmentOptions.MidlineRight, 20f);
        }

        Transform track = hp.Find("HpFrame");
        if (track != null)
        {
            BottomBar((RectTransform)track);
            track.GetComponent<Image>().color = HpTrackColor;
        }

        if (fill != null)
        {
            BottomBar(fill.rectTransform);
            fill.color = HpFillColor;
            fill.type = Image.Type.Filled; // keeps its sprite: a Filled Image without one ignores fillAmount
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        }
    }

    // Repair preview: a Filled copy of the HP fill drawn right behind it (RepairPreviewFill sets amount/colour/blink).
    private static RepairPreviewFill BuildHpPreview(Image fill)
    {
        if (fill == null)
            return null;
        RectTransform rect = (RectTransform)Child(fill.transform.parent, "HpPreview");
        rect.SetSiblingIndex(fill.transform.GetSiblingIndex());
        BottomBar(rect);
        rect.gameObject.layer = fill.gameObject.layer;
        Image image = rect.GetComponent<Image>();
        if (image == null) image = rect.gameObject.AddComponent<Image>();
        image.sprite = fill.sprite;
        image.raycastTarget = false;
        image.type = Image.Type.Filled;
        image.fillMethod = Image.FillMethod.Horizontal;
        image.fillOrigin = (int)Image.OriginHorizontal.Left;
        RepairPreviewFill preview = rect.GetComponent<RepairPreviewFill>();
        if (preview == null) preview = rect.gameObject.AddComponent<RepairPreviewFill>();
        rect.gameObject.SetActive(false);
        return preview;
    }

    private static void BuildStatsSection(Transform stats)
    {
        VerticalLayoutGroup layout = stats.GetComponent<VerticalLayoutGroup>();
        layout.spacing = 4f;
        layout.childAlignment = TextAnchor.UpperLeft;
        SetControl(layout, true, true);
        RemoveFitter(stats);

        foreach (Transform row in stats)
        {
            Height(row, 20f);
            HorizontalLayoutGroup rowLayout = row.GetComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = 8f;
            rowLayout.childAlignment = TextAnchor.MiddleLeft;
            rowLayout.childControlWidth = true;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandHeight = false;

            TextMeshProUGUI label = row.Find("Label").GetComponent<TextMeshProUGUI>();
            Text(label, 12f, LabelColor, TextAlignmentOptions.MidlineLeft, 20f);
            Layout(label.transform).flexibleWidth = 1f;
            Height(label.transform, 20f);

            TextMeshProUGUI value = row.Find("ValueText").GetComponent<TextMeshProUGUI>();
            Text(value, 15f, Color.white, TextAlignmentOptions.MidlineRight, 20f);
            Layout(value.transform).preferredWidth = 90f;
            Height(value.transform, 20f);
        }
    }

    // [E] UPGRADE (+30 HP)   over a darker cost well: [wood] 10  [scrap] 5
    private static void BuildActionButton(Button button, Color body, Color well, string label)
    {
        RectTransform rect = (RectTransform)button.transform;
        RemoveLayoutElement(rect);
        Flat(Paint(rect, body));
        Layout(rect).flexibleWidth = 1f;

        VerticalLayoutGroup layout = button.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(10, 10, 10, 10);
        layout.spacing = 8f;
        layout.childAlignment = TextAnchor.UpperLeft;
        SetControl(layout, true, true);

        Transform row = button.transform.Find("ActionRow");
        Height(row, 24f);
        HorizontalLayoutGroup rowLayout = row.GetComponent<HorizontalLayoutGroup>();
        rowLayout.spacing = 8f;
        rowLayout.childAlignment = TextAnchor.MiddleLeft;
        rowLayout.childControlWidth = true;
        rowLayout.childForceExpandWidth = false;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandHeight = false;

        Transform key = row.Find("KeyLabel");
        if (key != null)
        {
            FixedSize(key, 24f, 24f);
            Paint(key, KeyCapColor);
            Text(key.GetComponentInChildren<TextMeshProUGUI>(true), 13f, DarkTextColor, TextAlignmentOptions.Center, 0f);
        }

        TextMeshProUGUI labelText = row.Find("Text (TMP)").GetComponent<TextMeshProUGUI>();
        Text(labelText, 15f, Color.white, TextAlignmentOptions.MidlineLeft, 24f);
        Height(labelText.transform, 24f);
        labelText.text = label; // Upgrade's label is rewritten at runtime (INSTALL/UPGRADE)

        Transform amount = row.Find("RepairAmountText");
        if (amount != null)
        {
            Text(amount.GetComponent<TextMeshProUGUI>(), 12f, LabelColor, TextAlignmentOptions.MidlineLeft, 24f);
            Height(amount, 24f);
        }

        Transform costRoot = button.transform.Find("CostRoot");
        Height(costRoot, 30f);
        Paint(costRoot, well);
        HorizontalLayoutGroup costLayout = costRoot.GetComponent<HorizontalLayoutGroup>();
        costLayout.padding = new RectOffset(10, 10, 0, 0);
        costLayout.spacing = 8f;
        costLayout.childAlignment = TextAnchor.MiddleLeft;
        SetControl(costLayout, true, true);
        CostEntry(costRoot.Find("WoodCost"), "WoodIcon", "WoodCountText", WoodColor);
        CostEntry(costRoot.Find("ScrapCost"), "ScrapIcon", "ScrapCountText", ScrapColor);
    }

    private static void CostEntry(Transform entry, string iconName, string countName, Color iconColor)
    {
        Height(entry, 20f);
        HorizontalLayoutGroup layout = entry.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = 6f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true;
        layout.childForceExpandWidth = false;
        layout.childControlHeight = true;
        layout.childForceExpandHeight = false;
        FixedSize(entry.Find(iconName), 18f, 18f);
        entry.Find(iconName).GetComponent<Image>().color = iconColor;
        TextMeshProUGUI count = entry.Find(countName).GetComponent<TextMeshProUGUI>();
        Text(count, 14f, Color.white, TextAlignmentOptions.MidlineLeft, 20f);
        Layout(count.transform).preferredWidth = 36f;
        Height(count.transform, 20f);
    }

    // Kenney double-line border (CC0) as a 9-sliced sprite: lines at 0-3 and 8-11px, corner art within 24px.
    private static Sprite EnsureFrameSprite()
    {
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(FrameSpritePath);
        Vector4 slice = new Vector4(24f, 24f, 24f, 24f);
        if (importer.textureType != TextureImporterType.Sprite || importer.spriteBorder != slice)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = slice;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(FrameSpritePath);
    }

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color color);
        return color;
    }

    private static T Get<T>(Component target) where T : Component
    {
        return target.GetComponent<T>() ?? target.gameObject.AddComponent<T>();
    }

    private static Transform Child(Transform parent, string name)
    {
        Transform existing = parent.Find(name);
        if (existing != null)
        {
            return existing;
        }

        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static Image Paint(Component target, Color color)
    {
        Image image = Get<Image>(target);
        image.color = color;
        return image;
    }

    private static void Flat(Image image)
    {
        image.sprite = null;
        image.type = Image.Type.Simple;
    }

    private static void Text(TextMeshProUGUI text, float size, Color color, TextAlignmentOptions alignment, float height)
    {
        text.fontSize = size;
        text.enableAutoSizing = false;
        text.fontStyle = FontStyles.Bold;
        text.color = color;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        text.margin = Vector4.zero; // old hand edits left offsets (RepairAmountText had -20)
        if (height > 0f)
        {
            text.rectTransform.sizeDelta = new Vector2(text.rectTransform.sizeDelta.x, height);
        }
    }

    private static LayoutElement Layout(Transform target)
    {
        return Get<LayoutElement>(target);
    }

    private static void RemoveLayoutElement(Transform target)
    {
        LayoutElement element = target.GetComponent<LayoutElement>();
        if (element != null)
        {
            Object.DestroyImmediate(element);
        }
    }

    private static void Height(Transform target, float height)
    {
        LayoutElement element = Layout(target);
        element.minHeight = height;
        element.preferredHeight = height;
        element.flexibleHeight = 0f;
    }

    private static void RemoveFitter(Transform target)
    {
        ContentSizeFitter fitter = target.GetComponent<ContentSizeFitter>();
        if (fitter != null)
        {
            Object.DestroyImmediate(fitter);
        }
    }

    private static void FixedSize(Transform target, float width, float height)
    {
        ((RectTransform)target).sizeDelta = new Vector2(width, height);
        LayoutElement element = Layout(target);
        element.minWidth = width;
        element.preferredWidth = width;
        element.flexibleWidth = 0f;
        element.minHeight = height;
        element.preferredHeight = height;
        element.flexibleHeight = 0f;
    }

    private static void SetControl(HorizontalOrVerticalLayoutGroup layout, bool width, bool height)
    {
        layout.childControlWidth = width;
        layout.childForceExpandWidth = width;
        layout.childControlHeight = height;
        layout.childForceExpandHeight = false;
    }

    private static void Center(RectTransform rect, Vector2 size)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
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

    private static void Corner(RectTransform rect, Vector2 corner, Vector2 size)
    {
        rect.anchorMin = corner;
        rect.anchorMax = corner;
        rect.pivot = corner;
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;
    }

    private static void BottomBar(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(0f, 10f);
    }
}
