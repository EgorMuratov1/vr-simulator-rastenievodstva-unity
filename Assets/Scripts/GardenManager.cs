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

    [Tooltip("Текст на информационном щите (TextMesh)")]
    public TextMesh Display;

    void Awake()
    {
        Instance = this;
        gameObject.AddComponent<GreenhouseAudio>();
        Coins = StartCoins;
        UpdateDisplay();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void RecordHarvest(int fruits)
    {
        Collected += fruits;
        UpdateDisplay();
    }

    /// <summary>Продажа урожая: монеты за плоды и счётчик плодов.</summary>
    public void Sell(int coins, int fruits)
    {
        Coins += coins;
        Sold += fruits;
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

    public void Restore(int coins, int crystals, long collected, long sold)
    {
        Coins = coins;
        Collected = collected;
        Sold = sold;
        Crystals = crystals;
        UpdateDisplay();
    }

    public void ResetHarvest()
    {
        Collected = 0;
        Sold = 0;
        UpdateDisplay();
    }

    string clockLine;

    public void SetClock(System.DateTimeOffset time, GardenSeasons.Season season, string weatherCaption)
    {
        clockLine = GardenSeasons.Label(season) + " · " + time.ToString("dd.MM HH:mm", System.Globalization.CultureInfo.InvariantCulture)
            + " МСК · " + GardenClock.Phase(time.Hour) + "\n" + weatherCaption + "\n";
        UpdateDisplay();
    }

    void UpdateDisplay()
    {
        if (Display != null)
            Display.text = clockLine + "Монеты: " + Coins + "\nКристаллы: " + Crystals + "\nСобрано: " + Collected + " · Продано: " + Sold;
    }
}
