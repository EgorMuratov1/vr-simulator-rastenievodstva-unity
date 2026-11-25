using System.Collections.Generic;
using UnityEngine;

/// <summary>Восемь подхарактеристик растения (см. ДИЗАЙН-ДОКУМЕНТ.md, раздел 4).</summary>
public enum StatKind { SizeFlat, SizePct, TasteFlat, TastePct, Sort, QualityFlat, QualityPct, Mutation }

public sealed class StatRoll
{
    public StatKind Kind;
    public int Value;
    public int Procs;
}

/// <summary>Результат сбора: сколько плодов и сколько стоит один плод.</summary>
public readonly struct HarvestYield
{
    public readonly int Fruits;
    public readonly int PricePerFruit;

    public HarvestYield(int fruits, int pricePerFruit)
    {
        Fruits = fruits;
        PricePerFruit = pricePerFruit;
    }

    public int Total => Fruits * PricePerFruit;
}

/// <summary>Статы растения: стартовые роллы, роллы на рубежах, цена и число плодов.</summary>
public sealed class PlantStats
{
    static readonly StatKind[] AllKinds = (StatKind[])System.Enum.GetValues(typeof(StatKind));

    static readonly int[][] FlatRanges =
    {
        new[] { 1, 3 }, new[] { 2, 6 }, new[] { 5, 12 }, new[] { 10, 30 }, new[] { 25, 70 },
    };
    static readonly int[][] PctRanges =
    {
        new[] { 5, 15 }, new[] { 5, 20 }, new[] { 10, 25 }, new[] { 10, 30 }, new[] { 15, 40 },
    };
    static readonly int[][] SortRanges =
    {
        new[] { 1, 2 }, new[] { 2, 4 }, new[] { 4, 8 }, new[] { 8, 15 }, new[] { 20, 40 },
    };
    static readonly int[][] MutationRanges =
    {
        new[] { 10, 30 }, new[] { 15, 40 }, new[] { 20, 60 }, new[] { 30, 100 }, new[] { 50, 150 },
    };

    public readonly List<StatRoll> Rolls = new List<StatRoll>();
    public int MaxStats { get; private set; }
    public bool StartedWith4 { get; private set; }
    public IReadOnlyList<StatKind> Pool => _pool;

    readonly List<StatKind> _pool = new List<StatKind>();

    public static PlantStats Create(int tier)
    {
        var stats = new PlantStats();
        stats.MaxStats = tier >= 4 ? 4 : 3;
        stats.StartedWith4 = tier >= 4 && UnityEngine.Random.value < 0.35f;

        stats._pool.AddRange(AllKinds);
        for (int i = stats._pool.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (stats._pool[i], stats._pool[j]) = (stats._pool[j], stats._pool[i]);
        }

        int start = stats.StartedWith4 ? 4 : 3;
        for (int i = 0; i < start; i++) stats.OpenStat(tier);
        return stats;
    }

    public void Restore(bool startedWith4, int maxStats, List<StatRoll> rolls, List<StatKind> pool)
    {
        StartedWith4 = startedWith4;
        MaxStats = maxStats;
        Rolls.Clear();
        Rolls.AddRange(rolls);
        _pool.Clear();
        _pool.AddRange(pool);
    }

    /// <summary>Роллы на рубеже: открыть новый стат, если есть место, иначе усилить случайный открытый.</summary>
    public string RollMilestone(int tier)
    {
        if (Rolls.Count < MaxStats && _pool.Count > 0)
        {
            return "открыт стат: " + Name(OpenStat(tier));
        }

        var roll = Rolls[UnityEngine.Random.Range(0, Rolls.Count)];
        int add = RollValue(roll.Kind, tier);
        roll.Value += add;
        roll.Procs++;
        return Name(roll.Kind) + " " + ValueText(roll.Kind, add);
    }

