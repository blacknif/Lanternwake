// Lanternwake - SaveSlots
// The 3 world-save files on this PC (Application.persistentDataPath/Saves/slot1-3.json): read, write, delete.
// Writing goes to a temporary file first and then swaps it in, keeping the previous save as .bak, so a crash or
// power cut mid-write can never leave a half-written save.
using System;
using System.IO;
using UnityEngine;

public static class SaveSlots
{
    public const int Count = 3;

    public static string Folder => Path.Combine(Application.persistentDataPath, "Saves");
    public static string PathOf(int slot) => Path.Combine(Folder, $"slot{slot + 1}.json");

    public static bool Valid(int slot) => slot >= 0 && slot < Count;
    public static bool Exists(int slot) => Valid(slot) && File.Exists(PathOf(slot));

    /// <summary>The save in this slot, or null if it's empty or unreadable (the reason goes to the Console).</summary>
    public static WorldSaveData Load(int slot)
    {
        if (!Exists(slot)) return null;
        try
        {
            var data = JsonUtility.FromJson<WorldSaveData>(File.ReadAllText(PathOf(slot)));
            if (data == null) throw new Exception("empty file");
            if (data.format > WorldSaveData.CurrentFormat)
                Debug.LogWarning($"[SaveSlots] Slot {slot + 1} was saved by a newer version of the game; loading what we can.");
            return data;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[SaveSlots] Couldn't read slot {slot + 1} ({PathOf(slot)}): {e.Message}");
            return null;
        }
    }

    /// <summary>Writes the save. False (and the old file untouched) if it couldn't be written.</summary>
    public static bool Write(int slot, WorldSaveData data)
    {
        if (!Valid(slot) || data == null) return false;
        try
        {
            Directory.CreateDirectory(Folder);
            data.format = WorldSaveData.CurrentFormat;
            data.savedAtUtc = DateTime.UtcNow.ToString("o");
            string path = PathOf(slot), temp = path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(data, true));
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
            else File.Move(temp, path);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[SaveSlots] Couldn't write slot {slot + 1}: {e.Message}");
            return false;
        }
    }

    public static void Delete(int slot)
    {
        if (!Valid(slot)) return;
        foreach (string path in new[] { PathOf(slot), PathOf(slot) + ".bak", PathOf(slot) + ".tmp" })
            if (File.Exists(path)) File.Delete(path);
    }
}
