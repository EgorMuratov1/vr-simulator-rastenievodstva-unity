using System;
using UnityEngine;

public sealed class GardenSeasons : MonoBehaviour
{
    public enum Season { Winter, Spring, Summer, Autumn }

    [Serializable]
    struct Appearance
    {
        public Material scenery;
        public Material ground;
    }

    [SerializeField] Renderer lawn;
    [SerializeField] Appearance winter, spring, summer, autumn;

    Renderer[] sceneryRenderers;
    Season? applied;

    public static Season ForDate(DateTimeOffset instant)
    {
        int month = GardenClock.InMoscow(instant).Month;
        return (Season)((month % 12) / 3);
    }

    public static string Label(Season season)
    {
        switch (season)
        {
            case Season.Winter: return "Зима";
            case Season.Spring: return "Весна";
            case Season.Summer: return "Лето";
            default: return "Осень";
        }
    }

    void Awake()
    {
        // Include distant LODs even if they are hidden on the first frame.
        sceneryRenderers = Array.FindAll(GetComponentsInChildren<MeshRenderer>(true),
            renderer => renderer.sharedMaterial == summer.scenery);
    }

    public void Apply(Season season)
    {
        if (season == applied) return;
        Appearance look;
        switch (season)
        {
            case Season.Winter: look = winter; break;
            case Season.Spring: look = spring; break;
            case Season.Summer: look = summer; break;
            default: look = autumn; break;
        }
        foreach (Renderer part in sceneryRenderers) part.sharedMaterial = look.scenery;
        lawn.sharedMaterial = look.ground;
        applied = season;
    }
}
