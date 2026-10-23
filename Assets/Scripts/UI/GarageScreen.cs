using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Garaj ekranı (Yapılacaklar 9.2). Ana menüdeki "Garaj" butonu bu ekranı açar (<see cref="MainMenuController"/>.garageScreen).
///
///  - Sol: katalogdaki tüm araçların listesi (<see cref="CarCatalog"/>). Fiyat, "Sahip", "Seçili" ya da "Yakında" durumu kartta yazar.
///  - Orta: seçilen aracın döndürülebilir 3B önizlemesi (<see cref="GaragePreview"/>).
///  - Sağ: özellik çubukları (hız, ivme, direksiyon, fren, ağırlık) ve tek bir eylem butonu: Satın Al / Seç / Seçili / Yakında.
///    Çubuklar tüm araçlar içindeki en büyük değere göre ölçeklenir. Önizlenen araç, seçili araçtan farklıysa seçili aracın
///    değeri beyaz bir çizgiyle gösterilir (karşılaştırma).
///
/// Satın alma ve seçme <see cref="SaveManager"/> üzerinden yapılır; satın alınan araç hemen seçilir.
/// Gelecek sürümlerin araçları (<see cref="CarData.IsAvailableInCurrentRelease"/> false) listede kilitli ve "Yakında" olarak görünür.
/// Ekran açıkken para, seçili araç, dil ya da kayıt değişirse kendiliğinden yenilenir.
/// </summary>
[DisallowMultipleComponent]
public class GarageScreen : MonoBehaviour
{
    /// <summary>Bir özellik satırının çubuğu ve karşılaştırma çizgisi.</summary>
    [Serializable]
    private class StatRow
    {
        public RectTransform fill;
        public RectTransform marker;
    }

    private const int StatCount = 5;

    [Header("Üst çubuk")]
    [SerializeField] private Button backButton;
    [SerializeField] private TMP_Text coinsText;

    [Header("Araç listesi")]
    [SerializeField] private RectTransform cardContainer;
    [SerializeField] private GarageCarCard cardTemplate;

    [Header("Önizleme")]
    [SerializeField] private GaragePreview preview;

    [Header("Detay (sıra: hız, ivme, direksiyon, fren, ağırlık)")]
    [SerializeField] private TMP_Text carNameText;
    [SerializeField] private StatRow[] statRows;
    [SerializeField] private GameObject compareLegend;

    [Header("Eylem")]
    [SerializeField] private Button actionButton;
    [SerializeField] private TMP_Text actionLabel;
    [SerializeField] private Image actionIcon;
    [SerializeField] private TMP_Text noteText;

    [Header("Görseller")]
    [SerializeField] private Sprite cardNormalSprite;
    [SerializeField] private Sprite cardViewedSprite;
    [SerializeField] private Sprite coinSprite;
    [SerializeField] private Sprite checkSprite;
    [SerializeField] private Sprite lockSprite;
    [SerializeField] private Color goldColor = new Color(1f, 0.82f, 0.20f, 1f);

    private readonly List<GarageCarCard> cards = new List<GarageCarCard>();
    private readonly float[] statMax = new float[StatCount];
    private IReadOnlyList<CarData> cars;
    private int viewedIndex;

    private void Awake()
    {
        if (backButton != null) backButton.onClick.AddListener(Close);
        if (actionButton != null) actionButton.onClick.AddListener(OnActionClicked);
        if (cardTemplate != null) cardTemplate.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        SaveManager.CoinsChanged += OnCoinsChanged;
        SaveManager.SelectedCarChanged += OnSelectedCarChanged;
        SaveManager.DataReplaced += OnDataReplaced;
        Localization.LanguageChanged += RefreshAll;

        BuildCards();
        viewedIndex = Mathf.Max(0, IndexOf(SaveManager.SelectedCarId));
        ShowViewedCar();
        RefreshAll();
    }

    private void OnDisable()
    {
        SaveManager.CoinsChanged -= OnCoinsChanged;
        SaveManager.SelectedCarChanged -= OnSelectedCarChanged;
        SaveManager.DataReplaced -= OnDataReplaced;
        Localization.LanguageChanged -= RefreshAll;
    }

    // ---------------------------------------------------------------- KURULUM

    private void BuildCards()
    {
        foreach (GarageCarCard old in cards)
        {
            if (old != null) Destroy(old.gameObject);
        }
        cards.Clear();

        CarCatalog catalog = CarCatalog.Load();
        cars = catalog != null ? catalog.Cars : new List<CarData>();

        for (int s = 0; s < StatCount; s++) statMax[s] = 0f;
        for (int i = 0; i < cars.Count; i++)
        {
            if (cars[i] == null || !cars[i].IsAvailableInCurrentRelease) continue;
            for (int s = 0; s < StatCount; s++) statMax[s] = Mathf.Max(statMax[s], StatValue(cars[i], s));
        }

        if (cardTemplate == null || cardContainer == null) return;

        for (int i = 0; i < cars.Count; i++)
        {
            GarageCarCard card = Instantiate(cardTemplate, cardContainer);
            card.gameObject.name = "Card_" + (cars[i] != null ? cars[i].Id : i.ToString());
            card.gameObject.SetActive(cars[i] != null && cars[i].IsAvailableInCurrentRelease);
            card.Index = i;
            card.Clicked += OnCardClicked;
            cards.Add(card);
        }
    }

    private int IndexOf(string carId)
    {
        for (int i = 0; cars != null && i < cars.Count; i++)
        {
            if (cars[i] != null && cars[i].Id == carId) return i;
        }
        return -1;
    }

