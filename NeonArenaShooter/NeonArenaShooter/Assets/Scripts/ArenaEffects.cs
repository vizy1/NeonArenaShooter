using UnityEngine;

public static class ArenaEffects
{
    public static ParticleSystem CreateParticles(Transform parent, string effectName, Color color,
        float lifetime, float speed, float size, int count, float radius = 0.08f)
    {
        GameObject holder = new GameObject(effectName);
        if (parent != null) holder.transform.SetParent(parent, false);
        ParticleSystem system = holder.AddComponent<ParticleSystem>();
        // Unity starts newly-added particle systems automatically by default.
        // Stop and disable auto-play before configuring the MainModule.
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = lifetime;
        main.startSpeed = speed;
        main.startSize = size;
        main.startColor = color;
        main.maxParticles = count;
        var emission = system.emission;
        emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;
        var colorOverLifetime = system.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(new GradientColorKey[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 0.55f), new GradientColorKey(color * 0.4f, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.45f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = gradient;
        var sizeOverLifetime = system.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(1f, 0.08f)));
        ParticleSystemRenderer renderer = holder.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        Shader shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        renderer.material = new Material(shader);
        renderer.material.color = color;
        system.Play();
        Object.Destroy(holder, lifetime + 0.45f);
        return system;
    }

    public static void Explosion(Vector3 position, Color color, float size)
    {
        GameObject fx = new GameObject("Explosion FX");
        fx.transform.position = position;
        CreateParticles(fx.transform, "Explosion Burst", color, 0.65f, 8f, size * 0.12f, 48, 0.25f);
        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "Explosion Shock Ring";
        ring.transform.SetParent(fx.transform, false);
        ring.transform.localPosition = Vector3.zero;
        ring.transform.localScale = new Vector3(size * 0.7f, 0.025f, size * 0.7f);
        Renderer ringRenderer = ring.GetComponent<Renderer>();
        Shader shader = Shader.Find("Standard");
        Material ringMaterial = new Material(shader);
        ringMaterial.color = color;
        if (ringMaterial.HasProperty("_EmissionColor"))
        {
            ringMaterial.EnableKeyword("_EMISSION");
            ringMaterial.SetColor("_EmissionColor", color * 2f);
        }
        ringRenderer.sharedMaterial = ringMaterial;
        Collider collider = ring.GetComponent<Collider>();
        if (collider != null) Object.Destroy(collider);
        Light light = fx.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = 4f;
        light.range = size * 2.5f;
        Object.Destroy(fx, 0.8f);
    }
}
