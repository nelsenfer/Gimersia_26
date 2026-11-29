using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Mengelola Core Loop Permainan sesuai GDD:
/// - Meteran Kesadaran (0 - 100), turun pasif -1 poin/detik.
/// - Efek Ngantuk Menyiksa:
///   1) Kelopak mata berat bertahap (< 50%) + Microsleep acak menutup rapat lalu tersentak (< 30%).
///   2) Head Nodding pada kamera: kepala perlahan terkulai ke bawah/miring lalu tersentak kaget naik kembali.
/// - Tertidur (0 selama 5 detik berturut-turut) -> Game Over.
/// - 3 Nyawa & Rem Mendadak: Tabrakan mengurangi 1 nyawa (atau 2 jika Kritis < 20) + bonus +40 Kesadaran.
/// - Jarak Tempuh: Menghitung mundur KM menuju 0 KM (Kondisi Menang).
/// </summary>
public class ConsciousnessManager : MonoBehaviour
{
    public static ConsciousnessManager Instance { get; private set; }

    [Header("Pengaturan Kesadaran 2 Zona (Skala 0 - 100, Ngantuk di 60)")]
    [SerializeField] private float maxConsciousness = 100f;
    [SerializeField] private float startingConsciousness = 100f;
    [Tooltip("Penurunan kesadaran saat masih di Zona Segar (> 60): Turun CEPAT (-6/detik) agar pemain cepat merasakan ngantuk")]
    [SerializeField] private float freshZoneDrainPerSecond = 6.0f;
    [Tooltip("Penurunan kesadaran saat sudah di Zona Ngantuk (<= 60): Turun LAMBAT (-2/detik) agar pemain sering merasakan ngantuk tapi tidak gampang mati ketiduran")]
    [SerializeField] private float drowsyZoneDrainPerSecond = 2.0f;
    [Tooltip("Batas kesadaran kritis (penalti tabrakan jadi 2 nyawa & bunyi detak jantung)")]
    [SerializeField] private float criticalThreshold = 25f;
    [Tooltip("Durasi kesadaran 0 sebelum tertidur (Game Over)")]
    [SerializeField] private float sleepGameOverDelay = 5.0f;

    [Header("Efek Ngantuk 1: Kelopak Mata & Microsleep")]
    [Tooltip("Kesadaran di bawah nilai ini kelopak mata mulai terasa berat (Default: 60)")]
    [SerializeField] private float drowsyStartThreshold = 60f;
    [Tooltip("Kesadaran di bawah nilai ini mulai terjadi Microsleep (mata menutup rapat sesaat)")]
    [SerializeField] private float microsleepThreshold = 32f;
    [SerializeField] private float minMicrosleepDuration = 0.35f;
    [SerializeField] private float maxMicrosleepDuration = 0.75f;
    [SerializeField] private float minMicrosleepCooldown = 1.8f;
    [SerializeField] private float maxMicrosleepCooldown = 4.2f;

    [Header("Efek Ngantuk 2: Kepala Terkulai (Head Nodding)")]
    [Tooltip("Transform Pivot Kepala (otomatis dibuat tepat di posisi mata Main Camera)")]
    [SerializeField] private Transform headPivotTransform;
    [Tooltip("Kesadaran di bawah nilai ini kepala mulai terkulai (Default: 60)")]
    [SerializeField] private float headNodStartThreshold = 60f;
    [Tooltip("Sudut maksimal kepala menunduk ke bawah (derajat)")]
    [SerializeField] private float maxNodPitchAngle = 7f;
    [Tooltip("Sudut maksimal kepala miring ke samping (derajat)")]
    [SerializeField] private float maxNodRollAngle = 3.5f;

    [Header("Efek Ngantuk 3: Blur & Vignette (URP Global Volume)")]
    [SerializeField] private float blurStartThreshold = 60f;
    [SerializeField] private float maxBlurRadius = 1.25f;
    [SerializeField] private float maxVignetteIntensity = 0.68f;

    [Header("Pengaturan Nyawa & Tabrakan")]
    [SerializeField] private int maxLives = 3;
    [Tooltip("Lonjakan kesadaran saat kaget/rem mendadak menabrak")]
    [SerializeField] private float crashAdrenalineBonus = 40f;

    [Header("Pengaturan Level & Progresi (Level 1 - 3)")]
    [Tooltip("Level saat ini (1 = 1.5 KM & 2 Minigame, 2 = 3.0 KM & 4 Minigame + Iklan, 3 = 5.0 KM + Iklan + Chat Istri setelah 3 KM)")]
    [Range(1, 3)]
    [SerializeField] private int currentLevel = 1;
    [SerializeField] private float level1DistanceKm = 1.5f;
    [SerializeField] private float level2DistanceKm = 3.0f;
    [SerializeField] private float level3DistanceKm = 5.0f;
    [Tooltip("Jarak tempuh (KM) di Level 3 sebelum Event Chat Istri muncul (default: setelah menempuh 3.0 KM)")]
    [SerializeField] private float level3WifeChatTriggerTraveledKm = 3.0f;

    [Header("Pengaturan Jarak Tempuh (Win Condition)")]
    [SerializeField] private float startingDistanceKm = 1.5f;
    [Tooltip("Kecepatan pengurangan jarak tempuh (KM per detik)")]
    [SerializeField] private float distanceSpeedKmPerSec = 0.025f;

    [Header("Referensi HUD (Otomatis dibuat jika kosong)")]
    [SerializeField] private RectTransform consciousnessFillRect;
    [SerializeField] private Image consciousnessFillImage;
    [SerializeField] private Text consciousnessLabelText;
    [SerializeField] private Text livesText;
    [SerializeField] private Text distanceText;
    [SerializeField] private Image screenDimImage;
    [SerializeField] private RectTransform topEyelidRect;
    [SerializeField] private RectTransform bottomEyelidRect;
    [SerializeField] private Text sleepWarningText;
    [SerializeField] private GameObject endGamePanel;
    [SerializeField] private Text endGameTitleText;
    [SerializeField] private Text endGameDetailText;
    [SerializeField] private Button restartButton;
    [SerializeField] private Text restartButtonLabel;
    [SerializeField] private Button homeButton;
    [SerializeField] private Text homeButtonLabel;
    [SerializeField] private Button nextLevelButton;
    [SerializeField] private Text nextLevelButtonLabel;

    [Header("Font Utama Game (Otomatis Terisi Dimbo Regular)")]
    [SerializeField] private Font customGameFont;
    [SerializeField] private TMPro.TMP_FontAsset customGameTmpFont;

    [Header("Asset Gambar UI HUD & End Screen (Otomatis Terisi dari Assets/Sprite/ui)")]
    [SerializeField] private Sprite energyBarFrameSprite;   // CANVAS ENERGY BAR.png
    [SerializeField] private Sprite energyBarFillSprite;    // ENERGY BAR.png
    [SerializeField] private Sprite heartIconSprite;        // HEART.png
    [SerializeField] private Sprite kmBarFrameSprite;       // CANVAS BAR KM.png
    [SerializeField] private Sprite kmBarFillSprite;        // BAR KM.png
    [SerializeField] private Sprite pauseIdleSprite;        // PAUSE.png
    [SerializeField] private Sprite pauseHoverOrPlaySprite; // PAUSE 2.png
    [SerializeField] private Sprite levelCompleteTitleSprite; // YOU WIN.png
    [SerializeField] private Sprite youLoseTitleSprite;       // YOU LOSE.png
    [SerializeField] private Sprite winLightGlowSprite;       // LIGHT_WIN.png (di belakang Title saat Win)
    [SerializeField] private Sprite loseLightGlowSprite;      // LIGHT.png (di belakang Title saat Lose)
    [SerializeField] private Sprite btnMainMenuNormalSprite;  // QUIT.png (Tombol Main Menu / Quit)
    [SerializeField] private Sprite btnMainMenuHoverSprite;   // QUIT.png
    [SerializeField] private Sprite btnNextLevelNormalSprite; // NEXT.png (Tombol Next Level)
    [SerializeField] private Sprite btnNextLevelHoverSprite;  // NEXT.png
    [SerializeField] private Sprite btnTryAgainNormalSprite;  // TRY AGAIN.png (Tombol Try Again)
    [SerializeField] private Sprite btnTryAgainHoverSprite;   // TRY AGAIN.png

    [Header("Catatan Peringatan / Disclaimer di Tengah Bawah (Win & Lose Screen)")]
    [Tooltip("Daftar 7 Note Umum yang muncul bergantian/acak saat Win atau Lose")]
    [TextArea(2, 3)]
    [SerializeField] private string[] generalDisclaimerNotes = new string[]
    {
        "Jangan ditiru! Mengemudi sambil bermain handphone sangat berbahaya. Ini hanya sekadar game.",
        "Peringatan: Di dunia nyata, mengantuk saat menyetir obatnya tidur di rest area, bukan scroll Reels. Utamakan keselamatan!",
        "Adegan ini hanya simulasi. Jangan pernah membuka HP saat berkendara demi keselamatanmu dan keluarga yang menunggu di rumah.",
        "Ingat: Kalau di game ini nabrak masih bisa pencet 'Try Again', kalau di dunia nyata tidak bakal ada!",
        "Jangan ditiru di dunia nyata! Kalau ngantuk di jalan itu menepi tidur sejenak, bukan malah mengerjakan soal MTK.",
        "Kucing di Reels memang lucu, tapi keluarga di rumah jauh lebih nungguin kamu pulang dengan selamat.",
        "Kalo tiba-tiba di jalan nemu kapal bajak laut lebih baik menepi istirahat, sepertinya kamu mulai berhalusinasi."
    };

    [Tooltip("Note Khusus ke-8 jika Kalah (Lose) saat sedang berinteraksi / mendapat Chat Istri")]
    [TextArea(2, 3)]
    [SerializeField] private string wifeChatLoseDisclaimerNote = "Lebih baik telat balas chat istri karena fokus nyetir, daripada nggak bisa pulang sama sekali.";

    [SerializeField] private Text endGameBottomNoteText;

    [Header("Asset Gambar Settings / Pause Panel (Identik dengan SettingsPanel Main Menu)")]
    [SerializeField] private Sprite settingsPanelBgSprite;    // CANVAS SETTINGS.png
    [SerializeField] private Sprite settingsSoundFrameSprite; // CANVAS SOUND.png
    [SerializeField] private Sprite settingsSoundFillSprite;  // BAR SOUND.png
    [SerializeField] private Sprite settingsMusicFrameSprite; // CANVAS MUSIC.png
    [SerializeField] private Sprite settingsMusicFillSprite;  // BAR MUSIC.png
    [SerializeField] private Sprite settingsCloseBtnSprite;   // TETOT.png

    [SerializeField] private GameObject pauseSettingsPanel;
    [SerializeField] private Button pauseCloseResumeButton;
    [SerializeField] private Button pauseMainMenuButton;
    [SerializeField] private Button pauseTryAgainButton;

    [Header("Panel Tutorial Cara Bermain (3 Halaman: Setir Kiri, HP Kanan, Info Bar HUD)")]
    [Tooltip("Jika aktif, panel Tutorial otomatis terbuka saat memulai Level 1")]
    [SerializeField] private bool showTutorialOnLevel1Start = true;
    [Tooltip("Background hijau bergaris putih untuk Tutorial (CANVAS TUTORIAL.png / CANVAS SETTINGS.png)")]
    [SerializeField] private Sprite tutorialPanelBgSprite;
    [Tooltip("Ikon tombol halaman 1, 2, 3 (Otomatis terisi dari UI Level/1.png, 2.png, 3.png)")]
    [SerializeField] private Sprite[] tutorialPageNumberSprites = new Sprite[3];
    [Tooltip("Slot Screenshot untuk Halaman 1 (Setir Kiri), Halaman 2 (HP Kanan), dan Halaman 3 (Info Bar HUD). Tinggal drag & drop gambar screenshot ke sini!")]
    [SerializeField] private Sprite[] tutorialSlideScreenshots = new Sprite[3];
    [SerializeField] private string[] tutorialSlideTitles = new string[3]
    {
        "1. KONTROL SETIR (AREA KIRI)",
        "2. KONTROL SMARTPHONE (AREA KANAN)",
        "3. INFORMASI BAR & INDIKATOR"
    };
    [TextArea(2, 4)]
    [SerializeField] private string[] tutorialSlideDescriptions = new string[3]
    {
        "Arahkan kursor mouse ke Setir di Area Kiri, lalu Klik Kiri Tahan & Geser (Drag) ke Kiri atau Kanan untuk memutar setir dan berpindah jalur menghindari kendaraan di depan.",
        "Tekan Klik Kanan Mouse untuk Mengangkat / Menurunkan HP. Gunakan Klik Kiri di layar HP untuk membuka kunci Sidik Jari (Tahan 2 Detik), memainkan Minigame, dan Tarik (Swipe) ke Atas untuk mengganti Reels.",
        "• Bar Petir (Kiri Atas): Kesadaranmu yang terus turun; isi kembali dengan bermain HP sebelum matamu tertutup!\n• Ikon Hati (Kiri Atas): Sisa nyawa jika menabrak kendaraan.\n• Bar Vertikal (Kanan): Progres jarak perjalananmu sampai ke rumah!"
    };

    [SerializeField] private GameObject tutorialPanel;
    [SerializeField] private Text tutorialTitleText;
    [SerializeField] private Image tutorialScreenshotImage;
    [SerializeField] private Text tutorialPlaceholderHintText;
    [SerializeField] private Text tutorialDescriptionText;
    [SerializeField] private Button tutorialNextButton;
    [SerializeField] private Button tutorialCloseButton;
    [SerializeField] private Button[] tutorialPageButtons = new Button[3];
    private int currentTutorialPageIndex = 0;
    private bool isTutorialOpen = false;

