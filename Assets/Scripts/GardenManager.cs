using UnityEngine;

/// <summary>Кошелёк (монеты и кристаллы), счёт урожая и общий менеджер симулятора.</summary>
public class GardenManager : MonoBehaviour
{
    public static GardenManager Instance { get; private set; }

    [Tooltip("Монеты в новой игре")]
    public int StartCoins = 30;

    public int Coins { get; private set; }
    public int Crystals { get; private set; }
    public int Harvested { get; private set; }

    [Tooltip("Текст на информационном щите (TextMesh)")]
    public TextMesh Display;

    void Awake()
    {
        Instance = this;
        Coins = StartCoins;
        UpdateDisplay();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Продажа урожая: монеты за плоды и счётчик плодов.</summary>
    public void Sell(int coins, int fruits)
    {
        Coins += coins;
        Harvested += fruits;
        UpdateDisplay();
    }

    public bool TrySpendCoins(int amount)
    {
        if (amount > Coins) return false;

        Coins -= amount;
        UpdateDisplay();
        return true;
    }

    public void AddCoins(int amount)
    {
        Coins += amount;
        UpdateDisplay();
    }

    public bool TrySpendCrystals(int amount)
    {
        if (amount > Crystals) return false;

        Crystals -= amount;
        UpdateDisplay();
        return true;
    }

    public void AddCrystals(int amount)
    {
        Crystals += amount;
        UpdateDisplay();
    }

    public void Restore(int coins, int harvested, int crystals)
    {
        Coins = coins;
        Harvested = harvested;
        Crystals = crystals;
        UpdateDisplay();
    }

    public void ResetHarvest()
    {
        Harvested = 0;
        UpdateDisplay();
    }

    void UpdateDisplay()
    {
        if (Display != null)
            Display.text = "Монеты: " + Coins + "\nКристаллы: " + Crystals + "\nУрожай: " + Harvested;
    }
}
