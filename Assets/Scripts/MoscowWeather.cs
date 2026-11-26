using System;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

// Only Moscow is queried, regardless of the headset's location.
public sealed class MoscowWeather : IDisposable
{
    const string Url = "https://api.open-meteo.com/v1/forecast?latitude=55.75&longitude=37.62"
        + "&current=temperature_2m,weather_code&timeformat=unixtime&timezone=Europe%2FMoscow&forecast_days=1";
    const string CacheKey = "Garden.MoscowWeather.v1";
    const int RefreshSeconds = 15 * 60;
    const int RetrySeconds = 2 * 60;
    static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");

    public struct Reading
    {
        public DateTimeOffset Time;
        public float Temperature;
        public int Code;

        public GardenWeather Weather
        {
            get
            {
                if (Code == 71 || Code == 73 || Code == 75 || Code == 77 || Code == 85 || Code == 86)
                    return GardenWeather.Snow;
                if ((Code >= 51 && Code <= 67) || (Code >= 80 && Code <= 82) || Code >= 95)
                    return GardenWeather.Rain;
                return GardenWeather.Clear;
            }
        }

        public GardenSeasons.Season Season
        {
            get
            {
                if (Weather == GardenWeather.Snow || Temperature <= 0f) return GardenSeasons.Season.Winter;
                if (Temperature >= 18f) return GardenSeasons.Season.Summer;
                return Time.Month <= 6 ? GardenSeasons.Season.Spring : GardenSeasons.Season.Autumn;
            }
        }

        public string Caption => Temperature.ToString("+0.#;-0.#;0", Russian) + " °C · Open-Meteo "
            + Time.ToString("HH:mm", CultureInfo.InvariantCulture);
    }

    Reading latest;
    UnityWebRequest request;
    DateTimeOffset nextRequest;

    public MoscowWeather(DateTimeOffset now)
    {
        TryRead(PlayerPrefs.GetString(CacheKey, ""), now, out latest);
    }

    public bool HasReading(DateTimeOffset now)
    {
        return latest.Time != default && latest.Time.Date == GardenClock.InMoscow(now).Date
            && latest.Time <= now.AddMinutes(5);
    }

    public GardenSeasons.Season SeasonAt(DateTimeOffset now)
        => HasReading(now) ? latest.Season : GardenSeasons.ForDate(now);

    public GardenWeather WeatherAt(DateTimeOffset now) => HasReading(now) ? latest.Weather : GardenWeather.Clear;

    public string CaptionAt(DateTimeOffset now)
        => HasReading(now) ? latest.Caption : "Погода Москвы · по календарю";

    public static bool TryRead(string json, DateTimeOffset now, out Reading reading)
    {
        reading = default;
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            var current = JObject.Parse(json)["current"] as JObject;
            var stamp = current?["time"];
            var temperature = current?["temperature_2m"];
            var code = current?["weather_code"];
            if (stamp?.Type != JTokenType.Integer || code?.Type != JTokenType.Integer
                || (temperature?.Type != JTokenType.Float && temperature?.Type != JTokenType.Integer)) return false;
            long seconds = (long)stamp;
            long age = now.ToUnixTimeSeconds() - seconds;
            if (age < -300 || age > 86400) return false;
            var time = GardenClock.InMoscow(DateTimeOffset.FromUnixTimeSeconds(seconds));
            if (time.Date != GardenClock.InMoscow(now).Date) return false;
            float degrees = (float)temperature;
            int wmo = (int)code;
            if (!(degrees >= -80f && degrees <= 65f) || wmo < 0 || wmo > 99) return false;
            reading = new Reading { Time = time, Temperature = degrees, Code = wmo };
            return true;
        }
        catch (JsonException) { return false; }
        catch (OverflowException) { return false; }
        catch (ArgumentOutOfRangeException) { return false; }
    }

    // Called by the clock once per second, including immediately after resuming.
    public bool Tick(DateTimeOffset now)
    {
        if (request == null)
        {
            if (now < nextRequest && nextRequest - now <= TimeSpan.FromSeconds(RefreshSeconds)) return false;
            request = UnityWebRequest.Get(Url);
            request.timeout = 10;
            request.SendWebRequest();
            return false;
        }
        if (!request.isDone) return false;
        using (var completed = request)
        {
            request = null;
            nextRequest = now.AddSeconds(RetrySeconds);
            if (completed.result != UnityWebRequest.Result.Success) return false;
            string json = completed.downloadHandler.text;
            if (!TryRead(json, now, out var reading) || now - reading.Time > TimeSpan.FromHours(2)
                || (HasReading(now) && reading.Time < latest.Time)) return false;
            // A delayed API response may still describe the previous 15-minute slot.
            double delay = (reading.Time.AddSeconds(RefreshSeconds) - now).TotalSeconds;
            nextRequest = now.AddSeconds(Math.Max(RetrySeconds, Math.Min(RefreshSeconds, delay)));
            if (latest.Time == reading.Time && latest.Temperature == reading.Temperature && latest.Code == reading.Code)
                return false;
            latest = reading;
            PlayerPrefs.SetString(CacheKey, json);
            PlayerPrefs.Save();
            return true;
        }
    }

    public void Dispose()
    {
        if (request == null) return;
        request.Abort();
        request.Dispose();
        request = null;
    }
}
