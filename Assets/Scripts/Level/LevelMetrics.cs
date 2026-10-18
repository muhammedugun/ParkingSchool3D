using UnityEngine;

/// <summary>Ölçü payı seviyesi. Normal seviyeler Comfortable, zor/dar seviyeler Tight kullanır.</summary>
public enum MetricTolerance
{
    Comfortable = 0,
    Tight = 1
}

/// <summary>
/// Tüm seviye parçalarının (park alanı, geçiş, manevra boşluğu) ölçülerini tek yerde tutar.
/// GDD Bölüm 5: Ölçüler Pixi'ye göre değil, en büyük/en zor araca (Vanto) göre hesaplanır.
/// Böylece her seviye tüm araçlarla tamamlanabilir ve sonradan eklenen araçlar için seviye düzenlemek gerekmez.
///
/// Referans araç ölçüleri Vanto prefab'ından ölçülür (bkz. MeasureFromPrefab context menu).
/// Türetilmiş ölçüler (dönüş yarıçapı, park yeri, koridor vb.) buradaki formüllerden çıkar;
/// seviye parçaları ölçüleri sabit sayı yazmak yerine bu asset'ten okumalıdır.
/// Birim: metre.
/// </summary>
[CreateAssetMenu(fileName = "LevelMetrics", menuName = "Parking School/Level Metrics", order = 1)]
public class LevelMetrics : ScriptableObject
{
    [Header("Referans araç (en büyük / en zor araç: Vanto)")]
    [Tooltip("Ölçümün alındığı araç verisi. MeasureFromPrefab bu aracın prefab'ını ve direksiyon açısını okur.")]
    [SerializeField] private CarData referenceCar;

    [Tooltip("Araç gövde uzunluğu (m).")]
    [Min(1f)] [SerializeField] private float carLength = 3.25f;

    [Tooltip("Araç gövde genişliği (m), dikiz aynaları hariç collider genişliği.")]
    [Min(0.5f)] [SerializeField] private float carWidth = 1.5f;

    [Tooltip("Araç yüksekliği (m).")]
    [Min(0.5f)] [SerializeField] private float carHeight = 1.65f;

    [Tooltip("Aks mesafesi (m): ön aks ile arka aks arası.")]
    [Min(0.5f)] [SerializeField] private float wheelbase = 1.62f;

    [Tooltip("Arka aks orta noktasından ön tampon ucuna mesafe (m). Dış süpürme yarıçapı için gerekir.")]
    [Min(0.5f)] [SerializeField] private float rearAxleToFrontBumper = 2.235f;

    [Tooltip("Ön tekerleklerin maksimum direksiyon açısı (derece), CarData ile aynı.")]
    [Range(5f, 60f)] [SerializeField] private float maxSteerAngle = 23f;

    [Header("Manevra payı: park yeri (her yanda, m)")]
    [Tooltip("Normal seviyelerde araç ile park çizgisi arasında her yanda bırakılan boşluk.")]
    [Min(0.1f)] [SerializeField] private float slotSideMarginComfortable = 0.5f;

    [Tooltip("Dar/zor seviyelerde her yanda bırakılan en az boşluk.")]
    [Min(0.1f)] [SerializeField] private float slotSideMarginTight = 0.3f;

    [Header("Manevra payı: park yeri derinliği (ön + arka toplam, m)")]
    [Min(0.1f)] [SerializeField] private float slotEndMarginComfortable = 0.75f;
    [Min(0.1f)] [SerializeField] private float slotEndMarginTight = 0.45f;

    [Header("Geçiş genişliği payı (her yanda, m)")]
    [Tooltip("Düz geçişte (iki engel arası) araç ile engel arasında her yanda bırakılan boşluk.")]
    [Min(0.1f)] [SerializeField] private float passageMarginComfortable = 0.65f;
    [Min(0.1f)] [SerializeField] private float passageMarginTight = 0.35f;

    [Header("Park koridoru (dik park önündeki manevra yolu)")]
    [Tooltip("Dönüş yarıçapına eklenen güvenlik payı (m).")]
    [Min(0f)] [SerializeField] private float aisleSafetyMargin = 0.3f;

    [Tooltip("Rahat koridor, en dar koridordan bu kadar daha geniş olur (m).")]
    [Min(0f)] [SerializeField] private float aisleComfortBonus = 1f;

    [Tooltip("Koridor ölçüleri bu adıma yukarı yuvarlanır (modüler parça ızgarası, m).")]
    [Min(0.1f)] [SerializeField] private float gridStep = 0.5f;

    [Header("Çapraz park")]
    [Tooltip("Çapraz park yerlerinin koridora göre açısı (derece).")]
    [Range(30f, 70f)] [SerializeField] private float angledSlotAngle = 45f;

    [Header("Paralel park (Güncelleme 1 / Sınıf 3, değerler o zaman doğrulanacak)")]
    [Tooltip("Paralel park yerinde araç uzunluğuna eklenen toplam boşluk, rahat (m).")]
    [Min(0.5f)] [SerializeField] private float parallelExtraComfortable = 2.5f;

