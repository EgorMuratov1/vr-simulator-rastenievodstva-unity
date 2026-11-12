using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public class RollSave
{
    public int kind;
    public int value;
    public int procs;
}

[Serializable]
public class PlantSave
{
    public int slot;
    public string crop;
    public int level;
    public float progress;
    public float water;
    public bool startedWith4;
    public int maxStats;
    public List<int> pendingCare = new List<int>();
    public List<RollSave> rolls = new List<RollSave>();
    public List<int> pool = new List<int>();
}

[Serializable]
public class BedSave
{
    public string name;
    public List<PlantSave> plants = new List<PlantSave>();
}

[Serializable]
public class SaveData
{
    public long savedAtTicks;
    public int coins;
    public int harvested;
    public int crystals;
    public ShopSave shop = new ShopSave();
    public List<BedSave> beds = new List<BedSave>();
}

[Serializable]
public class CountSave
{
    public string name;
    public int count;
}

[Serializable]
public class FruitSave
{
    public string crop;
    public int price;
}

[Serializable]
public class ShopSave
{
    public int week = -1;
    public List<CountSave> bought = new List<CountSave>();
    public List<string> packets = new List<string>();
    public bool extractorOwned;
    public List<FruitSave> fruits = new List<FruitSave>();
    public List<CountSave> extractorStock = new List<CountSave>();
}

/// <summary>Файлы сохранений: save_1.json … save_3.json в папке данных приложения.</summary>
public static class SaveFile
{
    public static string PathFor(int slot)
    {
        return Path.Combine(Application.persistentDataPath, "save_" + slot + ".json");
    }

    public static void Write(int slot, SaveData data)
    {
        File.WriteAllText(PathFor(slot), JsonUtility.ToJson(data, true));
    }

    public static SaveData Read(int slot)
    {
        string path = PathFor(slot);
        return File.Exists(path) ? JsonUtility.FromJson<SaveData>(File.ReadAllText(path)) : null;
    }
}
