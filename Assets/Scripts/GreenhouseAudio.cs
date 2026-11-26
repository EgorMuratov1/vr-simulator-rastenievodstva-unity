using System.Collections.Generic;
using UnityEngine;

/// <summary>Short sounds keep their world position when the item is picked up or destroyed.</summary>
public sealed class GreenhouseAudio : MonoBehaviour
{
    static GreenhouseAudio current;
    readonly AudioSource[] effects = new AudioSource[8];
    readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    readonly System.Random variation = new System.Random();
    AudioSource wind, birds;
    float nextBird;
    int nextEffect;

    void Awake()
    {
        current = this;
        for (int i = 0; i < effects.Length; i++)
            effects[i] = CreateSource(transform, "Interaction sound", Vector3.zero);
        wind = CreateSource(transform, "Wind outside", Vector3.zero);
        wind.transform.position = new Vector3(-2.8f, 2.4f, 0f);
        wind.clip = Clip("Wind");
        wind.loop = true;
        wind.volume = .14f;
        wind.minDistance = 2.3f;
        wind.spatialBlend = .65f;
        birds = CreateSource(transform, "Birds outside", Vector3.zero);
        birds.minDistance = 2.5f;
        birds.volume = .14f;
    }

    void OnEnable()
    {
        wind.Play();
        nextBird = Time.time + 4f;
    }

    void Update()
    {
        if (Time.time < nextBird) return;
        float side = variation.Next(2) == 0 ? -1f : 1f;
        birds.transform.position = new Vector3(side * 3.6f, 2.6f, 3f * (float)variation.NextDouble() - 1.5f);
        birds.pitch = .90f + .20f * (float)variation.NextDouble();
        birds.PlayOneShot(Clip(variation.Next(2) == 0 ? "Bird" : "BirdTrill"));
        nextBird = Time.time + 10f + 12f * (float)variation.NextDouble();
    }

    void OnDisable()
    {
        wind.Stop();
        birds.Stop();
        foreach (var source in effects) source.Stop();
    }

    void OnDestroy()
    {
        if (current == this) current = null;
    }

    AudioClip Clip(string name)
    {
        if (!clips.TryGetValue(name, out var clip))
            clips[name] = clip = Resources.Load<AudioClip>("GreenhouseAudio/" + name);
        return clip;
    }

    static AudioSource CreateSource(Transform parent, string name, Vector3 offset)
    {
        var child = new GameObject(name).transform;
        child.SetParent(parent, false);
        child.localPosition = offset;
        var source = child.gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.minDistance = .8f;
        source.maxDistance = 9f;
        return source;
    }

    public static void Play(string name, Vector3 position, float volume)
    {
        if (current == null || !current.isActiveAndEnabled) return;
        var clip = current.Clip(name);
        if (clip == null) return;
        var source = current.effects[current.nextEffect];
        current.nextEffect = (current.nextEffect + 1) % current.effects.Length;
        source.Stop();
        source.transform.position = position;
        source.pitch = .95f + .10f * (float)current.variation.NextDouble();
        source.PlayOneShot(clip, volume);
    }

    public static AudioSource Loop(Transform parent, string name, Vector3 offset = default)
    {
        var source = CreateSource(parent, name, offset);
        source.clip = Resources.Load<AudioClip>("GreenhouseAudio/" + name);
        source.volume = 0f;
        source.loop = true;
        return source;
    }

    public static void SetLevel(AudioSource source, float volume)
    {
        if (source == null) return;
        source.volume = Mathf.MoveTowards(source.volume, volume, 3f * Time.deltaTime);
        if (source.volume > 0f)
        {
            if (!source.isPlaying && source.clip != null) source.Play();
        }
        else if (source.isPlaying) source.Stop();
    }

    public static void Silence(AudioSource source)
    {
        if (source == null) return;
        source.Stop();
        source.volume = 0f;
    }
}

