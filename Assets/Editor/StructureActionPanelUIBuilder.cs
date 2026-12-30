using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Lays out the shared Fence/Tower StructureActionPanel (UIRoot prefab) in the paper style of the approved mockup 9:
/// stained paper with tape, title + tier badge, one tan stats card (HP + Tower stats), Evolve bar, Upgrade/Repair side
/// by side with key cap and costs, ESC tag on the top-right. Sprites, font and buttons come from PaperUISkin.
/// Idempotent: every object is found through StructureActionPanelUI's SerializeFields (or by name under them),
/// referenced objects are never recreated. Run: Tools/UI Builders/Build Structure Action Panel.
/// </summary>
public static class StructureActionPanelUIBuilder
{
    private const string MenuPath = "Tools/UI Builders/Build Structure Action Panel";
    private const string PrefabPath = "Assets/Prefabs/UI/UIRoot.prefab";
    private const float Width = 420f;
    private const float Frame = 10f; // StructureActionPanelUI.BackgroundBorderExtraHeight = Frame * 2
    private const int Pad = 24;
    private const float Gap = 14f;

    private const float Scale = 1.15f; // mockup CSS px -> panel units
    private static readonly Color Ink = PaperUISkin.Ink;
    private static readonly Color IconTint = Color.white;
    private const string WoodIcon = "Assets/Art/UI/HUD/Three-log wood bundle icon-2.png";
    private const string ScrapIcon = "Assets/Art/UI/HUD/Faceted silver hex bolt-4.png";

    [MenuItem(MenuPath)]
    public static void Build()
    {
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

            // Paper sheet on Background; the old frame box stays (StructureActionPanelUI sizes it) but draws nothing.
            panel.sizeDelta = new Vector2(Width, panel.sizeDelta.y);
            Center(background, new Vector2(Width, background.sizeDelta.y));
            Paint(background, Color.clear);
            PaperUISkin.Paper(background, Scale, true, true);
            Center(border, new Vector2(Width + Frame * 2f, background.sizeDelta.y + Frame * 2f));
            border.GetComponent<Image>().enabled = false;
            Child(border, "FrameLine").gameObject.SetActive(false);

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
            Height(header, 40f);
            HorizontalLayoutGroup headerLayout = header.GetComponent<HorizontalLayoutGroup>();
            headerLayout.padding = new RectOffset(0, 0, 0, 0);
            headerLayout.spacing = 14f;
            headerLayout.childAlignment = TextAnchor.MiddleLeft;
            SetControl(headerLayout, true, true);
            headerLayout.childForceExpandWidth = false; // the title takes the free width, the badge stays small

            Child(header, "HeaderBG").gameObject.SetActive(false);
            Transform icon = header.Find("IconRoot");
            if (icon != null)
            {
                icon.gameObject.SetActive(false); // no structure icons yet; the mockup has none
            }

            LayoutElement titleSlot = Layout(titleStack);
            titleSlot.minWidth = 0f;
            titleSlot.flexibleWidth = 1f;
            Height(titleStack, 40f);
            VerticalLayoutGroup titleLayout = titleStack.GetComponent<VerticalLayoutGroup>();
            titleLayout.childAlignment = TextAnchor.MiddleLeft;
            SetControl(titleLayout, true, true);
            Text(title, 31f, Ink, TextAlignmentOptions.MidlineLeft, 40f);
            Height(title.transform, 40f);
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
                PaperUISkin.Draw(tierBadge, "Chamfer_White", Image.Type.Sliced, PaperUISkin.DarkBrown, 3f);
                Paint(tierFill, Color.clear);
                Stretch((RectTransform)tierFill, 0f);
                Text(tierText, 17f, PaperUISkin.Gold, TextAlignmentOptions.Center, 0f);
            }

            // Stats card: HP block + Tower stat rows (Fence hides the rows; StructureActionPanelUI hides the
            // whole card when both are hidden).
            RectTransform card = (RectTransform)Child(content, "StatsCard");
            card.SetSiblingIndex(header.GetSiblingIndex() + 1);
            PaperUISkin.Draw(card, "Chamfer_White", Image.Type.Sliced, PaperUISkin.Well, 2f);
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

