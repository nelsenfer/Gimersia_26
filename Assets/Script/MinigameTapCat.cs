using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Minigame 1: Tap the Cat.
/// - Misi: Tap Kucing 20 kali langsung pada panel Reel_1_TapTheCat (1 layar penuh).
/// - Memiliki tampilan Idle, dan tiap tap berubah ke tampilan Tap selama sekian detik.
/// - Jika waktu habis kembali ke Idle; jika di-tap berkali-kali durasi di-reset dari tap terakhir.
/// - Jika sudah mencapai 20 tap: counter berhenti di 20 dan tidak menambah kesadaran lagi,
///   namun visual kucing tetap bereaksi saat di-tap.
/// </summary>
public class MinigameTapCat : MonoBehaviour, IPointerDownHandler
{
    [Header("Pengaturan Misi & Pose")]
    [Tooltip("Target jumlah tap maksimal")]
    [SerializeField] private int targetTapCount = 20;

    [Tooltip("Durasi (detik) gambar kucing berubah saat di-tap sebelum kembali ke Idle")]
    [SerializeField] private float tapPoseDuration = 0.45f;

    [Header("Asset Gambar Kucing (Opsional - Otomatis Mengikuti Image di Panel Ini)")]
    [Tooltip("Sprite kucing saat diam (Idle)")]
    [SerializeField] private Sprite idleCatSprite;

    [Tooltip("Sprite kucing saat di-tap (Meong/Kaget)")]
    [SerializeField] private Sprite tappedCatSprite;

    [Header("Warna Placeholder (Jika Sprite Belum Ada)")]
    [SerializeField] private Color idlePlaceholderColor = new Color(0.95f, 0.76f, 0.35f, 1f);
    [SerializeField] private Color tappedPlaceholderColor = new Color(1.0f, 0.42f, 0.55f, 1f);

    [Header("Referensi UI")]
    [SerializeField] private Image backgroundPanel;
    [SerializeField] private Text missionTitleText;
    [SerializeField] private Text counterText;
    [SerializeField] private Button catTargetButton;
    [SerializeField] private Image catImage;
    [SerializeField] private Text catPlaceholderText;
    [SerializeField] private Text statusHintText;

    private int currentTaps = 0;
    private float tapPoseTimer = 0f;
    private bool isShowingTapPose = false;
    private bool missionCompleted = false;
    private string cachedCustomMissionTitle;
    private string cachedCustomHintText;
    private string cachedCustomIdleButtonText;
    private Vector3 cachedCustomBaseCatScale = Vector3.one;
    private bool hasCachedCustomTexts = false;

    public Action<float> OnConsciousnessReward;

    public void AutoBindExistingUI()
    {
        if (backgroundPanel == null) backgroundPanel = GetComponent<Image>();

        if (missionTitleText == null)
        {
            Transform t = transform.Find("Mission_Title");
            if (t != null) missionTitleText = t.GetComponent<Text>();
        }

        if (counterText == null)
        {
            Transform t = transform.Find("Tap_Counter");
            if (t != null) counterText = t.GetComponent<Text>();
        }

        if (statusHintText == null)
        {
            Transform t = transform.Find("Hint_Text");
            if (t != null) statusHintText = t.GetComponent<Text>();
        }

        // Hapus kotak kecil lama (Cat_Interactive_Box) karena sekarang gambar kucing langsung 1 layar penuh di panel Reel_1_TapTheCat!
        RemoveLegacySmallCatBox();

        catImage = backgroundPanel;
        if (catTargetButton == null)
        {
            catTargetButton = GetComponent<Button>();
        }

        // Jika user sudah memasang sprite kucing langsung di komponen Image pada panel Reel_1_TapTheCat, simpan & kunci!
        if (backgroundPanel != null && backgroundPanel.sprite != null && !string.IsNullOrEmpty(backgroundPanel.sprite.name))
        {
            idleCatSprite = backgroundPanel.sprite;
        }

        if (!Application.isPlaying)
        {
            AutoBindCatSpritesInEditor();
            ApplyCatSpriteToHierarchyInEditMode();
        }
    }

