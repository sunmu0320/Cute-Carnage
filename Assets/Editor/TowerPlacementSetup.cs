using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static StructureActionPanelUIBuilder;

/// <summary>Builds everything free tower placement needs outside the scripts: TowerPad.prefab, the components on
/// HomeBase.prefab, and the home base window + key hints in UIRoot.prefab. Finds its own objects by name, so it can
/// be run again. Tuned values on existing components are kept.</summary>
public static class TowerPlacementSetup
{
    private const string PadPath = "Assets/Prefabs/Interactables/Defense/TowerPad.prefab";
    private const string FencePath = "Assets/Prefabs/Interactables/Defense/FenceSpot.prefab";
    private const string HomeBasePath = "Assets/Prefabs/Interactables/HomeBase.prefab";
    private const string UiRootPath = "Assets/Prefabs/UI/UIRoot.prefab";
    private const string PreviewMaterialPath = "Assets/Art/VFX/Build/BuildPreview.mat";
    private const float PadSide = 2.4f, PadSpacing = 2.5f;

    [MenuItem("Tools/Cute Carnage/Tower Placement/1 Build Pad + HomeBase")]
    public static void BuildWorld()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(HomeBasePath);
        try
        {
            Transform oldSlots = root.transform.Find("TowerSlots");
            TowerSlot pad = BuildPad(oldSlots.GetComponentInChildren<TowerSlot>(true));
            oldSlots.gameObject.SetActive(false); // kept only so old saves can look up positions by id
            Transform oldFences = root.transform.Find("FenceSlots");
            FenceSlot fence = BuildFence(oldFences.GetComponentInChildren<FenceSlot>(true));
            oldFences.gameObject.SetActive(false);

            TowerPadRegistry registry = root.GetComponent<TowerPadRegistry>();
            if (registry == null)
            {
                registry = root.AddComponent<TowerPadRegistry>();
                var values = new SerializedObject(registry);
                SerializedProperty levels = values.FindProperty("levels");
                int[,] table = { { 3, 0, 0 }, { 4, 6, 3 }, { 5, 10, 5 }, { 6, 14, 8 }, { 7, 18, 12 }, { 8, 24, 16 } };
                levels.arraySize = table.GetLength(0);
                for (int i = 0; i < levels.arraySize; i++)
                {
                    SerializedProperty level = levels.GetArrayElementAtIndex(i);
                    level.FindPropertyRelative("maxTowers").intValue = table[i, 0];
                    level.FindPropertyRelative("woodCost").intValue = table[i, 1];
                    level.FindPropertyRelative("scrapCost").intValue = table[i, 2];
                }
                values.ApplyModifiedPropertiesWithoutUndo();
            }
            var so = new SerializedObject(registry);
            so.FindProperty("padSide").floatValue = PadSide;
            so.FindProperty("minSpacing").floatValue = PadSpacing;
            so.FindProperty("padPrefab").objectReferenceValue = pad;
            so.FindProperty("legacySlots").objectReferenceValue = oldSlots;
            so.FindProperty("fencePrefab").objectReferenceValue = fence;
            so.FindProperty("legacyFences").objectReferenceValue = oldFences;
            SerializedProperty clear = so.FindProperty("keepClear");
            clear.arraySize = 1;
            clear.GetArrayElementAtIndex(0).objectReferenceValue = root.transform.Find("RespawnPoint");
            so.ApplyModifiedPropertiesWithoutUndo();

            BuildModeController build = root.GetComponent<BuildModeController>();
            if (build == null) build = root.AddComponent<BuildModeController>();
            so = new SerializedObject(build);
            so.FindProperty("previewMaterial").objectReferenceValue = LoadOrCreate(PreviewMaterialPath, "Sprites/Default", Color.white);
            so.ApplyModifiedPropertiesWithoutUndo();

            // E zone: the house collider plus a margin, on the only layer PlayerInteractor scans.
            BoxCollider house = root.transform.Find("Base").GetComponent<BoxCollider>();
            Transform zone = root.transform.Find("InteractZone");
            if (zone == null)
            {
                zone = new GameObject("InteractZone").transform;
                zone.SetParent(root.transform, false);
            }
            zone.gameObject.layer = LayerMask.NameToLayer("Interactable");
            zone.position = house.transform.TransformPoint(house.center);
            zone.rotation = house.transform.rotation;
            BoxCollider box = zone.GetComponent<BoxCollider>();
            if (box == null) box = zone.gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            Vector3 size = Vector3.Scale(house.size, house.transform.lossyScale);
            box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) + Vector3.one * 0.6f;
            if (zone.GetComponent<HomeBaseInteractable>() == null) zone.gameObject.AddComponent<HomeBaseInteractable>();