            RectTransform evolveRect = (RectTransform)evolve.transform;
            RemoveLayoutElement(evolveRect);
            evolveRect.SetSiblingIndex(card.GetSiblingIndex() + 1);
            Height(evolveRect, 42f);
            PaperUISkin.SkinButton(evolve, PaperUISkin.ButtonKind.Normal, 0.9f);
            TextMeshProUGUI evolveText = Ref<TextMeshProUGUI>("evolveButtonText");
            if (evolveText != null)
            {
                Stretch(evolveText.rectTransform, 0f);
                Text(evolveText, 16f, Ink, TextAlignmentOptions.Center, 0f);
                evolveText.characterSpacing = 0f;
                evolveText.rectTransform.offsetMin = new Vector2(0f, 5f);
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
            BuildActionButton(upgrade, PaperUISkin.ButtonKind.Main, "UPGRADE");
            BuildActionButton(repair, PaperUISkin.ButtonKind.Normal, "REPAIR");

            BuildPadActions(so, content, actions, evolve, repair);

            // ESC tag on the frame's top-right edge.
            RectTransform closeRect = (RectTransform)close.transform;
            closeRect.anchorMin = Vector2.one;
            closeRect.anchorMax = Vector2.one;
            closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.anchoredPosition = new Vector2(-16f, 2f);
            closeRect.sizeDelta = new Vector2(58f, 34f);
            PaperUISkin.SkinButton(close, PaperUISkin.ButtonKind.Normal, 0.8f);
            Transform keyLabel = close.transform.Find("KeyLabel");
            if (keyLabel != null)
            {
                Stretch((RectTransform)keyLabel, 0f);
                Paint(keyLabel, Color.clear);
                TextMeshProUGUI escText = keyLabel.GetComponentInChildren<TextMeshProUGUI>(true);
                Stretch(escText.rectTransform, 0f);
                escText.rectTransform.offsetMin = new Vector2(0f, 4f);
                Text(escText, 14f, Ink, TextAlignmentOptions.Center, 0f);
                escText.text = "ESC";
            }
            closeRect.SetAsLastSibling();

            PaperUISkin.ApplyFont(panel);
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
        Height(hp, 44f);

        TextMeshProUGUI label = hp.GetComponentsInChildren<TextMeshProUGUI>(true).FirstOrDefault(t => t != value);
        if (label != null)
        {
            label.gameObject.name = "HpLabel";
            Corner(label.rectTransform, new Vector2(0f, 1f), new Vector2(120f, 20f));
            Text(label, 19f, Ink, TextAlignmentOptions.MidlineLeft, 24f);
            label.text = "HP";
        }

        if (value != null)
        {
            Corner(value.rectTransform, new Vector2(1f, 1f), new Vector2(260f, 24f));
            Text(value, 19f, Ink, TextAlignmentOptions.MidlineRight, 24f);
        }

        Transform track = hp.Find("HpFrame");
        if (track != null)
        {
            BottomBar((RectTransform)track);
            PaperUISkin.Draw(track, "Chamfer_White", Image.Type.Sliced, PaperUISkin.DarkBrown, 6f);
        }

        if (fill != null)
        {
            BottomBar(fill.rectTransform);
            fill.sprite = PaperUISkin.Load("Bar_Fill");
            fill.color = PaperUISkin.HpRed;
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
            Height(row, 26f);
            HorizontalLayoutGroup rowLayout = row.GetComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = 8f;
            rowLayout.childAlignment = TextAnchor.MiddleLeft;
            rowLayout.childControlWidth = true;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandHeight = false;

            TextMeshProUGUI label = row.Find("Label").GetComponent<TextMeshProUGUI>();
            Text(label, 19f, Ink, TextAlignmentOptions.MidlineLeft, 26f);
            Layout(label.transform).flexibleWidth = 1f;
            Height(label.transform, 26f);

            TextMeshProUGUI value = row.Find("ValueText").GetComponent<TextMeshProUGUI>();
            Text(value, 19f, Ink, TextAlignmentOptions.MidlineRight, 26f);
            Layout(value.transform).preferredWidth = 170f; // "0.8/s → 0.9/s"
            Height(value.transform, 26f);
        }
    }

    // [E] UPGRADE (+30 HP)   over a darker cost well: [wood] 10  [scrap] 5
    private static void BuildActionButton(Button button, PaperUISkin.ButtonKind kind, string label)
    {
        RectTransform rect = (RectTransform)button.transform;
        RemoveLayoutElement(rect);
        PaperUISkin.SkinButton(button, kind, 1f);
        Layout(rect).flexibleWidth = 1f;

        VerticalLayoutGroup layout = button.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(12, 10, 10, 14);
        layout.spacing = 6f;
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
            PaperUISkin.Draw(key, "Chamfer_White", Image.Type.Sliced, PaperUISkin.DarkBrown, 5f);
            Text(key.GetComponentInChildren<TextMeshProUGUI>(true), 15f, PaperUISkin.Gold, TextAlignmentOptions.Center, 0f);
        }

        TextMeshProUGUI labelText = row.Find("Text (TMP)").GetComponent<TextMeshProUGUI>();
        Text(labelText, 18f, Ink, TextAlignmentOptions.MidlineLeft, 24f);
        Height(labelText.transform, 24f);
        labelText.text = label; // Upgrade's label is rewritten at runtime (INSTALL/UPGRADE)