    private void RemoveLegacySmallCatBox()
    {
        Transform oldBox = transform.Find("Cat_Interactive_Box");
        if (oldBox != null)
        {
            // Jika sebelumnya gambar kucing masih di kotak kecil dan panel utama belum ada gambarnya, pindahkan dulu ke panel utama
            Image oldImg = oldBox.GetComponent<Image>();
            if (backgroundPanel != null && backgroundPanel.sprite == null && oldImg != null && oldImg.sprite != null)
            {
                backgroundPanel.sprite = oldImg.sprite;
                backgroundPanel.color = Color.white;
            }

            if (catTargetButton != null && catTargetButton.transform == oldBox)
                catTargetButton = null;
            if (catImage != null && catImage.transform == oldBox)
                catImage = null;
            if (catPlaceholderText != null && catPlaceholderText.transform.IsChildOf(oldBox))
                catPlaceholderText = null;

            if (Application.isPlaying)
            {
                Destroy(oldBox.gameObject);
            }
            else
            {
                DestroyImmediate(oldBox.gameObject);
            }
        }
    }

    private void ApplyCatSpriteToHierarchyInEditMode()
    {
        if (backgroundPanel == null) backgroundPanel = GetComponent<Image>();
        if (backgroundPanel == null) return;

        catImage = backgroundPanel;

        if (backgroundPanel.sprite != null && !string.IsNullOrEmpty(backgroundPanel.sprite.name))
        {
            idleCatSprite = backgroundPanel.sprite;
            backgroundPanel.color = Color.white;
        }
        else if (idleCatSprite != null)
        {
            backgroundPanel.sprite = idleCatSprite;
            backgroundPanel.color = Color.white;
        }

        backgroundPanel.raycastTarget = true;
    }

    public void BuildPlaceholderUI()
    {
        AutoBindExistingUI();

        if (backgroundPanel == null)
            backgroundPanel = gameObject.AddComponent<Image>();

        catImage = backgroundPanel;
        backgroundPanel.raycastTarget = true;

        if (backgroundPanel.sprite == null && idleCatSprite != null)
        {
            backgroundPanel.sprite = idleCatSprite;
            backgroundPanel.color = Color.white;
        }

        if (missionTitleText != null && counterText != null)
            return;

        if (missionTitleText == null)
        {
            missionTitleText = PhoneUIHelper.CreateText(
                "Mission_Title",
                transform,
                "🐱 MISI: TAP KUCING 20 KALI!",
                new Color(1f, 0.88f, 0.35f),
                new Vector2(0.06f, 0.80f),
                new Vector2(0.94f, 0.91f),
                TextAnchor.MiddleCenter,
                95
            );
        }

        if (counterText == null)
        {
            counterText = PhoneUIHelper.CreateText(
                "Tap_Counter",
                transform,
                "0 / 20 TAP",
                Color.white,
                new Vector2(0.1f, 0.69f),
                new Vector2(0.9f, 0.79f),
                TextAnchor.MiddleCenter,
                115
            );
        }

        if (statusHintText == null)
        {
            statusHintText = PhoneUIHelper.CreateText(
                "Hint_Text",
                transform,
                "Ketuk kucing cepat-cepat!",
                new Color(0.8f, 0.8f, 0.9f),
                new Vector2(0.08f, 0.08f),
                new Vector2(0.92f, 0.20f),
                TextAnchor.MiddleCenter,
                70,
                FontStyle.Normal
            );
        }
    }

    private void AutoBindCatSpritesInEditor()
    {
#if UNITY_EDITOR
        if (idleCatSprite == null)
        {
            idleCatSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprite/Ingame/KONTEN 1.png");
        }
#endif
    }

    private void OnValidate()
    {
        AutoBindCatSpritesInEditor();
        AutoBindExistingUI();
    }

    private void Awake()
    {
        AutoBindCatSpritesInEditor();
        BuildPlaceholderUI();
        CacheHierarchyCustomTexts();
        BindButtonEvents();
    }

    private void CacheHierarchyCustomTexts()
    {
        if (hasCachedCustomTexts) return;

        if (missionTitleText != null && !string.IsNullOrEmpty(missionTitleText.text))
            cachedCustomMissionTitle = missionTitleText.text;
        if (statusHintText != null && !string.IsNullOrEmpty(statusHintText.text))
            cachedCustomHintText = statusHintText.text;
        if (catPlaceholderText != null)
            cachedCustomIdleButtonText = catPlaceholderText.text;
        if (catImage != null)
        {
            cachedCustomBaseCatScale = catImage.rectTransform.localScale;
            if (cachedCustomBaseCatScale.sqrMagnitude < 0.001f)
                cachedCustomBaseCatScale = Vector3.one;
        }

        hasCachedCustomTexts = true;
    }

    private void BindButtonEvents()
    {
        if (catTargetButton != null)
        {
            catTargetButton.onClick.RemoveAllListeners();
            catTargetButton.onClick.AddListener(HandleCatTapped);
        }
    }

