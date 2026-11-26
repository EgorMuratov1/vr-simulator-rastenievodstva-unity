using UnityEngine;
using UnityEngine.Rendering;

public enum GardenWeather { Clear, Snow, Rain }

public sealed class GardenPrecipitation : MonoBehaviour
{
    ParticleSystem particles;
    Material material;
    Mesh flake;
    Vector3 center;
    GardenWeather current;

    public void SetCenter(Vector3 position) => center = position;

    public static string Label(GardenWeather weather)
    {
        switch (weather)
        {
            case GardenWeather.Snow: return "Снег";
            case GardenWeather.Rain: return "Дождь";
            default: return "Ясно";
        }
    }

    public void Apply(GardenWeather weather)
    {
        if (weather == current) return;
        current = weather;
        if (particles != null) particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (weather == GardenWeather.Clear) return;
        if (particles == null) CreateEmitter();

        bool snow = weather == GardenWeather.Snow;
        float speed = snow ? .95f : 6f;
        var main = particles.main;
        main.startLifetime = 5f / speed;
        main.startSize3D = true;
        main.startSizeX = main.startSizeZ = snow ? .046f : .018f;
        main.startSizeY = snow ? .040f : .19f;
        var velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.y = -speed;
        var emission = particles.emission;
        emission.rateOverTime = snow ? 110f : 450f;
        material.color = snow ? new Color(.97f, .98f, 1f) : new Color(.57f, .75f, .87f);
        particles.Play();
    }

    void CreateEmitter()
    {
        var emitter = new GameObject("Осадки за стеклом");
        emitter.transform.SetParent(transform, true);
        emitter.transform.position = center + Vector3.up * 5f;
        particles = emitter.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.loop = true;
        main.prewarm = true;
        main.playOnAwake = false;
        main.startSpeed = 0f;
        main.maxParticles = 750;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.rotation = new Vector3(90f, 0f, 0f);
        shape.radius = 11f;
        // The inner radius leaves the entire greenhouse footprint dry.
        shape.radiusThickness = .50f;
        flake = new Mesh { name = "Капля осадков" };
        flake.vertices = new[] { Vector3.up * .5f, Vector3.down * .5f, Vector3.left * .5f,
            Vector3.forward * .5f, Vector3.right * .5f, Vector3.back * .5f };
        flake.triangles = new[] { 0,2,3, 0,3,4, 0,4,5, 0,5,2, 1,3,2, 1,4,3, 1,5,4, 1,2,5 };
        flake.RecalculateNormals();
        flake.RecalculateBounds();
        material = new Material(Shader.Find("Standard"));
        material.SetFloat("_Glossiness", .12f);
        var renderer = emitter.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = flake;
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    void OnDestroy()
    {
        if (particles != null) Destroy(particles.gameObject);
        if (flake != null) Destroy(flake);
        if (material != null) Destroy(material);
    }
}