    [SerializeField] private Image[] heartIconImages = new Image[3];
    [SerializeField] private Image endGameTitleLightImage;
    [SerializeField] private Image endGameTitleBannerImage;
    [SerializeField] private Button pauseHudButton;
    [SerializeField] private Image pauseHudButtonImage;
    [SerializeField] private RectTransform distanceBarFillRect;
    [SerializeField] private Image distanceBarFillImage;
    private bool isGamePausedByHud = false;

    // Key level yang dikirim dari MainMenuController melalui PlayerPrefs.
    private const string SelectedLevelKey = "SelectedLevel";
    private const string HighestUnlockedLevelKey = "HighestUnlockedLevel";

    // Override hanya digunakan untuk Restart Level dan Next Level.
    private static int pendingLevelOverride = -1;

    private float currentConsciousness;
    private int currentLives;
    private float remainingDistanceKm;
    private float zeroConsciousnessTimer;
    private bool isGameEnded = false;
    private bool wifeChatMilestoneTriggered = false;
    private PhoneFeedScrollController phoneController;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticLevelOverride()
    {
        pendingLevelOverride = -1;
    }

    // State Microsleep
    private bool isMicrosleeping = false;
    private float microsleepTimer = 0f;
    private float nextMicrosleepCountdown = 2.5f;
    private float currentEyelidCoverage = 0f;

    // State Head Nodding
    private Quaternion initialHeadRotation;
    private bool hasHeadPivot = false;
    private float currentNodPitch = 0f;
    private float currentNodRoll = 0f;
    private float targetNodRollSign = 1f;
    private bool isSnappingHeadUp = false;
    private float headSnapCooldown = 1.5f;

    // State Blur & Vignette URP
    private DepthOfField dofEffect;
    private Vignette vignetteEffect;
    private float baseVignetteIntensity = 0.44f;

    public float CurrentConsciousness => currentConsciousness;
    public float MaxConsciousness => Mathf.Max(1f, maxConsciousness);
    public float DrowsyThreshold => drowsyStartThreshold;
    public float CriticalThreshold => criticalThreshold;
    public int CurrentLives => currentLives;
    public bool IsGameEnded => isGameEnded;
    public bool IsGamePaused => isGamePausedByHud || isTutorialOpen;
    public int CurrentLevel => Mathf.Clamp(currentLevel, 1, 3);

    private void AutoBindUISpritesInEditor()
    {
#if UNITY_EDITOR
        // Pastikan semua PNG di folder Assets/Sprite/ui/ sudah berformat Sprite (2D and UI)
        string[] uiFolders = new string[] { "Assets/Sprite" };
        string[] guids = UnityEditor.AssetDatabase.FindAssets("t:Texture2D", uiFolders);
        for (int i = 0; i < guids.Length; i++)
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
            if (string.IsNullOrEmpty(path)) continue;
            UnityEditor.TextureImporter imp = UnityEditor.AssetImporter.GetAtPath(path) as UnityEditor.TextureImporter;
            if (imp != null && (imp.textureType != UnityEditor.TextureImporterType.Sprite || imp.spriteImportMode == UnityEditor.SpriteImportMode.None))
            {
                imp.textureType = UnityEditor.TextureImporterType.Sprite;
                imp.spriteImportMode = UnityEditor.SpriteImportMode.Single;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.SaveAndReimport();
            }
        }

        if (customGameFont == null)
            customGameFont = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Asset fix/font/Dimbo Regular.ttf");
        if (customGameTmpFont == null)
            customGameTmpFont = UnityEditor.AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/Asset fix/font/Dimbo Regular SDF.asset");

        if (energyBarFrameSprite == null)
            energyBarFrameSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprite/ui/ui ingame/CANVAS ENERGY BAR.png");
        if (energyBarFillSprite == null)
            energyBarFillSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprite/ui/ui ingame/ENERGY BAR.png");
        if (heartIconSprite == null)
            heartIconSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprite/ui/ui ingame/HEART.png");
        if (kmBarFrameSprite == null)
            kmBarFrameSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprite/ui/ui ingame/CANVAS BAR KM.png");
        if (kmBarFillSprite == null)
            kmBarFillSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprite/ui/ui ingame/BAR KM.png");
        if (pauseIdleSprite == null)
            pauseIdleSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprite/ui/ui ingame/PAUSE.png");
        if (pauseHoverOrPlaySprite == null)
            pauseHoverOrPlaySprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprite/ui/ui ingame/PAUSE 2.png");

        // Otomatis pasang sprite terbaru dari Assets/Sprite/ui/New folder/
        Sprite newYouWin = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprite/ui/New folder/YOU WIN.png");
        if (newYouWin != null) levelCompleteTitleSprite = newYouWin;

        Sprite newYouLose = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprite/ui/New folder/YOU LOSE.png");
        if (newYouLose != null) youLoseTitleSprite = newYouLose;

        Sprite newLightWin = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprite/ui/New folder/LIGHT_WIN.png");
        if (newLightWin != null) winLightGlowSprite = newLightWin;

        Sprite newLightLose = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprite/ui/New folder/LIGHT.png");
        if (newLightLose != null) loseLightGlowSprite = newLightLose;

        Sprite newQuitBtn = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprite/ui/New folder/QUIT.png");
        if (newQuitBtn != null)
        {
            btnMainMenuNormalSprite = newQuitBtn;
            btnMainMenuHoverSprite = newQuitBtn;
        }

        Sprite newNextBtn = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprite/ui/New folder/NEXT.png");
        if (newNextBtn != null)
        {
            btnNextLevelNormalSprite = newNextBtn;
            btnNextLevelHoverSprite = newNextBtn;
        }

        Sprite newTryAgainBtn = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprite/ui/New folder/TRY AGAIN.png");
        if (newTryAgainBtn != null)
        {
            btnTryAgainNormalSprite = newTryAgainBtn;
            btnTryAgainHoverSprite = newTryAgainBtn;
        }

        if (settingsPanelBgSprite == null)
            settingsPanelBgSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Asset fix/Button dan UI/Main Menu Button/Settings/CANVAS SETTINGS.png");
        if (settingsSoundFrameSprite == null)
            settingsSoundFrameSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Asset fix/Button dan UI/Main Menu Button/Settings/CANVAS SOUND.png");
        if (settingsSoundFillSprite == null)
            settingsSoundFillSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Asset fix/Button dan UI/Main Menu Button/Settings/BAR SOUND.png");
        if (settingsMusicFrameSprite == null)
            settingsMusicFrameSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Asset fix/Button dan UI/Main Menu Button/Settings/CANVAS MUSIC.png");
        if (settingsMusicFillSprite == null)
            settingsMusicFillSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Asset fix/Button dan UI/Main Menu Button/Settings/BAR MUSIC.png");
        if (settingsCloseBtnSprite == null)
            settingsCloseBtnSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Asset fix/Button dan UI/Main Menu Button/Settings/TETOT.png");

        if (tutorialPanelBgSprite == null)
        {
            tutorialPanelBgSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprite/ui/New folder/CANVAS TUTORIAL.png");
            if (tutorialPanelBgSprite == null)
                tutorialPanelBgSprite = settingsPanelBgSprite;
        }

        if (tutorialPageNumberSprites == null || tutorialPageNumberSprites.Length != 3)
            tutorialPageNumberSprites = new Sprite[3];

        for (int i = 0; i < 3; i++)
        {
            if (tutorialPageNumberSprites[i] == null)
            {
                tutorialPageNumberSprites[i] = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Asset fix/Button dan UI/Main Menu Button/UI Level/{i + 1}.png");
            }
        }

        if (tutorialSlideScreenshots == null || tutorialSlideScreenshots.Length != 3)
            tutorialSlideScreenshots = new Sprite[3];

