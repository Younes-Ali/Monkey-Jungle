using UnityEngine;

/// <summary>Creates small particle bursts from code (no prefab needed). Used for pick-ups and checkpoints.</summary>
public static class EffectUtility
{
    private static Material baseMaterial;

    public static void Burst(Vector3 position, Color color, Sprite sprite = null,
                             int count = 14, float size = 0.22f, float speed = 3.5f, float lifetime = 0.7f)
    {
        GameObject go = new GameObject("BurstFX");
        go.transform.position = position;
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop();

        ParticleSystem.MainModule main = ps.main;
        main.duration = 0.5f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = lifetime;
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.startColor = color;
        main.gravityModifier = 0.5f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, (short)count) });

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.15f;

        ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
        fade.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;

        ParticleSystemRenderer rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sortingOrder = 50;
        Material m = new Material(Shader.Find("Sprites/Default"));
        if (sprite != null) m.mainTexture = sprite.texture;
        rend.material = m;

        ps.Play();
        Object.Destroy(go, lifetime + 1f);
    }
}
