using System;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class GardenClock : MonoBehaviour
{
    static readonly TimeSpan MoscowOffset = TimeSpan.FromHours(3);
    public static DateTimeOffset Now => InMoscow(DateTimeOffset.UtcNow);
    public static DateTimeOffset InMoscow(DateTimeOffset instant) => instant.ToOffset(MoscowOffset);

    [SerializeField] Light sun;
    [SerializeField] Light greenhouseLamp;
    [SerializeField] GardenSeasons seasons;

    GardenManager manager;
    MoscowWeather weather;
    Material originalSky, sky;
    float nextCheck;
    long displayedMinute = -1;
    int? selectedHour;
    GardenSeasons.Season? selectedSeason;
    GardenWeather? selectedWeather;
    GardenPrecipitation precipitation;

    internal bool FollowRealTime => !selectedHour.HasValue;
    internal int Hour => selectedHour ?? Now.Hour;
    internal GardenSeasons.Season Season { get; private set; }
    internal GardenWeather Weather { get; private set; }

    internal void SetHour(int hour)
    {
        hour = Mathf.Clamp(hour, 0, 23);
        if (selectedHour == hour) return;
        selectedHour = hour;
        Refresh(true);
    }

    internal void SetFollowRealTime(bool follow)
    {
        if (follow == FollowRealTime) return;
        selectedHour = follow ? (int?)null : Now.Hour;
        Refresh(true);
    }

    internal void NextSeason()
    {
        selectedSeason = (GardenSeasons.Season)(((int)Season + 1) % 4);
        Refresh(true);
    }

    internal void NextWeather()
    {
        selectedWeather = (GardenWeather)(((int)Weather + 1) % 3);
        Refresh(true);
    }

    internal void RestoreMoscow()
    {
        selectedHour = null;
        selectedSeason = null;
        selectedWeather = null;
        Refresh(true);
    }

    public static string Phase(int hour)
    {
        if (hour < 6 || hour >= 22) return "Ночь";
        if (hour < 10) return "Утро";
        if (hour < 18) return "День";
        return "Вечер";
    }

    void Start()
    {
        manager = GetComponent<GardenManager>();
        weather = new MoscowWeather(Now);
        originalSky = RenderSettings.skybox;
        if (originalSky != null && originalSky.HasProperty("_Exposure"))
        {
            sky = new Material(originalSky);
            RenderSettings.skybox = sky;
        }
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        precipitation = gameObject.AddComponent<GardenPrecipitation>();
        precipitation.SetCenter(greenhouseLamp.transform.parent.position);
        Refresh(true);
        gameObject.AddComponent<EnvironmentDebugMenu>();
    }

    void Update()
    {
        if (Time.unscaledTime >= nextCheck) Refresh();
    }

    void OnApplicationPause(bool paused)
    {
        if (!paused && manager != null) Refresh();
    }

    void Refresh(bool force = false)
    {
        nextCheck = Time.unscaledTime + 1f;
        DateTimeOffset now = Now;
        long minute = now.Ticks / TimeSpan.TicksPerMinute;
        bool weatherChanged = weather.Tick(now);
        DateTimeOffset shown = selectedHour.HasValue
            ? new DateTimeOffset(now.Year, now.Month, now.Day, selectedHour.Value, 0, 0, now.Offset) : now;
        if (force || minute != displayedMinute || weatherChanged)
        {
            displayedMinute = minute;
            Season = selectedSeason ?? weather.SeasonAt(now);
            Weather = selectedWeather ?? weather.WeatherAt(now);
            seasons.Apply(Season);
            precipitation.Apply(Weather);
            manager.SetClock(shown, Season, selectedWeather.HasValue
                ? GardenPrecipitation.Label(Weather) + " · вручную" : weather.CaptionAt(now));
        }
        ApplyLighting((float)shown.TimeOfDay.TotalHours);
    }

    void ApplyLighting(float hour)
    {
        // A continuous 24-hour arc. A little light remains before and after sunset.
        float angle = (hour - 13f) * Mathf.PI / 12f;
        float elevation = 52f * Mathf.Cos(angle) + 3f;
        float daylight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-12f, 24f, elevation));
        float highSun = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 34f, elevation));
        sun.transform.rotation = Quaternion.Euler(elevation, (hour - 13f) * 15f - 30f, 0f);
        sun.intensity = 1.2f * daylight;
        sun.color = Color.Lerp(new Color(1f, .56f, .34f), new Color(1f, .96f, .88f), highSun);
        greenhouseLamp.intensity = Mathf.Lerp(1.8f, .55f, daylight);
        greenhouseLamp.color = Color.Lerp(new Color(1f, .82f, .61f), new Color(1f, .96f, .88f), daylight);

        Color twilight = Color.Lerp(new Color(.90f, .58f, .45f), new Color(.75f, .83f, .90f), highSun);
        RenderSettings.fogColor = Color.Lerp(new Color(.075f, .11f, .19f), twilight, daylight);
        RenderSettings.ambientSkyColor = Color.Lerp(new Color(.21f, .26f, .38f), new Color(.72f, .79f, .87f), daylight);
        RenderSettings.ambientEquatorColor = Color.Lerp(new Color(.14f, .17f, .24f), new Color(.53f, .54f, .52f), daylight);
        RenderSettings.ambientGroundColor = Color.Lerp(new Color(.12f, .11f, .15f), new Color(.38f, .34f, .27f), daylight);
        RenderSettings.reflectionIntensity = Mathf.Lerp(.18f, 1f, daylight);
        if (sky != null) sky.SetFloat("_Exposure", Mathf.Lerp(.18f, 1.3f, daylight));
    }

    void OnDestroy()
    {
        weather?.Dispose();
        if (sky == null) return;
        if (RenderSettings.skybox == sky) RenderSettings.skybox = originalSky;
        Destroy(sky);
    }
}