        for (int i = 0; i < 3; i++)
        {
            if (tutorialSlideScreenshots[i] == null)
            {
                tutorialSlideScreenshots[i] = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Sprite/tutorial/{i + 1}.png");
            }
        }
#endif
        PhoneUIHelper.SetCustomDefaultFont(customGameFont, customGameTmpFont);
    }

    private void OnValidate()
    {
        UpgradeLegacyScale20ToScale100IfNeeded();
        AutoBindUISpritesInEditor();
        AutoBindUISpritesInEditor();
    }

    private void UpgradeLegacyScale20ToScale100IfNeeded()
    {
        // Jika di Inspector masih tersimpan angka skala 20 lama (Max <= 25), otomatis konversi ke skala 100 (Ngantuk di 60)
        if (maxConsciousness <= 25f)
        {
            maxConsciousness = 100f;
            startingConsciousness = 100f;
            freshZoneDrainPerSecond = 6.0f;
            drowsyZoneDrainPerSecond = 2.0f;
            criticalThreshold = 25f;
            drowsyStartThreshold = 60f;
            microsleepThreshold = 32f;
            headNodStartThreshold = 60f;
            blurStartThreshold = 60f;
            crashAdrenalineBonus = 40f;
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        UpgradeLegacyScale20ToScale100IfNeeded();
        AutoBindUISpritesInEditor();

        if (pendingLevelOverride >= 1 && pendingLevelOverride <= 3)
        {
            // Prioritaskan override untuk Restart Level atau Next Level.
            currentLevel = pendingLevelOverride;
            pendingLevelOverride = -1;
        }
        else
        {
            // Jika masuk dari Main Menu, gunakan level yang dipilih pemain.
            int selectedLevel = PlayerPrefs.GetInt(SelectedLevelKey, currentLevel);
            currentLevel = Mathf.Clamp(selectedLevel, 1, 3);
        }

        Debug.Log($"[ConsciousnessManager] Memulai Level {currentLevel}.");

        ApplyCurrentLevelSettings();
        ResetAllGameplaySystems();
        EnsureHUDCreated();
        InitHeadPivot();
        InitPostProcessingBlur();
    }

    private void ApplyCurrentLevelSettings()
    {
        switch (CurrentLevel)
        {
            case 1:
                startingDistanceKm = Mathf.Max(0.1f, level1DistanceKm);
                break;
            case 2:
                startingDistanceKm = Mathf.Max(0.1f, level2DistanceKm);
                break;
            case 3:
                startingDistanceKm = Mathf.Max(0.1f, level3DistanceKm);
                break;
        }
    }

    private void InitHeadPivot()
    {
        if (headPivotTransform == null)
        {
            if (Camera.main != null && Camera.main.transform.parent != null && Camera.main.transform.parent.name.Contains("Pivot"))
            {
                headPivotTransform = Camera.main.transform.parent;
            }
            else if (Camera.main != null)
            {
                headPivotTransform = Camera.main.transform;
            }
        }

        // PENTING: Jika CameraPivot di scene masih memakai offset lama / scale non-uniform (1.8, 1, 3.5),
        // auto-align tepat ke posisi mata kamera agar pivot point-nya pas di lensa (tidak mengorbit lingkaran).
        if (headPivotTransform != null && Camera.main != null && Camera.main.transform.parent == headPivotTransform)
        {
            Transform camTf = Camera.main.transform;
            if (camTf.localPosition.sqrMagnitude > 0.001f || (headPivotTransform.localScale - Vector3.one).sqrMagnitude > 0.001f)
            {
                Vector3 currentCamWorldPos = camTf.position;
                Quaternion currentCamWorldRot = camTf.rotation;

                camTf.SetParent(null, true);

                headPivotTransform.position = currentCamWorldPos;
                headPivotTransform.rotation = currentCamWorldRot;
                headPivotTransform.localScale = Vector3.one;

                camTf.SetParent(headPivotTransform, true);
                camTf.localPosition = Vector3.zero;
                camTf.localRotation = Quaternion.identity;
                camTf.localScale = Vector3.one;

                Debug.Log("<color=lime>[ConsciousnessManager]</color> Auto-aligned CameraPivot to camera eye center (Scale 1,1,1).");
            }
        }

        if (headPivotTransform != null)
        {
            initialHeadRotation = headPivotTransform.localRotation;
            hasHeadPivot = true;
        }
    }

    private void InitPostProcessingBlur()
    {
        Volume vol = FindFirstObjectByType<Volume>();
        if (vol == null || vol.profile == null) return;

        if (!vol.profile.TryGet(out dofEffect))
        {
            dofEffect = vol.profile.Add<DepthOfField>(true);
        }

        if (dofEffect != null)
        {
            dofEffect.active = true;
            dofEffect.mode.Override(DepthOfFieldMode.Gaussian);
            dofEffect.gaussianStart.Override(0f);
            dofEffect.gaussianEnd.Override(12f);
            dofEffect.gaussianMaxRadius.Override(0f);
        }

        if (vol.profile.TryGet(out vignetteEffect))
        {
            baseVignetteIntensity = vignetteEffect.intensity.value;
        }
    }

    private void Start()
    {
        ApplyCurrentLevelSettings();
        currentConsciousness = Mathf.Clamp(startingConsciousness, 0f, maxConsciousness);
        currentLives = maxLives;
        remainingDistanceKm = startingDistanceKm;
        zeroConsciousnessTimer = 0f;
        isGameEnded = false;
        wifeChatMilestoneTriggered = false;

        phoneController = FindFirstObjectByType<PhoneFeedScrollController>();
        if (phoneController != null)
        {
            phoneController.ApplyLevelRulesToPhone(CurrentLevel);
        }

        isMicrosleeping = false;
        nextMicrosleepCountdown = Random.Range(minMicrosleepCooldown, maxMicrosleepCooldown);
        currentEyelidCoverage = 0f;
        currentNodPitch = 0f;
        currentNodRoll = 0f;
        targetNodRollSign = Random.value > 0.5f ? 1f : -1f;

        if (endGamePanel != null)
            endGamePanel.SetActive(false);

        isGamePausedByHud = false;
        if (pauseSettingsPanel != null)
            pauseSettingsPanel.SetActive(false);

        EnsureTutorialPanelBuilt();
        if (showTutorialOnLevel1Start && CurrentLevel == 1)
        {
            OpenTutorialPanel(0);
        }
        else if (tutorialPanel != null)
        {
            tutorialPanel.SetActive(false);
            isTutorialOpen = false;
        }

        BindEndScreenButtons();
        BindPauseSettingsPanelButtons();
        UpdateAllHUD();
    }

    private void BindEndScreenButtons()
    {
        if (restartButton != null)
        {
            restartButton.onClick.RemoveAllListeners();
            restartButton.onClick.AddListener(RestartLevel);
        }

        if (homeButton != null)
        {
            homeButton.onClick.RemoveAllListeners();
            homeButton.onClick.AddListener(GoToHomeOrLevel1);
        }

        if (nextLevelButton != null)
        {
            nextLevelButton.onClick.RemoveAllListeners();
            nextLevelButton.onClick.AddListener(LoadNextLevel);
        }
    }

    private void Update()
    {
        if (isGameEnded) return;

        // 1. Sistem Kesadaran 2 Zona yang Simpel & Konsisten:
        //    - Di Zona Segar (> drowsyStartThreshold = 60): Turun CEPAT (-6/detik) agar pemain cepat masuk fase ngantuk.
        //    - Di Zona Ngantuk (<= drowsyStartThreshold = 60): Turun LAMBAT (-2/detik) agar pemain sering merasakan efek ngantuk tapi punya waktu panjang (30 detik) sebelum tertidur!
        float activeDrainRate = currentConsciousness > drowsyStartThreshold
            ? freshZoneDrainPerSecond
            : drowsyZoneDrainPerSecond;

        currentConsciousness = Mathf.Max(0f, currentConsciousness - activeDrainRate * Time.deltaTime);

        // 2. Cek kondisi tertidur (0 selama 5 detik berturut-turut)
        if (currentConsciousness <= 0.01f)
        {
            currentConsciousness = 0f;
            zeroConsciousnessTimer += Time.deltaTime;

            if (zeroConsciousnessTimer >= sleepGameOverDelay)
            {
                GameplayAudioManager.PlayGameOverPanelOnly();
                TriggerGameOver("TERTIDUR DI JALAN!", "Kesadaranmu habis selama 5 detik dan kamu tertidur saat menyetir.");
                return;
            }
        }
        else
        {
            zeroConsciousnessTimer = 0f;
        }

        // 3. Hitung mundur jarak tempuh ke rumah
        remainingDistanceKm = Mathf.Max(0f, remainingDistanceKm - distanceSpeedKmPerSec * Time.deltaTime);

        // Khusus Level 3: Picu Event Chat Istri setelah menempuh 3.0 KM perjalanan (saat sisa jarak <= 2.0 KM dari 5.0 KM)
        if (!wifeChatMilestoneTriggered && CurrentLevel == 3)
        {
            float distanceTraveledKm = startingDistanceKm - remainingDistanceKm;
            if (distanceTraveledKm >= level3WifeChatTriggerTraveledKm)
            {
                wifeChatMilestoneTriggered = true;
                if (phoneController == null)
                {
                    phoneController = FindFirstObjectByType<PhoneFeedScrollController>();
                }
                if (phoneController != null)
                {
                    phoneController.TriggerWifeChatMilestoneIfEligible();
                }
            }
        }

        if (remainingDistanceKm <= 0f)
        {
            TriggerWin();
            return;
        }

        UpdateAllHUD();
        UpdateEyelidAndMicrosleep();
        UpdateHeadNodding();
        UpdateDrowsyBlurAndVignette();
    }

    public void AddConsciousness(float amount)
    {
        if (isGameEnded || amount <= 0f) return;

        currentConsciousness = Mathf.Clamp(currentConsciousness + amount, 0f, maxConsciousness);
        if (currentConsciousness > 0f)
        {
            zeroConsciousnessTimer = 0f;
        }

        // Saat dapat dopamin besar / kaget, hentikan microsleep & sentak kepala balik sadar
        if (amount >= 8f)
        {
            isMicrosleeping = false;
            isSnappingHeadUp = true;
        }

        UpdateAllHUD();
    }

    public void ReduceConsciousness(float amount)
    {
        if (isGameEnded || amount <= 0f) return;

        currentConsciousness = Mathf.Max(0f, currentConsciousness - amount);
        UpdateAllHUD();
    }

    public bool HandleCarCrash()
    {
        if (isGameEnded) return true;

        bool isCritical = currentConsciousness < criticalThreshold;
        int lifePenalty = isCritical ? 2 : 1;

        currentLives = Mathf.Max(0, currentLives - lifePenalty);

        if (currentLives <= 0)
        {
            UpdateAllHUD();
            TriggerGameOver(
                isCritical ? "TABRAKAN FATAL SAAT NGANTUK!" : "KECELAKAAN!",
                "Kesempatan rem mendadak (nyawa) kamu sudah habis."
            );
            return true;
        }

        // Efek kaget/adrenalin (+40 Kesadaran) langsung membangunkan mata & kepala
        AddConsciousness(crashAdrenalineBonus);
        UpdateAllHUD();

        Debug.Log($"<color=orange>[Rem Mendadak]</color> Nyawa berkurang {lifePenalty} (Sisa: {currentLives}/{maxLives}). Adrenalin +{crashAdrenalineBonus} Kesadaran!");
        return false;
    }

    private void TriggerGameOver(string title, string detail)
    {
        isGameEnded = true;
        StopAllGameplaySystems();

        if (currentConsciousness <= 0.01f)
        {
            SetEyelidCoverage(0.55f, 0.85f);
        }

        if (endGamePanel != null)
        {
            endGamePanel.SetActive(true);
            ConfigureEndScreenButtons(isWin: false);
            if (endGameTitleText != null && (endGameTitleBannerImage == null || youLoseTitleSprite == null))
            {
                endGameTitleText.text = title;
                endGameTitleText.color = new Color(1f, 0.35f, 0.35f);
            }
            if (endGameDetailText != null)
            {
                endGameDetailText.text = $"Level {CurrentLevel}  |  {detail}\n\nSisa Jarak: {remainingDistanceKm:F2} KM";
            }
            UpdateBottomDisclaimerNoteUI(isWin: false);
        }

        Debug.LogWarning($"[GAME OVER - LEVEL {CurrentLevel}] {title} - {detail}");
    }

    private void TriggerWin()
{
    isGameEnded = true;

    // =====================================
    // LEVEL PROGRESSION DEBUG
    // =====================================

    int completedLevel = CurrentLevel;

    int highestUnlockedLevel = PlayerPrefs.GetInt(
        HighestUnlockedLevelKey,
        1
    );

    Debug.Log(
        $"[LEVEL DEBUG] Level selesai: {completedLevel} | " +
        $"Level tertinggi sebelum update: {highestUnlockedLevel}"
    );

    if (completedLevel < 3)
    {
        int nextLevel = completedLevel + 1;

        if (nextLevel > highestUnlockedLevel)
        {
            PlayerPrefs.SetInt(
                HighestUnlockedLevelKey,
                nextLevel
            );

            Debug.Log(
                $"[Level Progression] Level {nextLevel} berhasil dibuka!"
            );
        }
        else
        {
            Debug.Log(
                $"[Level Progression] Level {nextLevel} sebenarnya sudah terbuka."
            );
        }
    }

    PlayerPrefs.Save();

    int savedHighestLevel = PlayerPrefs.GetInt(
        HighestUnlockedLevelKey,
        1
    );

    Debug.Log(
        $"[LEVEL DEBUG] HighestUnlockedLevel setelah update: {savedHighestLevel}"
    );

    // =====================================
    // WIN SCREEN
    // =====================================

    StopAllGameplaySystems();

    GameplayAudioManager.PlayWinSequence();
    SetEyelidCoverage(0f, 0f);
    ResetHeadPivot();

    if (endGamePanel != null)
    {
        endGamePanel.SetActive(true);
        ConfigureEndScreenButtons(isWin: true);

        if (endGameTitleText != null &&
            (endGameTitleBannerImage == null ||
             levelCompleteTitleSprite == null))
        {
            endGameTitleText.text = CurrentLevel < 3
                ? $"🏠 LEVEL {CurrentLevel} SELESAI!"
                : "🏠 SELAMAT SAMPAI RUMAH!";

            endGameTitleText.color = new Color(0.35f, 1f, 0.55f);
        }

        if (endGameDetailText != null)
        {
            endGameDetailText.text =
                $"Level {CurrentLevel} ({startingDistanceKm:F1} KM) berhasil dilewati!\n" +
                $"Sisa Nyawa: {currentLives}/{maxLives}";
        }

        UpdateBottomDisclaimerNoteUI(isWin: true);
    }

    Debug.Log(
        $"<color=lime>[MENANG LEVEL {CurrentLevel}]</color> " +
        $"Berhasil menyelesaikan {startingDistanceKm:F1} KM!"
    );
}
    private void UpdateBottomDisclaimerNoteUI(bool isWin)
    {
        if (endGamePanel == null) return;
        if (endGameBottomNoteText == null)
        {
            Transform noteT = endGamePanel.transform.Find("Bottom_DisclaimerNote");
            if (noteT != null) endGameBottomNoteText = noteT.GetComponent<Text>();
        }
        if (endGameBottomNoteText == null) return;

        if (phoneController == null)
        {
            phoneController = FindFirstObjectByType<PhoneFeedScrollController>();
        }

        // Kondisi khusus #8: Jika KALAH saat sedang interaksi dengan Chat Istri (notif muncul atau ruang chat sedang terbuka)
        bool lostDuringWifeChat = !isWin && phoneController != null && phoneController.IsWifeChatActiveOrOpen;
        if (lostDuringWifeChat && !string.IsNullOrEmpty(wifeChatLoseDisclaimerNote))
        {
            endGameBottomNoteText.text = wifeChatLoseDisclaimerNote;
            return;
        }

        // Kondisi umum (#1 - #7): Pilih secara acak dari ke-7 note yang sudah dikoreksi user
        if (generalDisclaimerNotes != null && generalDisclaimerNotes.Length > 0)
        {
            int idx = Random.Range(0, generalDisclaimerNotes.Length);
            string chosenNote = generalDisclaimerNotes[idx];
            if (!string.IsNullOrEmpty(chosenNote))
            {
                endGameBottomNoteText.text = chosenNote;
            }
        }
    }

    private void ConfigureEndScreenButtons(bool isWin)
    {
        EnsureEndScreenButtonsBuilt();
        BindEndScreenButtons();

        if (endGamePanel != null)
        {
            if (endGameTitleLightImage == null)
            {
                Transform lt = endGamePanel.transform.Find("Title_LightGlow");
                if (lt != null) endGameTitleLightImage = lt.GetComponent<Image>();
            }
            if (endGameTitleBannerImage == null)
            {
                Transform bt = endGamePanel.transform.Find("Title_BannerImage");
                if (bt != null) endGameTitleBannerImage = bt.GetComponent<Image>();
            }
        }

        if (endGameTitleLightImage != null)
        {
            Sprite targetLight = isWin ? winLightGlowSprite : loseLightGlowSprite;
            if (targetLight != null)
            {
                endGameTitleLightImage.gameObject.SetActive(true);
                endGameTitleLightImage.sprite = targetLight;
            }
            // Pastikan RGB selalu putih (1, 1, 1) agar warna asli LIGHT_WIN.png (kuning) dan LIGHT.png (merah) keluar murni, sambil tetap mempertahankan nilai Alpha yang diatur di Inspector!
            float currentAlpha = endGameTitleLightImage.color.a > 0.01f ? endGameTitleLightImage.color.a : 0.50f;
            endGameTitleLightImage.color = new Color(1f, 1f, 1f, currentAlpha);
        }

        if (endGameTitleBannerImage != null)
        {
            Sprite targetBanner = isWin ? levelCompleteTitleSprite : youLoseTitleSprite;
            if (targetBanner != null)
            {
                endGameTitleBannerImage.gameObject.SetActive(true);
                endGameTitleBannerImage.sprite = targetBanner;
                if (endGameTitleText != null) endGameTitleText.text = "";
            }
        }

        if (homeButton != null)
        {
            homeButton.gameObject.SetActive(true);
            ApplySpriteSwapToButton(homeButton, homeButtonLabel, btnMainMenuNormalSprite, btnMainMenuHoverSprite, "MAIN MENU");
        }

        if (isWin)
        {
            if (CurrentLevel < 3)
            {
                // Menang Level 1 atau 2 -> Tampilkan 2 tombol: [ MAIN MENU ] dan [ NEXT LEVEL ]
                if (restartButton != null) restartButton.gameObject.SetActive(false);
                if (nextLevelButton != null)
                {
                    nextLevelButton.gameObject.SetActive(true);
                    ApplySpriteSwapToButton(nextLevelButton, nextLevelButtonLabel, btnNextLevelNormalSprite, btnNextLevelHoverSprite, $"LEVEL {CurrentLevel + 1} ➔");
                }
            }
            else
            {
                // Tamat Level 3 -> Tampilkan [ MAIN MENU ] dan [ TRY AGAIN ]
                if (nextLevelButton != null) nextLevelButton.gameObject.SetActive(false);
                if (restartButton != null)
                {
                    restartButton.gameObject.SetActive(true);
                    ApplySpriteSwapToButton(restartButton, restartButtonLabel, btnTryAgainNormalSprite, btnTryAgainHoverSprite, "TRY AGAIN");
                }
            }
        }
        else
        {
            // Kalah (Game Over) -> Tampilkan [ MAIN MENU ] dan [ TRY AGAIN ]
            if (nextLevelButton != null) nextLevelButton.gameObject.SetActive(false);
            if (restartButton != null)
            {
                restartButton.gameObject.SetActive(true);
                ApplySpriteSwapToButton(restartButton, restartButtonLabel, btnTryAgainNormalSprite, btnTryAgainHoverSprite, "TRY AGAIN");
            }
        }
    }

    private static void ApplySpriteSwapToButton(Button btn, Text fallbackLabel, Sprite normalSprite, Sprite hoverAndPressedSprite, string fallbackText)
    {
        if (btn == null) return;

        Image btnImg = btn.GetComponent<Image>();
        if (normalSprite != null && btnImg != null)
        {
            // Pastikan warna Image tombol putih murni (Color.white) agar sprite asli (seperti NEXT.png hijau) tidak tertimpa tint biru/abu dari placeholder lama!
            btnImg.color = Color.white;
            btnImg.type = Image.Type.Simple;
            btnImg.preserveAspect = true;
            btnImg.sprite = normalSprite;
            btn.targetGraphic = btnImg;

            bool hasDistinctHoverSprite = hoverAndPressedSprite != null && hoverAndPressedSprite != normalSprite;
            if (hasDistinctHoverSprite)
            {
                btn.transition = Selectable.Transition.SpriteSwap;
                SpriteState st = btn.spriteState;
                st.highlightedSprite = hoverAndPressedSprite;
                st.pressedSprite = hoverAndPressedSprite;
                st.selectedSprite = hoverAndPressedSprite;
                btn.spriteState = st;
            }
            else
            {
                // Jika menggunakan 1 gambar tombol (seperti QUIT.png, NEXT.png, TRY AGAIN.png),
                // gunakan ColorTint halus: saat di-hover sedikit lebih gelap (88%), dan saat diklik sedikit lebih gelap lagi (76%)
                ApplySubtleInteractiveColorTint(btn);
            }

            if (fallbackLabel != null)
            {
                fallbackLabel.text = "";
                fallbackLabel.gameObject.SetActive(false);
            }
        }
        else
        {
            ApplySubtleInteractiveColorTint(btn);
            if (fallbackLabel != null)
            {
                fallbackLabel.gameObject.SetActive(true);
                fallbackLabel.text = fallbackText;
            }
        }
    }

    private static void ApplySubtleInteractiveColorTint(Button btn)
    {
        if (btn == null) return;

        Image btnImg = btn.GetComponent<Image>();
        if (btnImg != null) btn.targetGraphic = btnImg;

        btn.transition = Selectable.Transition.ColorTint;
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(0.88f, 0.88f, 0.88f, 1f); // Sedikit lebih gelap saat kursor di atas tombol (Hover)
        cb.pressedColor = new Color(0.76f, 0.76f, 0.76f, 1f);     // Sedikit lebih gelap saat tombol ditekan (Click)
        cb.selectedColor = Color.white;
        cb.disabledColor = new Color(0.78f, 0.78f, 0.78f, 0.5f);
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
    }

    private void StopAllGameplaySystems()
    {
        EnvironmentMover.StopEnvironment();
        TreeSpawner.StopSpawning();
        NPCSpawner.StopSpawning();
        RoadLineSpawner.StopLines();

        CarController car = FindFirstObjectByType<CarController>();
        if (car != null) car.enabled = false;
    }

    private void ResetAllGameplaySystems()
    {
        Time.timeScale = 1f;
        EnvironmentMover.ResetEnvironment();
        TreeSpawner.ResetSpawning();
        NPCSpawner.ResetSpawning();
        RoadLineSpawner.ResetLines();
    }

    public void RestartLevel()
    {
        pendingLevelOverride = CurrentLevel;
        ResetAllGameplaySystems();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void LoadNextLevel()
    {
        int nextLvl = Mathf.Clamp(CurrentLevel + 1, 1, 3);
        pendingLevelOverride = nextLvl;
        ResetAllGameplaySystems();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void GoToHomeOrLevel1()
    {
        isGamePausedByHud = false;
        ResetAllGameplaySystems();

        // Jangan membawa override Level 1 ke Main Menu.
        // Pemain harus bisa memilih level lain dari Level Selection.
        pendingLevelOverride = -1;

        if (Application.CanStreamedLevelBeLoaded("MainMenuScene"))
        {
            SceneManager.LoadScene("MainMenuScene");
            return;
        }

        int currentBuildIdx = SceneManager.GetActiveScene().buildIndex;
        if (SceneManager.sceneCountInBuildSettings > 1 && currentBuildIdx > 0)
        {
            SceneManager.LoadScene(0);
        }
        else
        {
            SceneManager.LoadScene(currentBuildIdx);
        }
    }

    private void UpdateAllHUD()
    {
        float ratio = Mathf.Clamp01(currentConsciousness / Mathf.Max(1f, maxConsciousness));

        if (consciousnessFillRect != null)
        {
            if (energyBarFillSprite != null && consciousnessFillImage != null && consciousnessFillImage.type == Image.Type.Filled)
            {
                consciousnessFillImage.fillAmount = ratio;
            }
            else if (energyBarFrameSprite == null)
            {
                consciousnessFillRect.anchorMax = new Vector2(ratio, consciousnessFillRect.anchorMax.y);
            }
        }

        if (consciousnessFillImage != null)
        {
            if (energyBarFillSprite != null)
            {
                // Jika menggunakan sprite ENERGY BAR.png biru strip, beri sedikit tint merah saat kritis agar tetap terbaca jelas
                if (currentConsciousness < criticalThreshold)
                    consciousnessFillImage.color = new Color(1.0f, 0.45f, 0.45f, 1f);
                else if (currentConsciousness < drowsyStartThreshold)
                    consciousnessFillImage.color = new Color(1.0f, 0.90f, 0.65f, 1f);
                else
                    consciousnessFillImage.color = Color.white;
            }
            else
            {
                if (currentConsciousness < criticalThreshold)
                    consciousnessFillImage.color = new Color(0.95f, 0.22f, 0.22f, 1f);
                else if (currentConsciousness < drowsyStartThreshold)
                    consciousnessFillImage.color = new Color(0.96f, 0.72f, 0.15f, 1f);
                else
                    consciousnessFillImage.color = new Color(0.20f, 0.85f, 0.45f, 1f);
            }
        }

        if (consciousnessLabelText != null)
        {
            // Hanya berupa visual bar tanpa persentase
            consciousnessLabelText.text = "";
        }

        if (heartIconImages != null && heartIconImages.Length > 0 && heartIconSprite != null)
        {
            for (int i = 0; i < heartIconImages.Length; i++)
            {
                if (heartIconImages[i] == null) continue;
                bool alive = i < currentLives;
                heartIconImages[i].color = alive
                    ? Color.white
                    : new Color(0.22f, 0.22f, 0.25f, 0.50f);
            }
            if (livesText != null)
            {
                livesText.text = "";
            }
        }
        else if (livesText != null)
        {
            string hearts = "";
            for (int i = 0; i < maxLives; i++)
            {
                hearts += (i < currentLives) ? "❤️ " : "🖤 ";
            }
            livesText.text = $"NYAWA: {hearts.Trim()}";
        }

        float distProgress = 1f - Mathf.Clamp01(remainingDistanceKm / Mathf.Max(0.01f, startingDistanceKm));
        if (distanceBarFillImage != null && kmBarFillSprite != null)
        {
            distanceBarFillImage.fillAmount = distProgress;
        }
        else if (distanceBarFillRect != null)
        {
            distanceBarFillRect.anchorMax = new Vector2(0.84f, Mathf.Lerp(0.06f, 0.94f, distProgress));
        }

        if (distanceText != null)
        {
            distanceText.text = $"{remainingDistanceKm:F2} KM";
        }

        if (sleepWarningText != null)
        {
            if (currentConsciousness <= 0.01f && !isGameEnded)
            {
                sleepWarningText.gameObject.SetActive(true);
                float timeLeft = Mathf.Max(0f, sleepGameOverDelay - zeroConsciousnessTimer);
                sleepWarningText.text = $"⚠️ MATA TERTUTUP! MAIN HP SEKARANG! ({timeLeft:F1}s)";
            }
            else if (currentConsciousness < criticalThreshold && !isGameEnded)
            {
                sleepWarningText.gameObject.SetActive(true);
                sleepWarningText.text = "⚠️ NGANTUK BERAT! CARI DOPAMIN DI HP!";
            }
            else
            {
                sleepWarningText.gameObject.SetActive(false);
            }
        }
    }

    /// <summary>
    /// Efek Ngantuk 1: Kelopak mata makin berat (< 50%) + Microsleep acak menutup rapat (< 30%).
    /// </summary>
    private void UpdateEyelidAndMicrosleep()
    {
        if (currentConsciousness >= drowsyStartThreshold)
        {
            isMicrosleeping = false;
            currentEyelidCoverage = Mathf.Lerp(currentEyelidCoverage, 0f, Time.deltaTime * 8f);
            SetEyelidCoverage(currentEyelidCoverage, 0f);
            return;
        }

        // Jika Kesadaran 0: menutup rapat bertahap selama 5 detik menuju blackout
        if (currentConsciousness <= 0.01f)
        {
            float sleepProgress = Mathf.Clamp01(zeroConsciousnessTimer / Mathf.Max(0.1f, sleepGameOverDelay));
            float struggleWave = Mathf.Sin(Time.time * 12f) * 0.015f; // Sedikit bergetar melawan kantuk
            float targetCov = Mathf.Lerp(0.36f, 0.54f, sleepProgress) + struggleWave;
            currentEyelidCoverage = Mathf.Lerp(currentEyelidCoverage, targetCov, Time.deltaTime * 8f);
            SetEyelidCoverage(currentEyelidCoverage, Mathf.Lerp(0.35f, 0.85f, sleepProgress));
            return;
        }

        // Hitung tingkat keparahan kantuk (0 di 50%, 1 di 0%)
        float drowsyFactor = 1f - (currentConsciousness / Mathf.Max(1f, drowsyStartThreshold));

        // Logika Microsleep (< 30%)
        if (currentConsciousness < microsleepThreshold)
        {
            if (isMicrosleeping)
            {
                microsleepTimer -= Time.deltaTime;
                if (microsleepTimer <= 0f)
                {
                    // Tersentak bangun dari microsleep!
                    isMicrosleeping = false;
                    isSnappingHeadUp = true;
                    float severity = 1f - (currentConsciousness / Mathf.Max(1f, microsleepThreshold));
                    nextMicrosleepCountdown = Mathf.Lerp(maxMicrosleepCooldown, minMicrosleepCooldown, severity) * Random.Range(0.75f, 1.15f);
                }
            }
            else
            {
                nextMicrosleepCountdown -= Time.deltaTime;
                if (nextMicrosleepCountdown <= 0f)
                {
                    // Tiba-tiba mata menutup rapat sesaat!
                    isMicrosleeping = true;
                    float severity = 1f - (currentConsciousness / Mathf.Max(1f, microsleepThreshold));
                    microsleepTimer = Mathf.Lerp(minMicrosleepDuration, maxMicrosleepDuration, severity);
                }
            }
        }
        else
        {
            isMicrosleeping = false;
        }

        float targetCoverage;
        float targetDim;

        if (isMicrosleeping)
        {
            // Mata menutup rapat (gelap hampir total 95-100%)
            targetCoverage = 0.51f;
            targetDim = 0.65f;
            currentEyelidCoverage = Mathf.Lerp(currentEyelidCoverage, targetCoverage, Time.deltaTime * 12f);
        }
        else
        {
            // Kelopak mata terasa berat + kedipan lambat tidak teratur
            float baseWeight = Mathf.Lerp(0.04f, 0.24f, drowsyFactor);
            float heavyBlink = Mathf.Pow((Mathf.Sin(Time.time * 2.4f) + 1f) * 0.5f, 2.5f) * Mathf.Lerp(0.05f, 0.14f, drowsyFactor);
            targetCoverage = baseWeight + heavyBlink;
            targetDim = drowsyFactor * 0.28f;

            // Tersentak terbuka lebih cepat saat baru bangun
            currentEyelidCoverage = Mathf.Lerp(currentEyelidCoverage, targetCoverage, Time.deltaTime * 10f);
        }

        SetEyelidCoverage(currentEyelidCoverage, targetDim);
    }

    /// <summary>
    /// Efek Ngantuk 2: Kepala perlahan terkulai ke bawah/miring, lalu tersentak kaget ke atas.
    /// </summary>
    private void UpdateHeadNodding()
    {
        if (!hasHeadPivot || headPivotTransform == null) return;

        if (currentConsciousness >= headNodStartThreshold)
        {
            currentNodPitch = Mathf.Lerp(currentNodPitch, 0f, Time.deltaTime * 8f);
            currentNodRoll = Mathf.Lerp(currentNodRoll, 0f, Time.deltaTime * 8f);
            headPivotTransform.localRotation = initialHeadRotation * Quaternion.Euler(currentNodPitch, 0f, currentNodRoll);
            return;
        }

        float nodSeverity = 1f - (currentConsciousness / Mathf.Max(1f, headNodStartThreshold));

        if (isSnappingHeadUp)
        {
            // Kepala tersentak kaget naik dengan cepat
            currentNodPitch = Mathf.Lerp(currentNodPitch, 0f, Time.deltaTime * 18f);
            currentNodRoll = Mathf.Lerp(currentNodRoll, 0f, Time.deltaTime * 18f);

            if (Mathf.Abs(currentNodPitch) < 0.6f)
            {
                isSnappingHeadUp = false;
                targetNodRollSign = Random.value > 0.5f ? 1f : -1f;
                headSnapCooldown = Mathf.Lerp(2.2f, 0.8f, nodSeverity) * Random.Range(0.8f, 1.3f);
            }
        }
        else
        {
            headSnapCooldown -= Time.deltaTime;
            if (headSnapCooldown <= 0f)
            {
                // Kepala perlahan terkulai jatuh ke bawah & miring
                float fallSpeed = Mathf.Lerp(2.5f, 7.5f, nodSeverity);
                float maxPitchThisState = maxNodPitchAngle * Mathf.Lerp(0.45f, 1.0f, nodSeverity);
                float maxRollThisState = maxNodRollAngle * Mathf.Lerp(0.4f, 1.0f, nodSeverity) * targetNodRollSign;

                currentNodPitch = Mathf.MoveTowards(currentNodPitch, maxPitchThisState, fallSpeed * Time.deltaTime);
                currentNodRoll = Mathf.MoveTowards(currentNodRoll, maxRollThisState, fallSpeed * 0.45f * Time.deltaTime);

                // Jika kepala sudah jatuh terlalu dalam -> tersentak kaget naik kembali!
                if (currentNodPitch >= maxPitchThisState - 0.3f)
                {
                    isSnappingHeadUp = true;
                }
            }
        }

        headPivotTransform.localRotation = initialHeadRotation * Quaternion.Euler(currentNodPitch, 0f, currentNodRoll);
    }

    private void ResetHeadPivot()
    {
        if (hasHeadPivot && headPivotTransform != null)
        {
            headPivotTransform.localRotation = initialHeadRotation;
        }
    }

    /// <summary>
    /// Efek Ngantuk 3: Blur (Depth of Field Gaussian) & Vignette menyempit pada URP Global Volume.
    /// </summary>
    private void UpdateDrowsyBlurAndVignette()
    {
        float drowsyFactor = currentConsciousness < blurStartThreshold
            ? 1f - (currentConsciousness / Mathf.Max(1f, blurStartThreshold))
            : 0f;

        if (dofEffect != null)
        {
            float targetBlur = drowsyFactor * maxBlurRadius;
            if (isMicrosleeping) targetBlur = Mathf.Max(targetBlur, maxBlurRadius * 1.15f);

            dofEffect.gaussianMaxRadius.value = Mathf.Lerp(
                dofEffect.gaussianMaxRadius.value,
                targetBlur,
                Time.deltaTime * 6f
            );
        }

        if (vignetteEffect != null)
        {
            float targetVignette = Mathf.Lerp(baseVignetteIntensity, maxVignetteIntensity, drowsyFactor);
            if (isMicrosleeping) targetVignette = Mathf.Max(targetVignette, 0.78f);

            vignetteEffect.intensity.value = Mathf.Lerp(
                vignetteEffect.intensity.value,
                targetVignette,
                Time.deltaTime * 6f
            );
        }
    }

    private void SetEyelidCoverage(float ratioPerSide, float dimAlpha)
    {
        ratioPerSide = Mathf.Clamp(ratioPerSide, 0f, 0.55f);

        if (topEyelidRect != null)
        {
            topEyelidRect.anchorMin = new Vector2(0f, 1f - ratioPerSide);
            topEyelidRect.anchorMax = new Vector2(1f, 1f);
        }

        if (bottomEyelidRect != null)
        {
            bottomEyelidRect.anchorMin = new Vector2(0f, 0f);
            bottomEyelidRect.anchorMax = new Vector2(1f, ratioPerSide);
        }

        if (screenDimImage != null)
        {
            screenDimImage.color = new Color(0f, 0f, 0f, Mathf.Clamp01(dimAlpha));
        }
    }

    [ContextMenu("Build / Rebuild Gameplay HUD")]
    public void EnsureHUDCreated()
    {
        AutoBindUISpritesInEditor();

        Canvas canvas = GetComponent<Canvas>();
        if (canvas == null)
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
        }

        if (GetComponent<CanvasScaler>() == null)
        {
            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
        }

        if (GetComponent<GraphicRaycaster>() == null)
        {
            gameObject.AddComponent<GraphicRaycaster>();
        }

        // 0. Screen Dim Overlay (Untuk efek gelap saat microsleep)
        if (screenDimImage == null)
        {
            Transform t = transform.Find("Screen_DimOverlay");
            if (t == null)
            {
                RectTransform dimRt = PhoneUIHelper.CreatePanel("Screen_DimOverlay", transform, new Color(0f, 0f, 0f, 0f), Vector2.zero, Vector2.one);
                screenDimImage = dimRt.GetComponent<Image>();
                screenDimImage.raycastTarget = false;
                dimRt.SetAsFirstSibling();
            }
            else screenDimImage = t.GetComponent<Image>();
        }

        // 1. Kelopak Mata Hitam (Atas & Bawah)
        if (topEyelidRect == null)
        {
            Transform t = transform.Find("Eyelid_Top");
            if (t == null)
            {
                topEyelidRect = PhoneUIHelper.CreatePanel("Eyelid_Top", transform, new Color(0f, 0f, 0f, 0.98f), new Vector2(0f, 1f), new Vector2(1f, 1f));
                topEyelidRect.GetComponent<Image>().raycastTarget = false;
            }
            else topEyelidRect = t.GetComponent<RectTransform>();
        }

        if (bottomEyelidRect == null)
        {
            Transform t = transform.Find("Eyelid_Bottom");
            if (t == null)
            {
                bottomEyelidRect = PhoneUIHelper.CreatePanel("Eyelid_Bottom", transform, new Color(0f, 0f, 0f, 0.98f), new Vector2(0f, 0f), new Vector2(1f, 0f));
                bottomEyelidRect.GetComponent<Image>().raycastTarget = false;
            }
            else bottomEyelidRect = t.GetComponent<RectTransform>();
        }

        // 2. Bar Kesadaran (Pojok Kiri Atas) + Sprite CANVAS ENERGY BAR.png & ENERGY BAR.png
        Transform barRoot = transform.Find("HUD_ConsciousnessBar");
        bool isNewBarRoot = false;
        if (barRoot == null)
        {
            RectTransform bg = PhoneUIHelper.CreatePanel("HUD_ConsciousnessBar", transform, Color.white, new Vector2(0.025f, 0.885f), new Vector2(0.31f, 0.965f));
            bg.GetComponent<Image>().raycastTarget = false;
            barRoot = bg;
            isNewBarRoot = true;

            consciousnessFillRect = PhoneUIHelper.CreatePanel("Fill", bg, Color.white, new Vector2(0.148f, 0.25f), new Vector2(0.982f, 0.75f));
            consciousnessFillImage = consciousnessFillRect.GetComponent<Image>();
            consciousnessFillImage.raycastTarget = false;

            consciousnessLabelText = PhoneUIHelper.CreateText("Label", bg, "", Color.white, new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.95f), TextAnchor.MiddleCenter, 28);
        }
        else
        {
            Transform fill = barRoot.Find("Fill");
            if (fill != null)
            {
                consciousnessFillRect = fill.GetComponent<RectTransform>();
                consciousnessFillImage = fill.GetComponent<Image>();
            }
            Transform lbl = barRoot.Find("Label");
            if (lbl != null) consciousnessLabelText = lbl.GetComponent<Text>();
        }

        if (barRoot != null && energyBarFrameSprite != null)
        {
            Image frameImg = barRoot.GetComponent<Image>();
            if (frameImg != null && frameImg.sprite == null)
            {
                frameImg.sprite = energyBarFrameSprite;
                frameImg.color = Color.white;
                frameImg.type = Image.Type.Simple;
                frameImg.preserveAspect = false;
            }
        }

        if (consciousnessFillRect != null && consciousnessFillImage != null && energyBarFillSprite != null)
        {
            if (consciousnessFillImage.sprite == null)
            {
                if (isNewBarRoot)
                {
                    PhoneUIHelper.ApplyAnchorBox(consciousnessFillRect, new Vector2(0.148f, 0.25f), new Vector2(0.982f, 0.75f));
                }
                consciousnessFillImage.sprite = energyBarFillSprite;
                consciousnessFillImage.color = Color.white;
                consciousnessFillImage.type = Image.Type.Filled;
                consciousnessFillImage.fillMethod = Image.FillMethod.Horizontal;
                consciousnessFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
                consciousnessFillImage.fillAmount = 1f;
            }
        }

        // 3. Nyawa (3 Ikon HEART.png di Kiri Atas tepat di bawah Energy Bar)
        Transform livesTf = transform.Find("HUD_LivesText");
        if (livesTf == null)
        {
            livesText = PhoneUIHelper.CreateText("HUD_LivesText", transform, "", Color.white, new Vector2(0.03f, 0.805f), new Vector2(0.21f, 0.875f), TextAnchor.MiddleLeft, 28);
            livesTf = livesText.transform;
        }
        else
        {
            livesText = livesTf.GetComponent<Text>();
        }

        if (livesTf != null && heartIconSprite != null)
        {
            if (livesText != null) livesText.text = "";

            if (heartIconImages == null || heartIconImages.Length != 3)
                heartIconImages = new Image[3];

            for (int i = 0; i < 3; i++)
            {
                Transform hTf = livesTf.Find($"Heart_Icon_{i + 1}");
                if (hTf == null)
                {
                    float minX = i * 0.34f;
                    float maxX = minX + 0.30f;
                    RectTransform hRt = PhoneUIHelper.CreatePanel($"Heart_Icon_{i + 1}", livesTf, Color.white, new Vector2(minX, 0.05f), new Vector2(maxX, 0.95f));
                    hTf = hRt;
                }
                Image hImg = hTf.GetComponent<Image>();
                if (hImg != null)
                {
                    if (hImg.sprite == null)
                    {
                        hImg.sprite = heartIconSprite;
                        hImg.color = Color.white;
                        hImg.preserveAspect = true;
                    }
                    hImg.raycastTarget = false;
                    heartIconImages[i] = hImg;
                }
            }
        }

        // 4. SISI KANAN: Tombol PAUSE di Pojok Kanan Atas + Bar Jarak KM Vertikal tepat di bawahnya!
        // 4a. Tombol Pause di Pojok Kanan Atas (PAUSE.png & Hover/Toggle PAUSE 2.png)
        if (pauseIdleSprite != null)
        {
            Transform pauseTf = transform.Find("HUD_PauseButton");
            if (pauseTf == null)
            {
                pauseHudButton = PhoneUIHelper.CreateButton(
                    "HUD_PauseButton",
                    transform,
                    "",
                    Color.white,
                    Color.white,
                    new Vector2(0.93f, 0.885f),
                    new Vector2(0.98f, 0.965f),
                    out Text pauseLbl,
                    24
                );
                if (pauseLbl != null) pauseLbl.gameObject.SetActive(false);
                pauseTf = pauseHudButton.transform;
            }
            else
            {
                pauseHudButton = pauseTf.GetComponent<Button>();
            }

            if (pauseHudButton != null)
            {
                pauseHudButtonImage = pauseHudButton.GetComponent<Image>();
                if (pauseHudButtonImage != null && pauseHudButtonImage.sprite == null)
                {
                    pauseHudButtonImage.sprite = pauseIdleSprite;
                    pauseHudButtonImage.color = Color.white;
                    pauseHudButtonImage.preserveAspect = true;
                }

                pauseHudButton.transition = Selectable.Transition.SpriteSwap;
                SpriteState pst = pauseHudButton.spriteState;
                pst.highlightedSprite = pauseHoverOrPlaySprite != null ? pauseHoverOrPlaySprite : pauseIdleSprite;
                pst.pressedSprite = pauseHoverOrPlaySprite != null ? pauseHoverOrPlaySprite : pauseIdleSprite;
                pauseHudButton.spriteState = pst;

                pauseHudButton.onClick.RemoveAllListeners();
                pauseHudButton.onClick.AddListener(ToggleHudPause);
            }
        }

        // 4b. Bar KM Vertikal di SISI KANAN tepat di bawah Tombol Pause (CANVAS BAR KM.png & BAR KM.png)
        if (kmBarFrameSprite != null && kmBarFillSprite != null)
        {
            Transform kmBarTf = transform.Find("HUD_VerticalKmBar");
            if (kmBarTf == null)
            {
                RectTransform kmFrameRt = PhoneUIHelper.CreatePanel("HUD_VerticalKmBar", transform, Color.white, new Vector2(0.935f, 0.36f), new Vector2(0.975f, 0.86f));
                kmFrameRt.GetComponent<Image>().raycastTarget = false;
                kmBarTf = kmFrameRt;
            }

            Image kmFrameImg = kmBarTf.GetComponent<Image>();
            if (kmFrameImg != null)
            {
                if (kmFrameImg.sprite == null)
                {
                    kmFrameImg.sprite = kmBarFrameSprite;
                    kmFrameImg.color = Color.white;
                    kmFrameImg.preserveAspect = true;
                }
                kmFrameImg.raycastTarget = false;
            }

            Transform kmFillTf = kmBarTf.Find("KM_Fill");
            if (kmFillTf == null)
            {
                RectTransform fillRt = PhoneUIHelper.CreatePanel("KM_Fill", kmBarTf, Color.white, new Vector2(0.18f, 0.05f), new Vector2(0.82f, 0.95f));
                kmFillTf = fillRt;
            }

            distanceBarFillRect = kmFillTf.GetComponent<RectTransform>();
            distanceBarFillImage = kmFillTf.GetComponent<Image>();
            if (distanceBarFillImage != null)
            {
                if (distanceBarFillImage.sprite == null)
                {
                    distanceBarFillImage.sprite = kmBarFillSprite;
                    distanceBarFillImage.color = Color.white;
                    distanceBarFillImage.type = Image.Type.Filled;
                    distanceBarFillImage.fillMethod = Image.FillMethod.Vertical;
                    distanceBarFillImage.fillOrigin = (int)Image.OriginVertical.Bottom;
                    distanceBarFillImage.fillAmount = 0f;
                }
                distanceBarFillImage.raycastTarget = false;
            }

            // Hubungkan komponen Text di dalam HUD_VerticalKmBar (seperti objek "Text" di bawah bar) ke distanceText agar angkanya berubah real-time sesuai sisa jarak!
            Text kmBarChildText = kmBarTf.GetComponentInChildren<Text>(true);
            if (kmBarChildText != null)
            {
                distanceText = kmBarChildText;
                if (!Application.isPlaying)
                {
                    ApplyCurrentLevelSettings();
                    distanceText.text = $"{startingDistanceKm:F2} KM";
                }
            }
        }

        // 4c. Label Teks Jarak Tempuh lama di luar bar (HUD_DistanceText) dihapus otomatis jika masih ada, tanpa mereset distanceText milik HUD_VerticalKmBar!
        Transform distRoot = transform.Find("HUD_DistanceText");
        if (distRoot != null)
        {
            if (Application.isPlaying)
                Destroy(distRoot.gameObject);
            else
                DestroyImmediate(distRoot.gameObject);
        }

        // 5. Peringatan Ngantuk
        if (sleepWarningText == null)
        {
            Transform t = transform.Find("HUD_SleepWarning");
            if (t == null)
            {
                sleepWarningText = PhoneUIHelper.CreateText("HUD_SleepWarning", transform, "⚠️ NGANTUK BERAT!", new Color(1f, 0.35f, 0.35f), new Vector2(0.25f, 0.78f), new Vector2(0.75f, 0.86f), TextAnchor.MiddleCenter, 34);
                sleepWarningText.gameObject.SetActive(false);
            }
            else sleepWarningText = t.GetComponent<Text>();
        }

        // 6. Panel Win / Game Over
        if (endGamePanel == null)
        {
            Transform t = transform.Find("EndGame_Panel");
            if (t == null)
            {
                RectTransform panelRt = PhoneUIHelper.CreatePanel("EndGame_Panel", transform, new Color(0.05f, 0.06f, 0.09f, 0.92f), Vector2.zero, Vector2.one);
                endGamePanel = panelRt.gameObject;

                endGameTitleText = PhoneUIHelper.CreateText("Title", panelRt, "GAME OVER", Color.red, new Vector2(0.15f, 0.58f), new Vector2(0.85f, 0.74f), TextAnchor.MiddleCenter, 64);
                endGameDetailText = PhoneUIHelper.CreateText("Detail", panelRt, "Detail", Color.white, new Vector2(0.20f, 0.42f), new Vector2(0.80f, 0.56f), TextAnchor.MiddleCenter, 32, FontStyle.Normal);

                endGamePanel.SetActive(false);
            }
            else
            {
                endGamePanel = t.gameObject;
                Transform titleT = t.Find("Title");
                if (titleT != null) endGameTitleText = titleT.GetComponent<Text>();
                Transform detailT = t.Find("Detail");
                if (detailT != null) endGameDetailText = detailT.GetComponent<Text>();
            }
        }

        if (endGamePanel != null)
        {
            // 6a. Light Glow Fullscreen tepat di BELAKANG Title_BannerImage (LIGHT_WIN.png untuk Win, LIGHT.png untuk Lose, Alpha default 50%)
            Transform lightT = endGamePanel.transform.Find("Title_LightGlow");
            bool isLightNewlyCreated = false;
            if (lightT == null)
            {
                RectTransform lightRt = PhoneUIHelper.CreatePanel(
                    "Title_LightGlow",
                    endGamePanel.transform,
                    new Color(1f, 1f, 1f, 0.50f),
                    Vector2.zero,
                    Vector2.one
                );
                lightRt.GetComponent<Image>().raycastTarget = false;
                lightT = lightRt;
                isLightNewlyCreated = true;
            }
            endGameTitleLightImage = lightT.GetComponent<Image>();
            if (endGameTitleLightImage != null)
            {
                endGameTitleLightImage.raycastTarget = false;

                // Jika baru dibuat ATAU masih memakai ukuran kotak lama (0.08..0.92) & alpha 1.0 dari build otomatis sebelumnya,
                // ubah sekali menjadi Fullscreen (0,0 ke 1,1) dan Alpha 50% (0.50f), lalu setelah itu biarkan bebas diotak-atik user!
                RectTransform lRt = endGameTitleLightImage.rectTransform;
                bool hadOldDefaultBox =
                    Mathf.Approximately(lRt.anchorMin.x, 0.08f) &&
                    Mathf.Approximately(lRt.anchorMin.y, 0.44f) &&
                    Mathf.Approximately(lRt.anchorMax.x, 0.92f) &&
                    Mathf.Approximately(lRt.anchorMax.y, 0.94f) &&
                    lRt.anchoredPosition.sqrMagnitude < 1f &&
                    lRt.sizeDelta.sqrMagnitude < 1f;

                if (isLightNewlyCreated || hadOldDefaultBox)
                {
                    lRt.anchorMin = Vector2.zero;
                    lRt.anchorMax = Vector2.one;
                    lRt.anchoredPosition = Vector2.zero;
                    lRt.sizeDelta = Vector2.zero;
                    endGameTitleLightImage.preserveAspect = false;
                    endGameTitleLightImage.color = new Color(1f, 1f, 1f, 0.50f);
                }

                // Pastikan RGB selalu putih (1, 1, 1) dengan Alpha yang diatur user (default 0.50f)
                float lightAlpha = endGameTitleLightImage.color.a > 0.01f ? endGameTitleLightImage.color.a : 0.50f;
                endGameTitleLightImage.color = new Color(1f, 1f, 1f, lightAlpha);

                if (endGameTitleLightImage.sprite == null && winLightGlowSprite != null)
                {
                    endGameTitleLightImage.sprite = winLightGlowSprite;
                }
            }

            // 6b. Title Banner Image (YOU WIN.png untuk Win, YOU LOSE.png untuk Lose)
            Transform bannerT = endGamePanel.transform.Find("Title_BannerImage");
            bool isBannerNewlyCreated = false;
            if (bannerT == null)
            {
                RectTransform bannerRt = PhoneUIHelper.CreatePanel(
                    "Title_BannerImage",
                    endGamePanel.transform,
                    Color.white,
                    new Vector2(0.18f, 0.56f),
                    new Vector2(0.82f, 0.80f)
                );
                bannerRt.GetComponent<Image>().raycastTarget = false;
                bannerT = bannerRt;
                isBannerNewlyCreated = true;
            }
            endGameTitleBannerImage = bannerT.GetComponent<Image>();
            if (endGameTitleBannerImage != null)
            {
                if (isBannerNewlyCreated)
                {
                    endGameTitleBannerImage.preserveAspect = true;
                    endGameTitleBannerImage.color = Color.white;
                }
                if (endGameTitleBannerImage.sprite == null && levelCompleteTitleSprite != null)
                {
                    endGameTitleBannerImage.sprite = levelCompleteTitleSprite;
                }
            }

            // Pastikan urutan layer: Title_LightGlow berada di BELAKANG Title_BannerImage!
            if (lightT != null && bannerT != null)
            {
                int bannerIdx = bannerT.GetSiblingIndex();
                if (lightT.GetSiblingIndex() > bannerIdx)
                {
                    lightT.SetSiblingIndex(bannerIdx);
                }
            }

            // 6c. Note / Peringatan di Tengah Bawah (Disclaimer)
            Transform noteT = endGamePanel.transform.Find("Bottom_DisclaimerNote");
            string defaultInitialNote = (generalDisclaimerNotes != null && generalDisclaimerNotes.Length > 0)
                ? generalDisclaimerNotes[0]
                : "Jangan ditiru! Mengemudi sambil bermain handphone sangat berbahaya. Ini hanya sekadar game.";

            if (noteT == null)
            {
                endGameBottomNoteText = PhoneUIHelper.CreateText(
                    "Bottom_DisclaimerNote",
                    endGamePanel.transform,
                    defaultInitialNote,
                    new Color(1f, 0.92f, 0.68f, 0.95f),
                    new Vector2(0.12f, 0.04f),
                    new Vector2(0.88f, 0.15f),
                    TextAnchor.MiddleCenter,
                    24,
                    FontStyle.Normal
                );
            }
            else
            {
                endGameBottomNoteText = noteT.GetComponent<Text>();
            }
        }

        EnsureEndScreenButtonsBuilt();
        if (!Application.isPlaying)
        {
            // Di Edit Mode tampilkan preview default tampilan WIN (YOU WIN.png + LIGHT_WIN.png kuning + tombol NEXT)
            ConfigureEndScreenButtons(isWin: true);
        }
        EnsurePauseSettingsPanelBuilt();
        EnsureTutorialPanelBuilt();
        PhoneUIHelper.ApplyProvidedFontToAllSceneTexts(customGameFont, customGameTmpFont);
    }

    public void ToggleHudPause()
    {
        if (isGameEnded) return;
        if (isTutorialOpen)
        {
            CloseTutorialPanel();
            return;
        }

        SetGamePausedState(!isGamePausedByHud);
    }

    public void ResumeGameFromPause()
    {
        SetGamePausedState(false);
    }

    private void SetGamePausedState(bool paused)
    {
        if (isGameEnded) paused = false;

        isGamePausedByHud = paused;
        bool shouldFreezeTime = isGamePausedByHud || isTutorialOpen;
        Time.timeScale = shouldFreezeTime ? 0f : 1f;
        GameplayAudioManager.SetGameplayAudioPaused(shouldFreezeTime);

        if (pauseHudButtonImage != null)
        {
            pauseHudButtonImage.sprite = isGamePausedByHud && pauseHoverOrPlaySprite != null
                ? pauseHoverOrPlaySprite
                : pauseIdleSprite;
        }

        EnsurePauseSettingsPanelBuilt();
        if (pauseSettingsPanel != null)
        {
            pauseSettingsPanel.SetActive(isGamePausedByHud);
            if (isGamePausedByHud)
            {
                pauseSettingsPanel.transform.SetAsLastSibling();
            }
        }
    }

    /// <summary>
    /// Membangun SettingsPanel (Pause Panel) di GameplayHUD_Canvas dengan struktur Hierarchy, ukuran, dan koordinat
    /// yang SAMA PERSIS dengan SettingsPanel buatan teman di MainMenuScene.unity:
    /// - SettingsPanel (1071 x 567, Sprite: CANVAS SETTINGS.png)
    ///   ├─ Sound (479 x 85, Pos: (0, 28), Sprite: CANVAS SOUND.png + DraggableVolumeBar ["SoundVolume"])
    ///   │   └─ Fill (379 x 31, Pos: (37, 1), Sprite: BAR SOUND.png, Image.Type.Filled)
    ///   ├─ Music (479 x 85, Pos: (0, -78), Sprite: CANVAS MUSIC.png + DraggableVolumeBar ["MusicVolume"])
    ///   │   └─ Fill (379 x 31, Pos: (38, 0), Sprite: BAR MUSIC.png, Image.Type.Filled)
    ///   ├─ Quit (100 x 100, Pos: (491, 223), Sprite: TETOT.png -> Tombol Close/Resume)
    ///   ├─ Pause_MainMenu_Button (Pos: (-210, -200), Sprite: BUTTON MAIN MENU + Hover BUTTON TEKAN MAIN MENU)
    ///   └─ Pause_TryAgain_Button (Pos: (210, -200), Sprite: BUTTON TRY AGAIN + Hover BUTTON TEKAN TRY AGAIN)
    /// </summary>
    private void EnsurePauseSettingsPanelBuilt()
    {
        if (pauseSettingsPanel == null)
        {
            Transform existing = transform.Find("SettingsPanel");
            if (existing != null) pauseSettingsPanel = existing.gameObject;
        }

        bool isNewlyCreated = false;
        if (pauseSettingsPanel == null)
        {
            GameObject panelGo = new GameObject("SettingsPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panelGo.transform.SetParent(transform, false);
            RectTransform panelRt = panelGo.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            panelRt.pivot = new Vector2(0.5f, 0.5f);
            panelRt.anchoredPosition = new Vector2(-9f, 0f);
            panelRt.sizeDelta = new Vector2(1071f, 567f);

            Image panelImg = panelGo.GetComponent<Image>();
            if (settingsPanelBgSprite != null)
            {
                panelImg.sprite = settingsPanelBgSprite;
                panelImg.color = Color.white;
            }
            else
            {
                panelImg.color = new Color(0.12f, 0.45f, 0.40f, 0.96f);
            }
            panelImg.raycastTarget = true;

            pauseSettingsPanel = panelGo;
            isNewlyCreated = true;
        }

        Transform panelTf = pauseSettingsPanel.transform;

        // 1. Child: Sound (DraggableVolumeBar "SoundVolume") - struktur identik dengan MainMenuScene
        Transform soundTf = panelTf.Find("Sound");
        if (soundTf == null)
        {
            GameObject soundGo = new GameObject("Sound", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            soundGo.transform.SetParent(panelTf, false);
            RectTransform soundRt = soundGo.GetComponent<RectTransform>();
            soundRt.anchorMin = new Vector2(0.5f, 0.5f);
            soundRt.anchorMax = new Vector2(0.5f, 0.5f);
            soundRt.pivot = new Vector2(0.5f, 0.5f);
            soundRt.anchoredPosition = new Vector2(0f, 25f);
            soundRt.sizeDelta = new Vector2(479f, 85f);

            Image soundImg = soundGo.GetComponent<Image>();
            if (settingsSoundFrameSprite != null) soundImg.sprite = settingsSoundFrameSprite;
            soundImg.color = Color.white;
            soundImg.raycastTarget = true;

            GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fillGo.transform.SetParent(soundGo.transform, false);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = new Vector2(0.5f, 0.5f);
            fillRt.anchorMax = new Vector2(0.5f, 0.5f);
            fillRt.pivot = new Vector2(0.5f, 0.5f);
            fillRt.anchoredPosition = new Vector2(37f, 1f);
            fillRt.sizeDelta = new Vector2(379f, 31f);

            Image fillImg = fillGo.GetComponent<Image>();
            if (settingsSoundFillSprite != null) fillImg.sprite = settingsSoundFillSprite;
            fillImg.color = Color.white;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImg.raycastTarget = false;

            DraggableVolumeBar volBar = soundGo.AddComponent<DraggableVolumeBar>();
            volBar.ConfigureBar(fillImg, "SoundVolume", 1f);
        }

        // 2. Child: Music (DraggableVolumeBar "MusicVolume") - struktur identik dengan MainMenuScene
        Transform musicTf = panelTf.Find("Music");
        if (musicTf == null)
        {
            GameObject musicGo = new GameObject("Music", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            musicGo.transform.SetParent(panelTf, false);
            RectTransform musicRt = musicGo.GetComponent<RectTransform>();
            musicRt.anchorMin = new Vector2(0.5f, 0.5f);
            musicRt.anchorMax = new Vector2(0.5f, 0.5f);
            musicRt.pivot = new Vector2(0.5f, 0.5f);
            musicRt.anchoredPosition = new Vector2(0f, -82f);
            musicRt.sizeDelta = new Vector2(479f, 85f);

            Image musicImg = musicGo.GetComponent<Image>();
            if (settingsMusicFrameSprite != null) musicImg.sprite = settingsMusicFrameSprite;
            musicImg.color = Color.white;
            musicImg.raycastTarget = true;

            GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fillGo.transform.SetParent(musicGo.transform, false);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = new Vector2(0.5f, 0.5f);
            fillRt.anchorMax = new Vector2(0.5f, 0.5f);
            fillRt.pivot = new Vector2(0.5f, 0.5f);
            fillRt.anchoredPosition = new Vector2(38f, 0f);
            fillRt.sizeDelta = new Vector2(379f, 31f);

            Image fillImg = fillGo.GetComponent<Image>();
            if (settingsMusicFillSprite != null) fillImg.sprite = settingsMusicFillSprite;
            fillImg.color = Color.white;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImg.raycastTarget = false;

            DraggableVolumeBar volBar = musicGo.AddComponent<DraggableVolumeBar>();
            volBar.ConfigureBar(fillImg, "MusicVolume", 1f);
        }

        // 3. Child: Quit (Tombol Silang Merah TETOT.png di Pojok Kanan Atas SettingsPanel -> Resume Game)
        Transform closeTf = panelTf.Find("Quit");
        if (closeTf == null)
        {
            GameObject closeGo = new GameObject("Quit", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            closeGo.transform.SetParent(panelTf, false);
            RectTransform closeRt = closeGo.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(0.5f, 0.5f);
            closeRt.anchorMax = new Vector2(0.5f, 0.5f);
            closeRt.pivot = new Vector2(0.5f, 0.5f);
            closeRt.anchoredPosition = new Vector2(491f, 223f);
            closeRt.sizeDelta = new Vector2(100f, 100f);

            Image closeImg = closeGo.GetComponent<Image>();
            if (settingsCloseBtnSprite != null) closeImg.sprite = settingsCloseBtnSprite;
            closeImg.color = Color.white;
            closeImg.raycastTarget = true;

            pauseCloseResumeButton = closeGo.GetComponent<Button>();
            pauseCloseResumeButton.targetGraphic = closeImg;
            ApplySubtleInteractiveColorTint(pauseCloseResumeButton);
        }
        else
        {
            pauseCloseResumeButton = closeTf.GetComponent<Button>();
            ApplySubtleInteractiveColorTint(pauseCloseResumeButton);
        }

        // 4. Child: Tombol [ MAIN MENU ] di bagian bawah kiri SettingsPanel
        Transform mmBtnTf = panelTf.Find("Pause_MainMenu_Button");
        if (mmBtnTf == null)
        {
            GameObject mmGo = new GameObject("Pause_MainMenu_Button", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            mmGo.transform.SetParent(panelTf, false);
            RectTransform mmRt = mmGo.GetComponent<RectTransform>();
            mmRt.anchorMin = new Vector2(0.5f, 0.5f);
            mmRt.anchorMax = new Vector2(0.5f, 0.5f);
            mmRt.pivot = new Vector2(0.5f, 0.5f);
            mmRt.anchoredPosition = new Vector2(-195f, -198f);
            mmRt.sizeDelta = new Vector2(280f, 88f);

            pauseMainMenuButton = mmGo.GetComponent<Button>();
            pauseMainMenuButton.targetGraphic = mmGo.GetComponent<Image>();
            ApplySpriteSwapToButton(pauseMainMenuButton, null, btnMainMenuNormalSprite, btnMainMenuHoverSprite, "MAIN MENU");
        }
        else
        {
            pauseMainMenuButton = mmBtnTf.GetComponent<Button>();
            ApplySpriteSwapToButton(pauseMainMenuButton, null, btnMainMenuNormalSprite, btnMainMenuHoverSprite, "MAIN MENU");
        }

        // 5. Child: Tombol [ TRY AGAIN ] di bagian bawah kanan SettingsPanel
        Transform tryBtnTf = panelTf.Find("Pause_TryAgain_Button");
        if (tryBtnTf == null)
        {
            GameObject tryGo = new GameObject("Pause_TryAgain_Button", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            tryGo.transform.SetParent(panelTf, false);
            RectTransform tryRt = tryGo.GetComponent<RectTransform>();
            tryRt.anchorMin = new Vector2(0.5f, 0.5f);
            tryRt.anchorMax = new Vector2(0.5f, 0.5f);
            tryRt.pivot = new Vector2(0.5f, 0.5f);
            tryRt.anchoredPosition = new Vector2(195f, -198f);
            tryRt.sizeDelta = new Vector2(280f, 88f);

            pauseTryAgainButton = tryGo.GetComponent<Button>();
            pauseTryAgainButton.targetGraphic = tryGo.GetComponent<Image>();
            ApplySpriteSwapToButton(pauseTryAgainButton, null, btnTryAgainNormalSprite, btnTryAgainHoverSprite, "TRY AGAIN");
        }
        else
        {
            pauseTryAgainButton = tryBtnTf.GetComponent<Button>();
            ApplySpriteSwapToButton(pauseTryAgainButton, null, btnTryAgainNormalSprite, btnTryAgainHoverSprite, "TRY AGAIN");
        }

        BindPauseSettingsPanelButtons();

        if (isNewlyCreated && !isGamePausedByHud)
        {
            pauseSettingsPanel.SetActive(false);
        }
    }

    private void BindPauseSettingsPanelButtons()
    {
        if (pauseCloseResumeButton != null)
        {
            pauseCloseResumeButton.onClick.RemoveAllListeners();
            pauseCloseResumeButton.onClick.AddListener(ResumeGameFromPause);
        }

        if (pauseMainMenuButton != null)
        {
            pauseMainMenuButton.onClick.RemoveAllListeners();
            pauseMainMenuButton.onClick.AddListener(GoToHomeOrLevel1);
        }

        if (pauseTryAgainButton != null)
        {
            pauseTryAgainButton.onClick.RemoveAllListeners();
            pauseTryAgainButton.onClick.AddListener(RestartLevel);
        }
    }

    /// <summary>
    /// Membangun TutorialPanel (3 Halaman: 1. Kontrol Setir Kiri, 2. Kontrol HP Kanan, 3. Informasi Bar HUD)
    /// menggunakan background hijau bergaris putih (CANVAS TUTORIAL.png), tombol silang merah (TETOT.png),
    /// 3 tombol angka halaman (1.png, 2.png, 3.png) untuk balik/pindah halaman, dan tombol NEXT.png.
    /// Semua objek langsung ada di Hierarchy GameplayHUD_Canvas -> TutorialPanel sehingga bebas diatur posisinya oleh user!
    /// </summary>
    private void EnsureTutorialPanelBuilt()
    {
        if (tutorialPanel == null)
        {
            Transform existing = transform.Find("TutorialPanel");
            if (existing != null) tutorialPanel = existing.gameObject;
        }

        bool isNewlyCreated = false;
        if (tutorialPanel == null)
        {
            GameObject panelGo = new GameObject("TutorialPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panelGo.transform.SetParent(transform, false);
            RectTransform panelRt = panelGo.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            panelRt.pivot = new Vector2(0.5f, 0.5f);
            panelRt.anchoredPosition = new Vector2(0f, 0f);
            panelRt.sizeDelta = new Vector2(1180f, 650f);

            Image panelImg = panelGo.GetComponent<Image>();
            Sprite bgSpr = tutorialPanelBgSprite != null ? tutorialPanelBgSprite : settingsPanelBgSprite;
            if (bgSpr != null)
            {
                panelImg.sprite = bgSpr;
                panelImg.color = Color.white;
            }
            else
            {
                panelImg.color = new Color(0.12f, 0.45f, 0.40f, 0.96f);
            }
            panelImg.raycastTarget = true;

            tutorialPanel = panelGo;
            isNewlyCreated = true;
        }
        else
        {
            Image panelImg = tutorialPanel.GetComponent<Image>();
            if (panelImg != null && panelImg.sprite == null && tutorialPanelBgSprite != null)
            {
                panelImg.sprite = tutorialPanelBgSprite;
                panelImg.color = Color.white;
            }
        }

        Transform panelTf = tutorialPanel.transform;

        // 1. Judul Halaman Tutorial di Bagian Atas
        Transform titleTf = panelTf.Find("Tutorial_Title");
        if (titleTf == null)
        {
            tutorialTitleText = PhoneUIHelper.CreateText(
                "Tutorial_Title",
                panelTf,
                "1. KONTROL SETIR (AREA KIRI)",
                new Color(1f, 0.96f, 0.72f, 1f),
                new Vector2(0.10f, 0.855f),
                new Vector2(0.88f, 0.945f),
                TextAnchor.MiddleCenter,
                46,
                FontStyle.Bold
            );
        }
        else
        {
            tutorialTitleText = titleTf.GetComponent<Text>();
        }

        // 2. Kotak Tengah untuk Screenshot 16:9 (1920x1080 -> 640 x 360 tepat proporsional 16:9!)
        Transform scBoxTf = panelTf.Find("Tutorial_Screenshot_Box");
        bool isScBoxNew = false;
        if (scBoxTf == null)
        {
            RectTransform boxRt = PhoneUIHelper.CreatePanel(
                "Tutorial_Screenshot_Box",
                panelTf,
                new Color(0.04f, 0.14f, 0.13f, 0.85f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f)
            );
            boxRt.pivot = new Vector2(0.5f, 0.5f);
            boxRt.anchoredPosition = new Vector2(0f, 44f);
            boxRt.sizeDelta = new Vector2(648f, 368f); // Frame tipis 4px mengelilingi gambar 640x360 (16:9)
            boxRt.GetComponent<Image>().raycastTarget = false;
            scBoxTf = boxRt;
            isScBoxNew = true;
        }
        else
        {
            // Jika masih memakai anchor lama (0.12..0.88) yang terlalu lebar dari rasio 16:9, sesuaikan sekali ke 648x368 (16:9)!
            RectTransform boxRt = scBoxTf.GetComponent<RectTransform>();
            if (boxRt != null && Mathf.Approximately(boxRt.anchorMin.x, 0.12f) && Mathf.Approximately(boxRt.anchorMax.x, 0.88f))
            {
                boxRt.anchorMin = new Vector2(0.5f, 0.5f);
                boxRt.anchorMax = new Vector2(0.5f, 0.5f);
                boxRt.pivot = new Vector2(0.5f, 0.5f);
                boxRt.anchoredPosition = new Vector2(0f, 44f);
                boxRt.sizeDelta = new Vector2(648f, 368f);
            }
        }

        Transform scImgTf = scBoxTf.Find("Tutorial_Screenshot_Image");
        if (scImgTf == null)
        {
            RectTransform imgRt = PhoneUIHelper.CreatePanel(
                "Tutorial_Screenshot_Image",
                scBoxTf,
                Color.white,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f)
            );
            imgRt.pivot = new Vector2(0.5f, 0.5f);
            imgRt.anchoredPosition = Vector2.zero;
            imgRt.sizeDelta = new Vector2(640f, 360f); // Tepat 16:9 (1920x1080 dibagi 3)!
            tutorialScreenshotImage = imgRt.GetComponent<Image>();
            tutorialScreenshotImage.preserveAspect = true;
            tutorialScreenshotImage.raycastTarget = false;
            scImgTf = imgRt;
        }
        else
        {
            tutorialScreenshotImage = scImgTf.GetComponent<Image>();
            RectTransform imgRt = scImgTf.GetComponent<RectTransform>();
            if (imgRt != null && (isScBoxNew || Mathf.Approximately(imgRt.anchorMin.x, 0.02f)))
            {
                imgRt.anchorMin = new Vector2(0.5f, 0.5f);
                imgRt.anchorMax = new Vector2(0.5f, 0.5f);
                imgRt.pivot = new Vector2(0.5f, 0.5f);
                imgRt.anchoredPosition = Vector2.zero;
                imgRt.sizeDelta = new Vector2(640f, 360f);
            }
        }

        Transform hintTf = scBoxTf.Find("Screenshot_Placeholder_Hint");
        if (hintTf == null)
        {
            tutorialPlaceholderHintText = PhoneUIHelper.CreateText(
                "Screenshot_Placeholder_Hint",
                scBoxTf,
                "[ Slot Screenshot Tutorial ]\nMasukkan gambar di Inspector GameplayHUD_Canvas -> Tutorial Slide Screenshots",
                new Color(0.85f, 0.95f, 0.92f, 0.85f),
                new Vector2(0.06f, 0.15f),
                new Vector2(0.94f, 0.85f),
                TextAnchor.MiddleCenter,
                28,
                FontStyle.Normal
            );
        }
        else
        {
            tutorialPlaceholderHintText = hintTf.GetComponent<Text>();
        }

        // 3. Teks Penjelasan di Bawah Kotak Screenshot
        Transform descTf = panelTf.Find("Tutorial_Description");
        if (descTf == null)
        {
            tutorialDescriptionText = PhoneUIHelper.CreateText(
                "Tutorial_Description",
                panelTf,
                tutorialSlideDescriptions != null && tutorialSlideDescriptions.Length > 0 ? tutorialSlideDescriptions[0] : "",
                Color.white,
                new Vector2(0.09f, 0.155f),
                new Vector2(0.91f, 0.275f),
                TextAnchor.MiddleCenter,
                28,
                FontStyle.Normal
            );
        }
        else
        {
            tutorialDescriptionText = descTf.GetComponent<Text>();
            RectTransform descRt = descTf.GetComponent<RectTransform>();
            if (descRt != null && Mathf.Approximately(descRt.anchorMin.y, 0.19f) && Mathf.Approximately(descRt.anchorMax.y, 0.34f))
            {
                descRt.anchorMin = new Vector2(0.09f, 0.155f);
                descRt.anchorMax = new Vector2(0.91f, 0.275f);
                descRt.offsetMin = Vector2.zero;
                descRt.offsetMax = Vector2.zero;
            }
        }

        // 4. Tombol Close / Skip di Pojok Kanan Atas (TETOT.png)
        Transform closeTf = panelTf.Find("Tutorial_Close_Button");
        if (closeTf == null)
        {
            GameObject closeGo = new GameObject("Tutorial_Close_Button", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            closeGo.transform.SetParent(panelTf, false);
            RectTransform closeRt = closeGo.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(0.5f, 0.5f);
            closeRt.anchorMax = new Vector2(0.5f, 0.5f);
            closeRt.pivot = new Vector2(0.5f, 0.5f);
            closeRt.anchoredPosition = new Vector2(540f, 255f);
            closeRt.sizeDelta = new Vector2(100f, 100f);

            Image closeImg = closeGo.GetComponent<Image>();
            if (settingsCloseBtnSprite != null) closeImg.sprite = settingsCloseBtnSprite;
            closeImg.color = Color.white;
            closeImg.preserveAspect = true;
            closeImg.raycastTarget = true;

            tutorialCloseButton = closeGo.GetComponent<Button>();
            tutorialCloseButton.targetGraphic = closeImg;
            ApplySubtleInteractiveColorTint(tutorialCloseButton);
        }
        else
        {
            tutorialCloseButton = closeTf.GetComponent<Button>();
            ApplySubtleInteractiveColorTint(tutorialCloseButton);
        }

        // 5. Tombol Angka Halaman [ 1 ] [ 2 ] [ 3 ] di Kiri Bawah (Bisa diklik untuk balik ke halaman sebelumnya!)
        if (tutorialPageButtons == null || tutorialPageButtons.Length != 3)
            tutorialPageButtons = new Button[3];

        for (int i = 0; i < 3; i++)
        {
            string pageBtnName = $"Tutorial_Page_{i + 1}_Button";
            Transform pTf = panelTf.Find(pageBtnName);
            if (pTf == null)
            {
                GameObject pGo = new GameObject(pageBtnName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                pGo.transform.SetParent(panelTf, false);
                RectTransform pRt = pGo.GetComponent<RectTransform>();
                pRt.anchorMin = new Vector2(0.5f, 0.5f);
                pRt.anchorMax = new Vector2(0.5f, 0.5f);
                pRt.pivot = new Vector2(0.5f, 0.5f);
                pRt.anchoredPosition = new Vector2(-360f + (i * 92f), -245f);
                pRt.sizeDelta = new Vector2(74f, 74f);

                Image pImg = pGo.GetComponent<Image>();
                if (tutorialPageNumberSprites != null && i < tutorialPageNumberSprites.Length && tutorialPageNumberSprites[i] != null)
                {
                    pImg.sprite = tutorialPageNumberSprites[i];
                }
                pImg.color = Color.white;
                pImg.preserveAspect = true;
                pImg.raycastTarget = true;

                tutorialPageButtons[i] = pGo.GetComponent<Button>();
                tutorialPageButtons[i].targetGraphic = pImg;
                ApplySubtleInteractiveColorTint(tutorialPageButtons[i]);
            }
            else
            {
                tutorialPageButtons[i] = pTf.GetComponent<Button>();
                Image pImg = pTf.GetComponent<Image>();
                if (pImg != null && pImg.sprite == null && tutorialPageNumberSprites != null && i < tutorialPageNumberSprites.Length)
                {
                    pImg.sprite = tutorialPageNumberSprites[i];
                }
                ApplySubtleInteractiveColorTint(tutorialPageButtons[i]);
            }
        }

        // 6. Tombol [ NEXT ] di Kanan Bawah (NEXT.png)
        Transform nextTf = panelTf.Find("Tutorial_Next_Button");
        if (nextTf == null)
        {
            GameObject nextGo = new GameObject("Tutorial_Next_Button", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            nextGo.transform.SetParent(panelTf, false);
            RectTransform nextRt = nextGo.GetComponent<RectTransform>();
            nextRt.anchorMin = new Vector2(0.5f, 0.5f);
            nextRt.anchorMax = new Vector2(0.5f, 0.5f);
            nextRt.pivot = new Vector2(0.5f, 0.5f);
            nextRt.anchoredPosition = new Vector2(310f, -245f);
            nextRt.sizeDelta = new Vector2(240f, 78f);

            tutorialNextButton = nextGo.GetComponent<Button>();
            tutorialNextButton.targetGraphic = nextGo.GetComponent<Image>();
            ApplySpriteSwapToButton(tutorialNextButton, null, btnNextLevelNormalSprite, btnNextLevelHoverSprite, "NEXT");
        }
        else
        {
            tutorialNextButton = nextTf.GetComponent<Button>();
            ApplySpriteSwapToButton(tutorialNextButton, null, btnNextLevelNormalSprite, btnNextLevelHoverSprite, "NEXT");
        }

        BindTutorialPanelButtons();
        RefreshTutorialSlideContent();

        if (isNewlyCreated && !isTutorialOpen)
        {
            tutorialPanel.SetActive(false);
        }
    }

    private void BindTutorialPanelButtons()
    {
        if (tutorialCloseButton != null)
        {
            tutorialCloseButton.onClick.RemoveAllListeners();
            tutorialCloseButton.onClick.AddListener(CloseTutorialPanel);
        }

        if (tutorialNextButton != null)
        {
            tutorialNextButton.onClick.RemoveAllListeners();
            tutorialNextButton.onClick.AddListener(NextTutorialPageOrClose);
        }

        if (tutorialPageButtons != null)
        {
            for (int i = 0; i < tutorialPageButtons.Length; i++)
            {
                int pageIdx = i;
                if (tutorialPageButtons[i] != null)
                {
                    tutorialPageButtons[i].onClick.RemoveAllListeners();
                    tutorialPageButtons[i].onClick.AddListener(() => ShowTutorialPage(pageIdx));
                }
            }
        }
    }

    public void OpenTutorialPanel(int startPageIndex = 0)
    {
        EnsureTutorialPanelBuilt();
        if (tutorialPanel == null) return;

        isTutorialOpen = true;
        currentTutorialPageIndex = Mathf.Clamp(startPageIndex, 0, 2);
        tutorialPanel.SetActive(true);
        tutorialPanel.transform.SetAsLastSibling();

        RefreshTutorialSlideContent();

        Time.timeScale = 0f;
        GameplayAudioManager.SetGameplayAudioPaused(true);
    }

    public void CloseTutorialPanel()
    {
        isTutorialOpen = false;
        if (tutorialPanel != null)
        {
            tutorialPanel.SetActive(false);
        }

        bool stillPaused = isGamePausedByHud;
        Time.timeScale = stillPaused ? 0f : 1f;
        GameplayAudioManager.SetGameplayAudioPaused(stillPaused);
    }

    public void ShowTutorialPage(int pageIndex)
    {
        currentTutorialPageIndex = Mathf.Clamp(pageIndex, 0, 2);
        GameplayAudioManager.PlayPhoneTap();
        RefreshTutorialSlideContent();
    }

    public void NextTutorialPageOrClose()
    {
        GameplayAudioManager.PlayPhoneTap();
        if (currentTutorialPageIndex < 2)
        {
            currentTutorialPageIndex++;
            RefreshTutorialSlideContent();
        }
        else
        {
            // Jika sudah di halaman ke-3 dan klik Next -> langsung tutup Tutorial & mulai main!
            CloseTutorialPanel();
        }
    }

    private void RefreshTutorialSlideContent()
    {
        int idx = Mathf.Clamp(currentTutorialPageIndex, 0, 2);

        if (tutorialTitleText != null && tutorialSlideTitles != null && idx < tutorialSlideTitles.Length)
        {
            tutorialTitleText.text = tutorialSlideTitles[idx];
        }

        if (tutorialDescriptionText != null && tutorialSlideDescriptions != null && idx < tutorialSlideDescriptions.Length)
        {
            tutorialDescriptionText.text = tutorialSlideDescriptions[idx];
        }

        Sprite slideSprite = (tutorialSlideScreenshots != null && idx < tutorialSlideScreenshots.Length)
            ? tutorialSlideScreenshots[idx]
            : null;

        if (tutorialScreenshotImage != null)
        {
            if (slideSprite != null)
            {
                tutorialScreenshotImage.gameObject.SetActive(true);
                tutorialScreenshotImage.sprite = slideSprite;
                tutorialScreenshotImage.color = Color.white;
            }
            else
            {
                tutorialScreenshotImage.sprite = null;
                tutorialScreenshotImage.color = new Color(1f, 1f, 1f, 0f);
            }
        }

        if (tutorialPlaceholderHintText != null)
        {
            tutorialPlaceholderHintText.gameObject.SetActive(slideSprite == null);
            if (slideSprite == null)
            {
                tutorialPlaceholderHintText.text = $"[ Slot Screenshot Halaman {idx + 1} / 3 ]\nMasukkan gambar di Inspector GameplayHUD_Canvas -> Tutorial Slide Screenshots -> Element {idx}";
            }
        }

        // Highlight tombol angka halaman yang sedang aktif (terang 100% & sedikit lebih besar), halaman lain agak redup (55%)
        if (tutorialPageButtons != null)
        {
            for (int i = 0; i < tutorialPageButtons.Length; i++)
            {
                if (tutorialPageButtons[i] == null) continue;
                bool isCurrent = (i == idx);
                Image img = tutorialPageButtons[i].GetComponent<Image>();
                if (img != null)
                {
                    img.color = isCurrent ? Color.white : new Color(0.65f, 0.78f, 0.75f, 0.58f);
                }
                tutorialPageButtons[i].transform.localScale = isCurrent ? new Vector3(1.12f, 1.12f, 1f) : Vector3.one;
            }
        }
    }

    private void EnsureEndScreenButtonsBuilt()
    {
        if (endGamePanel == null) return;
        Transform panelTf = endGamePanel.transform;

        // 1. Tombol Kiri: [ HOME ]
        if (homeButton == null)
        {
            Transform homeT = panelTf.Find("Home_Button");
            if (homeT != null) homeButton = homeT.GetComponent<Button>();
        }
        if (homeButton == null)
        {
            homeButton = PhoneUIHelper.CreateButton(
                "Home_Button",
                panelTf,
                "HOME",
                Color.white,
                Color.white,
                new Vector2(0.22f, 0.24f),
                new Vector2(0.48f, 0.35f),
                out homeButtonLabel,
                34
            );
        }
        else if (homeButtonLabel == null)
        {
            homeButtonLabel = homeButton.GetComponentInChildren<Text>(true);
        }

        // 2. Tombol Kanan (Saat Kalah / Tamat Level 3): [ COBA LAGI / MAIN LAGI ]
        if (restartButton == null)
        {
            Transform btnT = panelTf.Find("Restart_Button");
            if (btnT != null) restartButton = btnT.GetComponent<Button>();
        }
        if (restartButton == null)
        {
            restartButton = PhoneUIHelper.CreateButton(
                "Restart_Button",
                panelTf,
                "COBA LAGI",
                Color.white,
                Color.white,
                new Vector2(0.52f, 0.24f),
                new Vector2(0.78f, 0.35f),
                out restartButtonLabel,
                34
            );
        }
        else
        {
            if (restartButtonLabel == null)
            {
                restartButtonLabel = restartButton.GetComponentInChildren<Text>(true);
            }
        }

        // 3. Tombol Kanan (Saat Menang Level 1 atau 2): [ LEVEL SELANJUTNYA ]
        if (nextLevelButton == null)
        {
            Transform nextT = panelTf.Find("NextLevel_Button");
            if (nextT != null) nextLevelButton = nextT.GetComponent<Button>();
        }
        if (nextLevelButton == null)
        {
            nextLevelButton = PhoneUIHelper.CreateButton(
                "NextLevel_Button",
                panelTf,
                "LEVEL 2 ➔",
                Color.white,
                Color.white,
                new Vector2(0.52f, 0.24f),
                new Vector2(0.78f, 0.35f),
                out nextLevelButtonLabel,
                34
            );
            nextLevelButton.gameObject.SetActive(false);
        }
        else if (nextLevelButtonLabel == null)
        {
            nextLevelButtonLabel = nextLevelButton.GetComponentInChildren<Text>(true);
        }
    }
}
