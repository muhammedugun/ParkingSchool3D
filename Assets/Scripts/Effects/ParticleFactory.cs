using UnityEngine;

/// <summary>Kod ile parçacık sistemi kurmak için ortak yardımcılar (Yapılacaklar 7.5).</summary>
public static class ParticleFactory
{
    /// <summary>
    /// Boş, durmuş bir parçacık sistemi oluşturur (dünya uzayında, kendiliğinden başlamaz).
    /// Modüller çağıran tarafından ayarlanır, sonra <c>Play()</c> çağrılır.
    /// </summary>
    public static ParticleSystem Create(string systemName, Transform parent, Vector3 localPosition, Material material)
    {
        var go = new GameObject(systemName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;

        var shape = ps.shape;
        shape.enabled = false;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return ps;
    }

    /// <summary>Alfa 0'dan başlayıp hızla açılan, sonra sönen renk geçişi.</summary>
    public static Gradient FadeGradient(float peakAlpha, float fadeInTime = 0.12f)
    {
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(peakAlpha, fadeInTime),
                new GradientAlphaKey(0f, 1f)
            });
        return g;
    }
}
