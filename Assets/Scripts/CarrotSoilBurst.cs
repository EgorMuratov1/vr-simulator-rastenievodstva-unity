using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

// A short mesh-particle burst. Only the soil plane is tested; the clods never hit the hand or fruit.
public static class CarrotSoilBurst
{
    static Mesh clod;
    static Material earth;

    public static IEnumerator Scatter(Transform root, float groundY)
    {
        Vector3 crown = root.position;
        if (earth == null) earth = CropModel.CreateMaterial("Комочки земли", new Color(.30f, .16f, .075f), .04f, 0f);
        if (clod == null) clod = CreateClod();
        var go = new GameObject("Земля с корня моркови");
        go.transform.position = new Vector3(crown.x, groundY, crown.z);
        var dust = go.AddComponent<ParticleSystem>();
        dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = dust.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = .65f;
        main.maxParticles = 8;
        main.gravityModifier = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;
        var emission = dust.emission;
        emission.enabled = false;
        var shape = dust.shape;
        shape.enabled = false;
        var collision = dust.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.Planes;
        collision.SetPlane(0, go.transform);
        collision.bounce = .16f;
        collision.dampen = .68f;
        collision.radiusScale = .55f;
        var spin = dust.rotationOverLifetime;
        spin.enabled = true;
        spin.z = 6f;
        var size = dust.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(.65f, .93f), new Keyframe(1f, 0f)));
        var renderer = dust.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = clod;
        renderer.sharedMaterial = earth;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = true;
        dust.Play();
        EmitClods(dust, crown, groundY, 0, 3);
        float until = Time.time + .22f;
        while (root != null && Time.time < until && root.position.y - crown.y < .035f) yield return null;
        if (root != null && dust != null) EmitClods(dust, root.position, groundY, 3, 5);
    }

    static void EmitClods(ParticleSystem dust, Vector3 crown, float groundY, int first, int count)
    {
        for (int i = first; i < first + count; i++)
        {
            float angle = i * 2.40f + crown.x * 3f;
            Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            var piece = new ParticleSystem.EmitParams {
                position = new Vector3(crown.x, Mathf.Max(crown.y - .017f - i * .006f, groundY + .014f), crown.z) + radial * .015f,
                velocity = radial * (.1f + i % 3 * .045f) + Vector3.up * (first == 0 ? .27f : -.06f),
                startSize = .009f + (i % 3) * .004f, startLifetime = .48f + i * .023f,
                rotation = i * 37f
            };
            dust.Emit(piece, 1);
        }
    }

    static Mesh CreateClod()
    {
        Vector3[] points = { new Vector3(.06f,.46f,.10f), new Vector3(-.12f,-.41f,-.09f),
            new Vector3(-.54f,.05f,0f), new Vector3(-.05f,-.02f,.43f),
            new Vector3(.48f,.09f,.04f), new Vector3(.12f,0f,-.50f) };
        var vertices = new Vector3[24];
        var triangles = new int[24];
        for (int i = 0; i < 4; i++)
        {
            int p = 2+i, next = 2+(i+1)%4, k=i*6;
            vertices[k] = points[0]; vertices[k+1] = points[p]; vertices[k+2] = points[next];
            vertices[k+3] = points[1]; vertices[k+4] = points[next]; vertices[k+5] = points[p];
        }
        for (int i = 0; i < triangles.Length; i++) triangles[i]=i;
        var result = new Mesh { name = "Комок почвы", vertices = vertices, triangles = triangles };
        result.RecalculateNormals();
        result.RecalculateBounds();
        return result;
    }
}