    public void ResetMinigame()
    {
        BuildPlaceholderUI();
        CacheHierarchyCustomTexts();
        BindButtonEvents();

        currentTaps = 0;
        tapPoseTimer = 0f;
        isShowingTapPose = false;
        missionCompleted = false;

        SetCatVisualState(false);
        UpdateMissionText();
    }

    private void Update()
    {
        if (isShowingTapPose)
        {
            tapPoseTimer -= Time.deltaTime;
            if (tapPoseTimer <= 0f)
            {
                // Waktu habis sejak tap terakhir -> Kembali ke gambar Idle
                isShowingTapPose = false;
                SetCatVisualState(false);
            }
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        // Jika tidak ada komponen Button terpisah pada panel ini, klik langsung di mana saja pada panel gambar kucing akan langsung mentrigger Tap!
        if (catTargetButton == null)
        {
            HandleCatTapped();
        }
    }

    public void HandleCatTapped()
    {
        // Layar / Kucing TETAP bereaksi setiap kali di-tap meskipun sudah mencapai 20!
        tapPoseTimer = tapPoseDuration;
        isShowingTapPose = true;
        SetCatVisualState(true);

        // Jika sudah mencapai 20, jangan dihitung lagi dan jangan tambah kesadaran lagi
        if (currentTaps >= targetTapCount)
        {
            return;
        }

        currentTaps++;
        // Skala Max 100 (Ngantuk di 60): +0.8 per tap (20 tap = +16) + Bonus Selesai +25 (Total 1 Reel = +41 Poin)
        OnConsciousnessReward?.Invoke(0.8f);

        if (!missionCompleted && currentTaps >= targetTapCount)
        {
            missionCompleted = true;
            OnConsciousnessReward?.Invoke(25.0f);
            Debug.Log("<color=lime>[Tap the Cat]</color> Misi 20 Tap Selesai! Bonus dopamin +25.");
        }

        UpdateMissionText();
    }

    private void SetCatVisualState(bool tappedPose)
    {
        Image targetImg = backgroundPanel != null ? backgroundPanel : catImage;
        if (targetImg == null) return;

        if (tappedPose)
        {
            // Jika user sudah pasang gambar kucing sendiri di panel, prioritaskan gambar itu sebagai idleCatSprite
            if (targetImg.sprite != null && idleCatSprite == null)
            {
                idleCatSprite = targetImg.sprite;
            }

            Sprite activeTapSprite = tappedCatSprite != null ? tappedCatSprite : idleCatSprite;
            if (activeTapSprite != null)
            {
                targetImg.sprite = activeTapSprite;
                targetImg.color = Color.white;
            }
            else
            {
                targetImg.color = tappedPlaceholderColor;
            }

            if (catPlaceholderText != null)
            {
                catPlaceholderText.text = activeTapSprite != null
                    ? ""
                    : "(=✧ω✧=)\n\nMEONG!! [TAP!]\n💥✨";
            }
        }
        else
        {
            if (idleCatSprite != null)
            {
                targetImg.sprite = idleCatSprite;
                targetImg.color = Color.white;
            }
            else if (targetImg.sprite == null)
            {
                targetImg.color = idlePlaceholderColor;
            }

            if (catPlaceholderText != null)
            {
                catPlaceholderText.text = idleCatSprite != null
                    ? ""
                    : (cachedCustomIdleButtonText != null
                        ? cachedCustomIdleButtonText
                        : "(=^･ω･^=)\n\n[ KUCING IDLE ]\nTAP AKU!");
            }
        }
    }

    private void UpdateMissionText()
    {
        if (missionTitleText != null)
        {
            missionTitleText.text = !string.IsNullOrEmpty(cachedCustomMissionTitle)
                ? cachedCustomMissionTitle
                : $"🐱 MISI: TAP KUCING {targetTapCount} KALI!";
        }

        if (statusHintText != null)
        {
            statusHintText.text = !string.IsNullOrEmpty(cachedCustomHintText)
                ? cachedCustomHintText
                : "Ketuk kucing cepat-cepat!";
        }

        if (counterText != null)
        {
            if (missionCompleted)
            {
                counterText.text = $"✅ SELESAI! ({targetTapCount} / {targetTapCount})";
                counterText.color = new Color(0.3f, 1f, 0.5f);
            }
            else
            {
                counterText.text = $"{currentTaps} / {targetTapCount} TAP";
                counterText.color = Color.white;
            }
        }
    }
}