        Transform amount = row.Find("RepairAmountText");
        if (amount != null)
        {
            Text(amount.GetComponent<TextMeshProUGUI>(), 14f, Ink, TextAlignmentOptions.MidlineLeft, 24f);
            Height(amount, 24f);
        }

        Transform costRoot = button.transform.Find("CostRoot");
        Height(costRoot, 28f);
        Paint(costRoot, Color.clear);
        HorizontalLayoutGroup costLayout = costRoot.GetComponent<HorizontalLayoutGroup>();
        costLayout.padding = new RectOffset(2, 0, 0, 0);
        costLayout.spacing = 8f;
        costLayout.childAlignment = TextAnchor.MiddleLeft;
        SetControl(costLayout, true, true);
        CostEntry(costRoot.Find("WoodCost"), "WoodIcon", "WoodCountText", WoodIcon);
        CostEntry(costRoot.Find("ScrapCost"), "ScrapIcon", "ScrapCountText", ScrapIcon);
    }

    private static void CostEntry(Transform entry, string iconName, string countName, string iconPath)
    {
        Height(entry, 26f);
        HorizontalLayoutGroup layout = entry.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = 6f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true;
        layout.childForceExpandWidth = false;
        layout.childControlHeight = true;
        layout.childForceExpandHeight = false;
        FixedSize(entry.Find(iconName), 26f, 26f);
        Image icon = Paint(entry.Find(iconName), IconTint);
        icon.sprite = AssetDatabase.LoadAllAssetsAtPath(iconPath).OfType<Sprite>().First();
        icon.preserveAspect = true;
        TextMeshProUGUI count = entry.Find(countName).GetComponent<TextMeshProUGUI>();
        Text(count, 18f, Ink, TextAlignmentOptions.MidlineLeft, 26f);
        Layout(count.transform).preferredWidth = 36f;
        Height(count.transform, 26f);
    }

    // Placed towers only: [G] MOVE | [X] REMOVE with the refund. Copies of the finished buttons, rebuilt every run.
    private static void BuildPadActions(SerializedObject so, RectTransform content, RectTransform actions, Button evolve, Button repair)
    {
        Transform old = content.Find("PadActions");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        RectTransform row = (RectTransform)Child(content, "PadActions");
        row.gameObject.layer = content.gameObject.layer;
        row.SetSiblingIndex(actions.GetSiblingIndex() + 1);
        HorizontalLayoutGroup layout = Get<HorizontalLayoutGroup>(row);
        layout.spacing = 12f;
        SetControl(layout, true, true);

        Button move = Clone(evolve, row, "MoveButton");
        Layout(move.transform).preferredWidth = 0f;
        Layout(move.transform).flexibleWidth = 1f;
        move.interactable = true;
        TextMeshProUGUI moveText = move.GetComponentInChildren<TextMeshProUGUI>(true);
        moveText.text = "G  ·  MOVE";
        moveText.fontSize = 18f;

        Button remove = Clone(repair, row, "RemoveButton");
        Layout(remove.transform).preferredWidth = 0f;
        remove.interactable = true;
        SetText(remove.transform, "ActionRow/KeyLabel", "X");
        SetText(remove.transform, "ActionRow/Text (TMP)", "REMOVE");
        Transform amount = remove.transform.Find("ActionRow/RepairAmountText");
        if (amount != null) Object.DestroyImmediate(amount.gameObject);
        Transform refund = remove.transform.Find("CostRoot");

        so.FindProperty("padActionsRoot").objectReferenceValue = row.gameObject;
        so.FindProperty("moveButton").objectReferenceValue = move;
        so.FindProperty("removeButton").objectReferenceValue = remove;
        so.FindProperty("removeRefundRoot").objectReferenceValue = refund.gameObject;
        so.FindProperty("removeWoodText").objectReferenceValue = refund.Find("WoodCost/WoodCountText").GetComponent<TextMeshProUGUI>();
        so.FindProperty("removeScrapText").objectReferenceValue = refund.Find("ScrapCost/ScrapCountText").GetComponent<TextMeshProUGUI>();
    }

    public static Button Clone(SerializedObject panel, string field, Transform parent, string name) =>
        Clone((Button)panel.FindProperty(field).objectReferenceValue, parent, name);

    private static Button Clone(Button source, Transform parent, string name)
    {
        Button copy = Object.Instantiate(source, parent, false);
        copy.name = name;
        copy.gameObject.SetActive(true);
        return copy;
    }

    public static void SetText(Transform root, string path, string value) =>
        root.Find(path).GetComponentInChildren<TextMeshProUGUI>(true).text = value;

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

    private static void Text(TextMeshProUGUI text, float size, Color color, TextAlignmentOptions alignment, float height)
    {
        text.fontSize = size;
        text.enableAutoSizing = false;
        text.fontStyle = FontStyles.Normal; // Fredoka SemiBold is bold enough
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

    public static void Stretch(RectTransform rect, float inset)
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
