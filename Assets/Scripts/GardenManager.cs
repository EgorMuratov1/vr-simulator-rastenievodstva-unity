using UnityEngine;

/// <summary>Кошелёк (монеты и кристаллы), счёт урожая и общий менеджер симулятора.</summary>
public class GardenManager : MonoBehaviour
{
    public static GardenManager Instance { get; private set; }

    [Tooltip("Монеты в новой игре")]
    public int StartCoins = 30;

    public int Coins { get; private set; }
    public int Crystals { get; private set; }
    public long Collected { get; private set; }
    public long Sold { get; private set; }

    void Awake()
    {
        Instance = this;
        gameObject.AddComponent<GreenhouseAudio>();
        Coins = StartCoins;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void RecordHarvest(int fruits)
    {
        Collected += fruits;
    }

    /// <summary>Продажа урожая: монеты за плоды и счётчик плодов.</summary>
    public void Sell(int coins, int fruits)
    {
        Coins += coins;
        Sold += fruits;
    }

    public bool TrySpendCoins(int amount)
    {
        if (amount > Coins) return false;

        Coins -= amount;
        return true;
    }

    public void AddCoins(int amount)
    {
        Coins += amount;
    }

    public bool TrySpendCrystals(int amount)
    {
        if (amount > Crystals) return false;

        Crystals -= amount;
        return true;
    }

    public void AddCrystals(int amount)
    {
        Crystals += amount;
    }

    public void Restore(int coins, int crystals, long collected, long sold)
    {
        Coins = coins;
        Collected = collected;
        Sold = sold;
        Crystals = crystals;
    }

    public void ResetHarvest()
    {
        Collected = 0;
        Sold = 0;
    }

}