    [Tooltip("Paralel park yerinde araç uzunluğuna eklenen toplam boşluk, dar (m).")]
    [Min(0.5f)] [SerializeField] private float parallelExtraTight = 1.75f;

    // ---------- Referans araç ----------
    public CarData ReferenceCar => referenceCar;
    public float CarLength => carLength;
    public float CarWidth => carWidth;
    public float CarHeight => carHeight;
    public float Wheelbase => wheelbase;
    public float MaxSteerAngle => maxSteerAngle;

    // ---------- Dönüş geometrisi (bisiklet modeli, CarController ile aynı: R = aks mesafesi / tan(açı)) ----------

    /// <summary>En küçük dönüş yarıçapı, arka aks orta noktası için (m).</summary>
    public float MinTurnRadius => wheelbase / Mathf.Tan(maxSteerAngle * Mathf.Deg2Rad);

    /// <summary>Tam kilitte aracın dönüş merkezine en yakın noktasının yarıçapı: iç süpürme (m).</summary>
    public float InnerSweepRadius => MinTurnRadius - carWidth * 0.5f;

    /// <summary>Tam kilitte aracın dönüş merkezinden en uzak noktasının (dış ön köşe) yarıçapı: dış süpürme (m).</summary>
    public float OuterSweepRadius
    {
        get
        {
            float lateral = MinTurnRadius + carWidth * 0.5f;
            return Mathf.Sqrt(lateral * lateral + rearAxleToFrontBumper * rearAxleToFrontBumper);
        }
    }

    /// <summary>Tam kilitte dönen aracın kapladığı halka genişliği (dış - iç süpürme) (m).</summary>
    public float SweptWidth => OuterSweepRadius - InnerSweepRadius;

    // ---------- Geçiş ----------

    /// <summary>İki engel arasından düz geçmek için gereken en az genişlik (m).</summary>
    public float PassageWidth(MetricTolerance tolerance)
    {
        float margin = tolerance == MetricTolerance.Tight ? passageMarginTight : passageMarginComfortable;
        return carWidth + 2f * margin;
    }

    // ---------- Dik park ----------

    /// <summary>Dik park yeri genişliği (çizgiden çizgiye) (m).</summary>
    public float PerpendicularSlotWidth(MetricTolerance tolerance)
    {
        float margin = tolerance == MetricTolerance.Tight ? slotSideMarginTight : slotSideMarginComfortable;
        return carWidth + 2f * margin;
    }

    /// <summary>Dik park yeri derinliği (m).</summary>
    public float PerpendicularSlotDepth(MetricTolerance tolerance)
    {
        float margin = tolerance == MetricTolerance.Tight ? slotEndMarginTight : slotEndMarginComfortable;
        return carLength + margin;
    }

    /// <summary>
    /// Dik park yerlerinin önündeki manevra koridoru genişliği (m).
    /// Tek hamlede girmek için arka aksın tam kilit yayını çizebilmesi gerekir:
    /// en dar = dönüş yarıçapı + yarım genişlik + güvenlik payı, ızgaraya yukarı yuvarlanır.
    /// Rahat = en dar + bonus.
    /// </summary>
    public float PerpendicularAisleWidth(MetricTolerance tolerance)
    {
        float min = RoundUpToGrid(MinTurnRadius + carWidth * 0.5f + aisleSafetyMargin);
        return tolerance == MetricTolerance.Tight ? min : min + aisleComfortBonus;
    }

    // ---------- Çapraz park ----------

    public float AngledSlotAngle => angledSlotAngle;

    /// <summary>Çapraz park yerlerinin koridor boyunca aralığı (m).</summary>
    public float AngledSlotSpacing(MetricTolerance tolerance)
    {
        return PerpendicularSlotWidth(tolerance) / Mathf.Sin(angledSlotAngle * Mathf.Deg2Rad);
    }

    /// <summary>Çapraz park yerinin koridora dik ölçülen derinliği (m).</summary>
    public float AngledSlotDepth(MetricTolerance tolerance)
    {
        float a = angledSlotAngle * Mathf.Deg2Rad;
        return PerpendicularSlotDepth(tolerance) * Mathf.Sin(a) + PerpendicularSlotWidth(tolerance) * Mathf.Cos(a);
    }

    /// <summary>Çapraz park koridoru genişliği (m). Başlangıç tahmini: dik koridor eksi 1 m; Sınıf 1-2 seviyelerinde doğrulanacak.</summary>
    public float AngledAisleWidth(MetricTolerance tolerance)
    {
        return PerpendicularAisleWidth(tolerance) - 1f;
    }

    // ---------- Paralel park ----------

    /// <summary>Paralel park yeri uzunluğu (m).</summary>
    public float ParallelSlotLength(MetricTolerance tolerance)
    {
        float extra = tolerance == MetricTolerance.Tight ? parallelExtraTight : parallelExtraComfortable;
        return carLength + extra;
    }