    private CarData Viewed => cars != null && viewedIndex >= 0 && viewedIndex < cars.Count ? cars[viewedIndex] : null;

    // ---------------------------------------------------------------- OLAYLAR

    private void OnCardClicked(GarageCarCard card)
    {
        if (card.Index == viewedIndex) return;

        viewedIndex = card.Index;
        ShowViewedCar();
        RefreshAll();
    }

    private void OnCoinsChanged(int coins)
    {
        RefreshAll();
    }

    private void OnSelectedCarChanged(string carId)
    {
        RefreshAll();
    }

    private void OnDataReplaced()
    {
        viewedIndex = Mathf.Max(0, IndexOf(SaveManager.SelectedCarId));
        ShowViewedCar();
        RefreshAll();
    }

    private void Close()
    {
        gameObject.SetActive(false);
    }

    private void OnActionClicked()
    {
        CarData car = Viewed;
        if (car == null || !car.IsAvailableInCurrentRelease) return;

        if (SaveManager.IsCarOwned(car.Id))
        {
            SaveManager.TrySelectCar(car.Id);
        }
        else if (SaveManager.TryPurchaseCar(car))
        {
            // Satın alınan araç hemen seçilir.
            SaveManager.TrySelectCar(car.Id);
        }

        RefreshAll();
    }

    // ---------------------------------------------------------------- YENİLEME

    private void ShowViewedCar()
    {
        if (preview != null) preview.Show(Viewed);
    }

    private void RefreshAll()
    {
        if (coinsText != null) coinsText.text = SaveManager.Coins.ToString();

        RefreshCards();
        RefreshDetails();
    }

    private void RefreshCards()
    {
        string equippedId = SaveManager.SelectedCarId;

        for (int i = 0; i < cards.Count; i++)
        {
            CarData car = i < cars.Count ? cars[i] : null;
            if (car == null || cards[i] == null) continue;

            Sprite background = i == viewedIndex ? cardViewedSprite : cardNormalSprite;
            string status;
            Sprite icon;
            Color iconColor = Color.white;

            if (!car.IsAvailableInCurrentRelease)
            {
                status = Localization.Get("ui.coming_soon");
                icon = lockSprite;
            }
            else if (car.Id == equippedId)
            {
                status = Localization.Get("ui.garage.equipped");
                icon = checkSprite;
            }
            else if (SaveManager.IsCarOwned(car.Id))
            {
                status = Localization.Get("ui.garage.owned");
                icon = null;
            }
            else
            {
                status = car.Price.ToString();
                icon = coinSprite;
                iconColor = goldColor;
            }

            cards[i].Apply(car.DisplayName, background, status, icon, iconColor);
        }
    }

    private void RefreshDetails()
    {
        CarData car = Viewed;
        if (car == null) return;

        if (carNameText != null) carNameText.text = car.DisplayName;

        // Özellik çubukları ve seçili araçla karşılaştırma çizgisi.
        CarData equipped = cars != null && IndexOf(SaveManager.SelectedCarId) >= 0 ? cars[IndexOf(SaveManager.SelectedCarId)] : null;
        bool compare = equipped != null && equipped != car;
        if (compareLegend != null) compareLegend.SetActive(compare);

        for (int s = 0; statRows != null && s < statRows.Length && s < StatCount; s++)
        {
            StatRow row = statRows[s];
            if (row == null) continue;

            if (row.fill != null) row.fill.anchorMax = new Vector2(Normalized(car, s), 1f);

            if (row.marker != null)
            {
                row.marker.gameObject.SetActive(compare);
                if (compare)
                {
                    float x = Normalized(equipped, s);
                    row.marker.anchorMin = new Vector2(x, 0f);
                    row.marker.anchorMax = new Vector2(x, 1f);
                }
            }
        }

        RefreshAction(car);
    }

    private void RefreshAction(CarData car)
    {
        string label;
        Sprite icon;
        Color iconColor = Color.white;
        bool interactable;
        string note = string.Empty;

        if (!car.IsAvailableInCurrentRelease)
        {
            label = Localization.Get("ui.coming_soon");
            icon = lockSprite;
            interactable = false;
        }
        else if (SaveManager.IsCarOwned(car.Id))
        {
            bool equipped = car.Id == SaveManager.SelectedCarId;
            label = Localization.Get(equipped ? "ui.garage.equipped" : "ui.garage.select");
            icon = checkSprite;
            interactable = !equipped;
        }
        else
        {
            label = Localization.Get("ui.garage.buy_price", car.Price);
            icon = coinSprite;
            iconColor = goldColor;
            interactable = SaveManager.Coins >= car.Price;
            if (!interactable) note = Localization.Get("ui.garage.need_coins", car.Price - SaveManager.Coins);
        }

        if (actionLabel != null) actionLabel.text = label;
        if (actionIcon != null)
        {
            actionIcon.gameObject.SetActive(icon != null);
            if (icon != null)
            {
                actionIcon.sprite = icon;
                actionIcon.color = iconColor;
            }
        }
        if (actionButton != null) actionButton.interactable = interactable;
        if (noteText != null) noteText.text = note;
    }

    // ---------------------------------------------------------------- ÖZELLİKLER

    private static float StatValue(CarData car, int stat)
    {
        switch (stat)
        {
            case 0: return car.MaxSpeedKmh;
            case 1: return car.Acceleration;
            case 2: return car.MaxSteerAngle;
            case 3: return car.BrakeDeceleration;
            default: return car.Mass;
        }
    }

    private float Normalized(CarData car, int stat)
    {
        float max = statMax[stat];
        return max > 0f ? Mathf.Clamp01(StatValue(car, stat) / max) : 0f;
    }
}
