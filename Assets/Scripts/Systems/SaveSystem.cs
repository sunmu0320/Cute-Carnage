using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>Single-slot autosave. GameManager writes the DayCheckpoint here at the start of every Day;
/// MainMenu's Continue sets LoadOnNextStart so GameManager.Start() restores it instead of starting fresh.
/// Fences/Towers/ResourceNodes are keyed by PersistentId - changing those IDs orphans saved entries.</summary>
public static class SaveSystem
{
    public const int Version = 1;

    /// <summary>Set by MainMenu before loading the game scene; consumed once by GameManager.Start().</summary>
    public static bool LoadOnNextStart;

    private static string FilePath => Path.Combine(Application.persistentDataPath, "save.json");

    public static bool HasSave => TryRead(out _);

    public static void Delete()
    {
        if (File.Exists(FilePath)) File.Delete(FilePath);
    }

    public static void Write(SaveData data) => WriteFile(FilePath, data);

    private static void WriteFile(string path, SaveData data)
    {
        data.version = Version;
        // Write-then-replace so a crash mid-write never leaves a truncated save.
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
        if (File.Exists(path)) File.Replace(tmp, path, null); // no .bak: nothing ever reads it
        else File.Move(tmp, path);
    }

    public static bool TryRead(out SaveData data) => TryReadFile(FilePath, out data);

    private static bool TryReadFile(string path, out SaveData data)
    {
        data = null;
        if (!File.Exists(path)) return false;
        try
        {
            data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[SaveSystem] Unreadable save ignored: {e.Message}");
            return false;
        }

        // Legacy Gym snapshots have no base or build slots. Never load one into Day.
        return data != null && data.version == Version && data.day >= 1 &&
            (data.baseCoreHp > 0 || data.fences?.Count > 0 || data.towers?.Count > 0);
    }
}

[Serializable]
public class SaveData
{
    public int version;
    public int day;
    public float baseCoreHp;
    public int wood, scrap, food;
    public float playerHp, playerHunger;
    public bool hasPlayerPose;
    public Vector3 playerPosition;
    public float playerYaw;
    public int baseLevel; // 0 = save from before base levels = level 1
    public List<FenceSave> fences = new List<FenceSave>();
    public List<TowerSave> towers = new List<TowerSave>();
    public List<NodeSave> depletedNodes = new List<NodeSave>();
    // Optional in earlier version 1 saves. Missing entries mean full durability.
    public List<PartialNodeSave> partialNodes = new List<PartialNodeSave>();
}

[Serializable] public class FenceSave
{
    public string id;
    public bool hasFence;
    public int tier;
    public float hp;
    public bool placed; // false = old save: a fixed slot, see TowerSave.placed
    public Vector3 position;
    public float yaw;
}
[Serializable] public class TowerSave
{
    public string id;
    public bool hasTower;
    public int tier; // 0 = old save = T1
    public float hp;
    public bool placed; // false = old save: a fixed slot, its position comes from TowerPadRegistry.TryGetLegacyPose
    public Vector3 position;
    public float yaw;
}
[Serializable] public class NodeSave { public string id; public int respawnDay; }
[Serializable] public class PartialNodeSave { public string id; public int remaining; }