            PrefabUtility.SaveAsPrefabAsset(root, HomeBasePath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // A copy of an old slot (HP bar, anchors and tower data stay wired) with one round stand (the old slots had it twice).
    private static TowerSlot BuildPad(TowerSlot source)
    {
        GameObject pad = Object.Instantiate(source.gameObject);
        pad.name = "TowerPad";
        pad.SetActive(true);
        pad.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        GameObject stand = pad.GetComponentsInChildren<Transform>(true).First(t => t.name == "CC_Base_TowerSlot").gameObject;
        stand.transform.SetParent(pad.transform, true); // out of the old SlotMarker, which goes away
        for (int i = pad.transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = pad.transform.GetChild(i).gameObject;
            if (child != stand && child.name != "SpawnPoint" && child.name != "InteractionAnchor") Object.DestroyImmediate(child);
        }

        BoxCollider zone = pad.GetComponent<BoxCollider>();
        zone.center = Vector3.zero;
        zone.size = new Vector3(PadSide, 2f, PadSide);

        var so = new SerializedObject(pad.GetComponent<TowerSlot>());
        so.FindProperty("hasTower").boolValue = false;
        so.FindProperty("slotVisualRoot").objectReferenceValue = stand;
        so.FindProperty("slotMarker").objectReferenceValue = null;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject asset = PrefabUtility.SaveAsPrefabAsset(pad, PadPath);
        Object.DestroyImmediate(pad);
        return asset.GetComponent<TowerSlot>();
    }

    // A copy of an old fence slot without its ground marker: a placed fence is never empty.
    private static FenceSlot BuildFence(FenceSlot source)
    {
        GameObject spot = Object.Instantiate(source.gameObject);
        spot.name = "FenceSpot";
        spot.SetActive(true);
        spot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        for (int i = spot.transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = spot.transform.GetChild(i).gameObject;
            if (child.name != "SpawnPoint" && child.name != "InteractionAnchor") Object.DestroyImmediate(child);
        }
        var so = new SerializedObject(spot.GetComponent<FenceSlot>());
        so.FindProperty("slotMarker").objectReferenceValue = null;
        so.FindProperty("installedFence").objectReferenceValue = null;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject asset = PrefabUtility.SaveAsPrefabAsset(spot, FencePath);
        Object.DestroyImmediate(spot);
        return asset.GetComponent<FenceSlot>();
    }

    private static Material LoadOrCreate(string path, string shader, Color color)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(Shader.Find(shader)) { color = color };
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.1f);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    [MenuItem("Tools/Cute Carnage/Tower Placement/2 Build Home Base Window")]
    public static void BuildUi()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(UiRootPath);
        try
        {
            StructureActionPanelUI structure = root.GetComponentsInChildren<StructureActionPanelUI>(true).First();
            var source = new SerializedObject(structure);
            Transform panels = structure.transform.parent; // small centred box: the new ones need the full canvas
            Transform parent = panels.parent;

            BuildWindow(Holder(parent, "HomeBasePanel"), source);
            BuildHint(Holder(parent, "BuildHint"));
            BuildRemoveConfirm(Holder(parent, "RemoveConfirm"), source);
            // Right after the structure panel, so menus and the game over screen stay on top.
            parent.Find("HomeBasePanel").SetSiblingIndex(panels.GetSiblingIndex() + 1);
            parent.Find("BuildHint").SetSiblingIndex(panels.GetSiblingIndex() + 2);
            parent.Find("RemoveConfirm").SetSiblingIndex(panels.GetSiblingIndex() + 3);
            PrefabUtility.SaveAsPrefabAsset(root, UiRootPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // Always-active full-screen parent that carries the script; what the player sees is its child. Rebuilt every run.
    private static RectTransform Holder(Transform parent, string name)
    {
        Transform old = parent.Find(name);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        RectTransform holder = New(parent, name);
        Stretch(holder, 0f);
        return holder;
    }

    private static void BuildWindow(RectTransform holder, SerializedObject source)
    {
        RectTransform window = New(holder, "Window");
        Place(window, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-120f, 40f), new Vector2(420f, 356f));
        Image blocker = window.gameObject.AddComponent<Image>(); // clicks on the paper don't reach the world
        blocker.color = Color.clear;
        PaperUISkin.Paper(window, 1.15f, true, true);

        TextMeshProUGUI title = Label(window, "Title", "Home Base", 31f, TextAlignmentOptions.MidlineLeft);
        Top(title.rectTransform, 24f, 24f, 270f, 40f);
        RectTransform badge = New(window, "LevelBadge");
        PaperUISkin.Draw(badge, "Chamfer_White", Image.Type.Sliced, PaperUISkin.DarkBrown, 3f);
        Top(badge, 326f, 30f, 70f, 28f);
        TextMeshProUGUI level = Label(badge, "Text", "LV 1", 17f, TextAlignmentOptions.Center);
        level.color = PaperUISkin.Gold;
        Stretch(level.rectTransform, 0f);

        RectTransform card = New(window, "StatsCard");
        PaperUISkin.Draw(card, "Chamfer_White", Image.Type.Sliced, PaperUISkin.Well, 2f);
        Top(card, 24f, 78f, 372f, 80f);
        TextMeshProUGUI towers = Row(card, "Towers placed", 12f);
        TextMeshProUGUI next = Row(card, "Limit at next level", 42f);

        Button upgrade = Clone(source, "upgradeButton", window, "UpgradeButton");
        Top((RectTransform)upgrade.transform, 24f, 172f, 372f, 84f);
        SetText(upgrade.transform, "ActionRow/Text (TMP)", "UPGRADE BASE");
        Transform cost = upgrade.transform.Find("CostRoot");

        Button build = Clone(source, "evolveButton", window, "BuildButton");
        Top((RectTransform)build.transform, 24f, 270f, 372f, 58f);
        build.interactable = true;
        TextMeshProUGUI buildText = build.GetComponentInChildren<TextMeshProUGUI>(true);
        buildText.text = "B  ·  PLACE A TOWER";
        buildText.fontSize = 19f;

        Button close = Clone(source, "closeButton", window, "CloseButton");

        var so = new SerializedObject(holder.gameObject.AddComponent<HomeBasePanelUI>());
        so.FindProperty("window").objectReferenceValue = window.gameObject;
        so.FindProperty("levelText").objectReferenceValue = level;
        so.FindProperty("towersText").objectReferenceValue = towers;
        so.FindProperty("nextText").objectReferenceValue = next;
        so.FindProperty("upgradeButton").objectReferenceValue = upgrade;
        so.FindProperty("costRoot").objectReferenceValue = cost.gameObject;
        so.FindProperty("woodText").objectReferenceValue = cost.Find("WoodCost/WoodCountText").GetComponent<TextMeshProUGUI>();
        so.FindProperty("scrapText").objectReferenceValue = cost.Find("ScrapCost/ScrapCountText").GetComponent<TextMeshProUGUI>();
        so.FindProperty("buildButton").objectReferenceValue = build;
        so.FindProperty("closeButton").objectReferenceValue = close;
        so.ApplyModifiedPropertiesWithoutUndo();
        window.gameObject.SetActive(true); // Awake hides it
    }

    private static void BuildRemoveConfirm(RectTransform holder, SerializedObject source)
    {
        RectTransform window = New(holder, "Window");
        Vector2 middle = new Vector2(0.5f, 0.5f);
        Place(window, middle, middle, Vector2.zero, new Vector2(400f, 236f));
        window.gameObject.AddComponent<Image>().color = Color.clear; // clicks on the paper don't reach the world
        PaperUISkin.Paper(window, 1.1f, false, true);

        TextMeshProUGUI title = Label(window, "Title", "Really Remove?", 30f, TextAlignmentOptions.Center);
        Top(title.rectTransform, 24f, 26f, 352f, 40f);
        RectTransform card = New(window, "RefundCard");
        PaperUISkin.Draw(card, "Chamfer_White", Image.Type.Sliced, PaperUISkin.Well, 2f);
        Top(card, 24f, 78f, 352f, 56f);
        TextMeshProUGUI label = Label(card, "Label", "You get back", 19f, TextAlignmentOptions.MidlineLeft);
        Top(label.rectTransform, 14f, 14f, 150f, 28f);

        // The refund icons and numbers come from the structure panel's Remove button.
        Button remove = Clone(source, "removeButton", window, "RemoveButton");
        RectTransform cost = (RectTransform)remove.transform.Find("CostRoot");
        cost.gameObject.SetActive(true);
        cost.SetParent(card, false);
        Top(cost, 170f, 13f, 170f, 30f);
        Object.DestroyImmediate(remove.gameObject);
        remove = PlainButton(window, "RemoveButton", 24f, "X  ·  REMOVE", source);
        remove.GetComponentInChildren<TextMeshProUGUI>(true).color = PaperUISkin.LossRed;
        Button keep = PlainButton(window, "KeepButton", 206f, "ESC  ·  KEEP", source);

        var so = new SerializedObject(holder.gameObject.AddComponent<RemoveConfirmUI>());
        so.FindProperty("window").objectReferenceValue = window.gameObject;
        so.FindProperty("woodText").objectReferenceValue = cost.Find("WoodCost/WoodCountText").GetComponent<TextMeshProUGUI>();
        so.FindProperty("scrapText").objectReferenceValue = cost.Find("ScrapCost/ScrapCountText").GetComponent<TextMeshProUGUI>();
        so.FindProperty("removeButton").objectReferenceValue = remove;
        so.FindProperty("keepButton").objectReferenceValue = keep;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // One-line button (a copy of Move) at the bottom of the confirm window.
    private static Button PlainButton(RectTransform window, string name, float x, string text, SerializedObject source)
    {
        Button button = Clone(source, "moveButton", window, name);
        Top((RectTransform)button.transform, x, 150f, 170f, 54f);
        button.GetComponentInChildren<TextMeshProUGUI>(true).text = text;
        return button;
    }

    private static void BuildHint(RectTransform holder)
    {
        RectTransform strip = New(holder, "Strip");
        Place(strip, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(760f, 88f));
        PaperUISkin.Paper(strip, 1f, false, false);
        TextMeshProUGUI keys = Label(strip, "Keys", "", 22f, TextAlignmentOptions.Center);
        Top(keys.rectTransform, 20f, 12f, 720f, 32f);
        TextMeshProUGUI reason = Label(strip, "Reason", "", 21f, TextAlignmentOptions.Center);
        reason.color = new Color32(0xA3, 0x36, 0x2A, 0xFF);
        Top(reason.rectTransform, 20f, 46f, 720f, 30f);

        var so = new SerializedObject(holder.gameObject.AddComponent<BuildHintUI>());
        so.FindProperty("root").objectReferenceValue = strip.gameObject;
        so.FindProperty("keysText").objectReferenceValue = keys;
        so.FindProperty("reasonText").objectReferenceValue = reason;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static TextMeshProUGUI Row(RectTransform card, string label, float y)
    {
        TextMeshProUGUI name = Label(card, label, label, 19f, TextAlignmentOptions.MidlineLeft);
        Top(name.rectTransform, 14f, y, 230f, 26f);
        TextMeshProUGUI value = Label(card, label + " Value", "", 19f, TextAlignmentOptions.MidlineRight);
        Top(value.rectTransform, 248f, y, 110f, 26f);
        return value;
    }

    private static TextMeshProUGUI Label(RectTransform parent, string name, string text, float size, TextAlignmentOptions alignment)
    {
        TextMeshProUGUI label = New(parent, name).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = PaperUISkin.Font;
        label.fontSize = size;
        label.color = PaperUISkin.Ink;
        label.alignment = alignment;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        label.text = text;
        return label;
    }

    private static RectTransform New(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Top(RectTransform rect, float x, float y, float width, float height) =>
        Place(rect, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(width, height));
}
