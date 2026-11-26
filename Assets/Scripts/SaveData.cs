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
    public List<int> pickedSlots = new List<int>();
    public string crop;
    public int level;
    public float progress;
    public float water;
    public bool startedWith4;
    public int maxStats;
    public List<int> pendingCare = new List<int>();
    public int prunedParts;
    public bool hasCarrotHandCare;
    public int pulledPlants;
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
    public bool hasFertilizerAmount;
    public float fertilizerAmount;
    public float partialFeedDose;
    public int coins;
    public int harvested; // Older saves used this field for sold fruit.
    public bool hasHarvestTotals;
    public long collected;
    public long sold;
    public int crystals;
    public ShopSave shop = new ShopSave();
    public List<BedSave> beds = new List<BedSave>();

    public void MigrateHarvestTotals()
    {
        if (hasHarvestTotals) return;

        sold = Math.Max(0, harvested);
        collected = sold;
        if (shop != null)
        {
            collected += shop.fruits?.Count ?? 0;
            collected += shop.carryBasket?.Count ?? 0;
            collected += shop.scalePan?.Count ?? 0;
            collected += shop.hopper?.Count ?? 0;
            if (shop.extractorStock != null)
                foreach (var entry in shop.extractorStock)
                    if (entry != null) collected += Math.Max(0, entry.count);
        }
        hasHarvestTotals = true;
    }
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
public class HopperFruitSave : FruitSave
{
    public bool compactHopper;
    public Vector3 position;
    public Quaternion rotation;
}

[Serializable]
public class ScaleFruitSave : FruitSave
{
    public Vector3 position;
    public Quaternion rotation;
}

[Serializable]
public class CarryFruitSave : FruitSave
{
    public Vector3 position;
    public Quaternion rotation;
    public Vector3 size;
}

[Serializable]
public class ShopSave
{
    public int week = -1;
    public List<CountSave> bought = new List<CountSave>();
    public List<string> packets = new List<string>();
    public bool extractorOwned;
    public float extractorTurn;
    public float extractorCrushed;
    public List<HopperFruitSave> hopper = new List<HopperFruitSave>();
    public List<string> extractorQueue = new List<string>();
    public string extractorOutputCrop; // Older saves stored a single crop for the whole batch.
    public int extractorPacketsWaiting;
    public List<CarryFruitSave> carryBasket = new List<CarryFruitSave>();
    public List<ScaleFruitSave> scalePan = new List<ScaleFruitSave>();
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