    public float FlatSum
    {
        get
        {
            float sum = 0f;
            foreach (var roll in Rolls)
            {
                if (!IsPercent(roll.Kind)) sum += roll.Value;
            }
            return sum;
        }
    }

    public float PercentSum
    {
        get
        {
            float sum = 0f;
            foreach (var roll in Rolls)
            {
                if (IsPercent(roll.Kind) && roll.Kind != StatKind.Mutation) sum += roll.Value / 100f;
            }
            return sum;
        }
    }

    public float MutationSum
    {
        get
        {
            float sum = 0f;
            foreach (var roll in Rolls)
            {
                if (roll.Kind == StatKind.Mutation) sum += roll.Value / 100f;
            }
            return sum;
        }
    }

    public int SortProcs
    {
        get
        {
            foreach (var roll in Rolls)
            {
                if (roll.Kind == StatKind.Sort) return roll.Procs;
            }
            return 0;
        }
    }

    public int FruitCount(CropInfo crop)
    {
        int procs = SortProcs;
        if (crop.Name == "Помидор") return Mathf.Clamp(crop.FruitBase + procs, 4, 6);
        if (crop.Tier <= 3) return crop.FruitBase + procs;
        if (crop.Tier == 4) return procs >= 3 ? 4 : procs >= 1 ? 3 : 2;
        return procs >= 3 ? 3 : procs >= 1 ? 2 : 1;
    }

    public int PricePerFruit(CropInfo crop, int level)
    {
        float price = (crop.BasePrice + FlatSum) * (1f + PercentSum) * (1f + MutationSum)
                    * LevelMultiplier(level, StartedWith4);
        return Mathf.RoundToInt(price);
    }

    public string Describe()
    {
        var lines = new List<string>();
        foreach (var roll in Rolls)
        {
            string line = Name(roll.Kind) + " " + ValueText(roll.Kind, roll.Value);
            if (roll.Procs > 0) line += " (прок " + roll.Procs + ")";
            lines.Add(line);
        }
        return string.Join("\n", lines);
    }

    public static float LevelMultiplier(int level, bool startedWith4)
    {
        if (level >= 20) return startedWith4 ? 1.2f : 1.0f;
        if (level >= 16) return 0.75f;
        if (level >= 12) return 0.5f;
        if (level >= 8) return 0.3f;
        if (level >= 4) return 0.15f;
        return 0.05f;
    }

    public static bool IsPercent(StatKind kind)
    {
        return kind == StatKind.SizePct || kind == StatKind.TastePct
            || kind == StatKind.QualityPct || kind == StatKind.Mutation;
    }

    public static string Name(StatKind kind)
    {
        switch (kind)
        {
            case StatKind.SizeFlat:
            case StatKind.SizePct: return "Размер";
            case StatKind.TasteFlat:
            case StatKind.TastePct: return "Вкус";
            case StatKind.Sort: return "Сорт";
            case StatKind.QualityFlat:
            case StatKind.QualityPct: return "Качество";
            default: return "Мутация";
        }
    }

    public static string ValueText(StatKind kind, int value)
    {
        return "+" + value + (IsPercent(kind) ? "%" : "");
    }

    StatKind OpenStat(int tier)
    {
        var kind = _pool[0];
        _pool.RemoveAt(0);
        Rolls.Add(new StatRoll { Kind = kind, Value = RollValue(kind, tier) });
        return kind;
    }

    static int RollValue(StatKind kind, int tier)
    {
        var range = RangeFor(kind, tier);
        return UnityEngine.Random.Range(range[0], range[1] + 1);
    }

    static int[] RangeFor(StatKind kind, int tier)
    {
        int i = Mathf.Clamp(tier, 1, 5) - 1;
        switch (kind)
        {
            case StatKind.SizeFlat:
            case StatKind.TasteFlat:
            case StatKind.QualityFlat: return FlatRanges[i];
            case StatKind.Sort: return SortRanges[i];
            case StatKind.Mutation: return MutationRanges[i];
            default: return PctRanges[i];
        }
    }
}
