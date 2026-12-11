using UnityEngine;

/// <summary>Действие ухода: полив, подкормка, обрезка, опрыскивание.</summary>
public enum CareAction { Water, Feed, Prune, Spray, Thin, Weed, Tie }

/// <summary>Тип грядки. Культура растёт только на подходящем типе.</summary>
public enum BedType { Open, Greenhouse, Bush, Tropical }

public sealed class CropInfo
{
    public readonly string Name;
    public readonly int Tier;
    public readonly BedType Bed;
    public readonly int BasePrice;
    public readonly int FruitBase;

    public CropInfo(string name, int tier, BedType bed, int basePrice, int fruitBase)
    {
        Name = name;
        Tier = tier;
        Bed = bed;
        BasePrice = basePrice;
        FruitBase = fruitBase;
    }

    public string GourdAsset => Name == "Арбуз" ? "Watermelon" : Name == "Дыня" ? "Melon" : null;
    public bool PulledByTops => Name == "Морковь" || Name == "Редис";
    public float SecondsPerLevel => CropCatalog.SecondsPerLevel(Tier);
}

/// <summary>Каталог 22 культур (см. ДИЗАЙН-ДОКУМЕНТ.md, раздел 7).</summary>
public static class CropCatalog
{
    static readonly float[] SecondsPerTier = { 5f, 5f, 8f, 11f, 15f, 20f };

    public static readonly CropInfo[] All =
    {
        new CropInfo("Редис", 1, BedType.Open, 10, 4),
        new CropInfo("Морковь", 1, BedType.Open, 10, 4),
        new CropInfo("Картофель", 1, BedType.Open, 11, 4),
        new CropInfo("Свёкла", 1, BedType.Open, 12, 4),
        new CropInfo("Репчатый лук", 1, BedType.Open, 10, 4),

        new CropInfo("Помидор", 2, BedType.Greenhouse, 25, 4),
        new CropInfo("Огурец", 2, BedType.Greenhouse, 24, 5),
        new CropInfo("Кабачок", 2, BedType.Open, 26, 5),
        new CropInfo("Баклажан", 2, BedType.Greenhouse, 28, 5),
        new CropInfo("Капуста белокочанная", 2, BedType.Open, 25, 5),

        new CropInfo("Клубника", 3, BedType.Bush, 60, 4),
        new CropInfo("Болгарский перец", 3, BedType.Greenhouse, 58, 4),
        new CropInfo("Малина", 3, BedType.Bush, 62, 4),
        new CropInfo("Голубика", 3, BedType.Bush, 65, 4),
        new CropInfo("Виноград", 3, BedType.Bush, 70, 4),

        new CropInfo("Ананас", 4, BedType.Tropical, 150, 2),
        new CropInfo("Питахайя", 4, BedType.Tropical, 165, 2),
        new CropInfo("Манго", 4, BedType.Tropical, 155, 2),
        new CropInfo("Гранат", 4, BedType.Tropical, 160, 2),
        new CropInfo("Инжир", 4, BedType.Tropical, 150, 2),

        new CropInfo("Арбуз", 5, BedType.Tropical, 400, 1),
        new CropInfo("Дыня", 5, BedType.Tropical, 420, 1),
    };

    // Пары ухода на рубежах 4/8/12/16/20. Базовый цикл ухода.
    static readonly CareAction[][] Cycle =
    {
        new[] { CareAction.Water, CareAction.Feed },
        new[] { CareAction.Water, CareAction.Prune },
        new[] { CareAction.Feed, CareAction.Spray },
        new[] { CareAction.Prune, CareAction.Spray },
        new[] { CareAction.Water, CareAction.Feed },
    };

    static readonly CareAction[][] RaspberryCycle =
    {
        Cycle[0],
        new[] { CareAction.Water, CareAction.Spray },
        Cycle[2],
        new[] { CareAction.Tie, CareAction.Spray },
        Cycle[4],
    };

    static readonly CareAction[][] RadishCycle =
    {
        Cycle[0],
        new[] { CareAction.Thin, CareAction.Water },
        Cycle[2],
        new[] { CareAction.Water, CareAction.Spray },
        Cycle[4],
    };

    static readonly CareAction[][] CarrotCycle =
    {
        new[] { CareAction.Water, CareAction.Feed },
        new[] { CareAction.Thin, CareAction.Water },
        new[] { CareAction.Weed, CareAction.Feed },
        new[] { CareAction.Water },
        new[] { CareAction.Water, CareAction.Feed },
    };

    public static CropInfo Find(string name)
    {
        foreach (var crop in All)
        {
            if (crop.Name == name) return crop;
        }
        return null;
    }

    public static float SecondsPerLevel(int tier)
    {
        return SecondsPerTier[Mathf.Clamp(tier, 1, 5)];
    }

    public static string CareName(CareAction action)
    {
        switch (action)
        {
            case CareAction.Water: return "полив";
            case CareAction.Feed: return "подкормка";
            case CareAction.Prune: return "обрезка";
            case CareAction.Tie: return "подвязка";
            case CareAction.Thin: return "прореживание";
            case CareAction.Weed: return "прополка";
            default: return "опрыскивание";
        }
    }

    /// <summary>Действия ухода для рубежа с индексом 0..4 (уровни 4, 8, 12, 16, 20).</summary>
    public static CareAction[] CareForMilestone(int index, CropInfo crop = null)
    {
        index = Mathf.Clamp(index, 0, Cycle.Length - 1);
        switch (crop?.Name)
        {
            case "Малина": return RaspberryCycle[index];
            case "Редис": return RadishCycle[index];
            case "Морковь": return CarrotCycle[index];
            default: return Cycle[index];
        }
    }
}