    /// <summary>Paralel park yeri genişliği (m).</summary>
    public float ParallelSlotWidth(MetricTolerance tolerance)
    {
        return PerpendicularSlotWidth(tolerance);
    }

    // ---------- Yardımcılar ----------

    private float RoundUpToGrid(float value)
    {
        return Mathf.Ceil(value / gridStep - 0.0001f) * gridStep;
    }

    /// <summary>Tüm referans ve türetilmiş ölçüleri okunabilir metin olarak döndürür.</summary>
    public string BuildSummary()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Referans araç: " + (referenceCar != null ? referenceCar.DisplayName : "(atanmamış)"));
        sb.AppendLine("  Boyut (U x G x Y): " + carLength.ToString("F2") + " x " + carWidth.ToString("F2") + " x " + carHeight.ToString("F2")
            + " | aks mesafesi " + wheelbase.ToString("F2") + " | direksiyon " + maxSteerAngle.ToString("F1") + "°");
        sb.AppendLine("Dönüş: min yarıçap (arka aks) " + MinTurnRadius.ToString("F2") + " | iç süpürme " + InnerSweepRadius.ToString("F2")
            + " | dış süpürme " + OuterSweepRadius.ToString("F2") + " | süpürme genişliği " + SweptWidth.ToString("F2"));
        foreach (MetricTolerance t in new[] { MetricTolerance.Comfortable, MetricTolerance.Tight })
        {
            sb.AppendLine("[" + t + "]");
            sb.AppendLine("  Geçiş genişliği: " + PassageWidth(t).ToString("F2"));
            sb.AppendLine("  Dik park yeri: " + PerpendicularSlotWidth(t).ToString("F2") + " x " + PerpendicularSlotDepth(t).ToString("F2")
                + " | koridor " + PerpendicularAisleWidth(t).ToString("F2"));
            sb.AppendLine("  Çapraz park (" + angledSlotAngle.ToString("F0") + "°): aralık " + AngledSlotSpacing(t).ToString("F2")
                + " | derinlik " + AngledSlotDepth(t).ToString("F2") + " | koridor " + AngledAisleWidth(t).ToString("F2"));
            sb.AppendLine("  Paralel park: " + ParallelSlotLength(t).ToString("F2") + " x " + ParallelSlotWidth(t).ToString("F2"));
        }
        return sb.ToString();
    }

    [ContextMenu("Özeti konsola yaz")]
    private void LogSummary()
    {
        Debug.Log(BuildSummary(), this);
    }

#if UNITY_EDITOR
    /// <summary>
    /// Referans aracın prefab'ını ve CarData'sını okuyup araç ölçülerini yeniden hesaplar.
    /// Vanto'nun modeli ya da direksiyon açısı değişirse bu menüyü çalıştırın.
    /// </summary>
    [ContextMenu("Referans aracı prefab'dan yeniden ölç")]
    private void MeasureFromPrefab()
    {
        if (referenceCar == null || referenceCar.Model == null)
        {
            Debug.LogWarning("LevelMetrics: referans araç ya da modeli atanmamış.", this);
            return;
        }

        string path = UnityEditor.AssetDatabase.GetAssetPath(referenceCar.Model);
        GameObject root = UnityEditor.PrefabUtility.LoadPrefabContents(path);
        try
        {
            bool hasBounds = false;
            Bounds bounds = new Bounds();
            foreach (Collider c in root.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger) continue;
                if (!hasBounds) { bounds = c.bounds; hasBounds = true; }
                else bounds.Encapsulate(c.bounds);
            }

            float frontZ = float.MinValue, rearZ = float.MaxValue;
            foreach (Transform t in root.GetComponentsInChildren<Transform>())
            {
                if (!t.name.StartsWith("Wheel_")) continue;
                float z = root.transform.InverseTransformPoint(t.position).z;
                if (z > frontZ) frontZ = z;
                if (z < rearZ) rearZ = z;
            }

            if (!hasBounds || frontZ <= rearZ)
            {
                Debug.LogWarning("LevelMetrics: prefab'da collider ya da Wheel_ objeleri bulunamadı.", this);
                return;
            }

            UnityEditor.Undo.RecordObject(this, "Measure LevelMetrics");
            carLength = bounds.size.z;
            carWidth = bounds.size.x;
            float topY = float.MinValue;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>()) topY = Mathf.Max(topY, r.bounds.max.y);
            carHeight = Mathf.Max(bounds.size.y, topY);
            wheelbase = frontZ - rearZ;
            rearAxleToFrontBumper = root.transform.InverseTransformPoint(new Vector3(0f, 0f, bounds.max.z)).z - rearZ;
            maxSteerAngle = referenceCar.MaxSteerAngle;
            UnityEditor.EditorUtility.SetDirty(this);
            Debug.Log("LevelMetrics yeniden ölçüldü:\n" + BuildSummary(), this);
        }
        finally
        {
            UnityEditor.PrefabUtility.UnloadPrefabContents(root);
        }
    }
#endif
}
