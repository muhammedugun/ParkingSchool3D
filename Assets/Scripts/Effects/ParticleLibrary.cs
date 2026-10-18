using UnityEngine;

/// <summary>
/// Parçacık efektlerinin materyal ve sprite'larının tek yerde toplandığı veri (Yapılacaklar 7.5).
/// Dosya: Assets/Resources/ParticleLibrary.asset. <see cref="ParticleEffects"/> çalışma zamanında yükler.
/// Görselleri değiştirmek için asset'i Inspector'dan düzenlemek yeterlidir; kod değişmez.
///
/// Kaynak: Kenney ParticlePack. Asset "Parking School > Effects > Build Particle Library" menüsüyle üretilir
/// ve bu menü tekrar çalıştırılabilir.
/// </summary>
[CreateAssetMenu(fileName = "ParticleLibrary", menuName = "Parking School/Particle Library", order = 2)]
public class ParticleLibrary : ScriptableObject
{
    [Header("Dünya parçacıkları (materyal)")]
    [Tooltip("Lastik dumanı ve çarpma tozu (normal alfa karışımı).")]
    [SerializeField] private Material smokeMaterial;

    [Tooltip("Çarpma kıvılcımı (toplamalı / additive karışım).")]
    [SerializeField] private Material sparkMaterial;

    [Header("Arayüz parçacıkları (sprite)")]
    [Tooltip("Yıldız parlamasında çevreye saçılan ışınlar.")]
    [SerializeField] private Sprite starRaySprite;

    [Tooltip("Yıldız parlamasında merkezdeki ışıma.")]
    [SerializeField] private Sprite starGlowSprite;

    public Material SmokeMaterial => smokeMaterial;
    public Material SparkMaterial => sparkMaterial;
    public Sprite StarRaySprite => starRaySprite;
    public Sprite StarGlowSprite => starGlowSprite;
}
