using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Minigame 3: Tangkap Bakso.
/// - Mangkok di bawah bisa digeser ke kiri dan kanan.
/// - Memiliki Timer permainan.
/// - Saat timer habis, langsung menampilkan Result dapat berapa bakso
///   (baik di teks atas maupun di tengah area bermain, tanpa menampilkan kesadaran).
/// </summary>
public class MinigameBakso : MonoBehaviour, IPointerDownHandler, IDragHandler
{
    [Header("Pengaturan Gameplay Bakso")]
    [Tooltip("Durasi waktu permainan bakso dalam detik")]
    [SerializeField] private float gameDuration = 10.0f;

    [Tooltip("Interval waktu (detik) munculnya bakso baru")]
    [SerializeField] private float spawnInterval = 0.75f;

    [Tooltip("Kecepatan jatuh bakso (dalam proporsi tinggi area bermain per detik)")]
    [SerializeField] private float fallSpeedNormalized = 0.52f;

    [Tooltip("Tambahan kesadaran di balik layar setiap menangkap 1 bakso (Skala Max 100)")]
    [SerializeField] private float consciousnessPerBakso = 3.6f;
    [Tooltip("Bonus kesadaran saat waktu habis jika berhasil menangkap minimal 5 bakso")]
    [SerializeField] private float sessionCompleteBonus = 14.0f;

    [Header("Asset Gambar Bakso & Mangkok (Otomatis Terisi dari Assets/Sprite/Ingame)")]
    [SerializeField] private Sprite bowlEmptySprite;   // mangkok1.png (0 - 2 bakso)
    [SerializeField] private Sprite bowlHalfSprite;    // mangkok2.png (3 - 5 bakso)
    [SerializeField] private Sprite bowlFullSprite;    // mangkok3.png (>= 6 bakso)
    [SerializeField] private Sprite fallingBaksoSprite; // Tak berjudul58_20261127123934.png

    [Header("Referensi UI")]
    [SerializeField] private Image backgroundPanel;
    [SerializeField] private Text instructionText;
    [SerializeField] private Text scoreAndTimerText;
    [SerializeField] private RectTransform playAreaRect;
    [SerializeField] private RectTransform bowlRect;
    [SerializeField] private RectTransform baksoTemplateRect;
    [SerializeField] private GameObject resultOverlayPanel;
    [SerializeField] private Text resultOverlayText;

    private class FallingBakso
    {
        public RectTransform rect;
        public Vector2 normalizedPos; // X: 0..1, Y: 0..1 di dalam playAreaRect
    }

    private readonly List<FallingBakso> activeBaksos = new List<FallingBakso>();
    private float spawnTimer = 0f;
    private float remainingTime = 0f;
    private bool isSessionFinished = false;
    private bool isInitializedForPlay = false;
    private bool isGameplayPaused = false;
    private int caughtCount = 0;
    private float bowlNormalizedX = 0.5f;
    private string cachedCustomInstructionText;
    private Color cachedCustomInstructionColor = new Color(1f, 0.88f, 0.4f);
    private bool hasCachedCustomDefaults = false;
    private bool hasCachedCustomBowlY = false;
    private float cachedCustomBowlLocalY = 0f;
    private float cachedCustomBowlNormalizedY = 0.14f;

    private Sprite croppedBowlEmptySprite;
    private Sprite croppedBowlHalfSprite;
    private Sprite croppedBowlFullSprite;
    private Sprite croppedFallingBaksoSprite;

    public Action<float> OnConsciousnessReward;

    /// <summary>
    /// Menjeda sementara timer & jatuhnya bakso saat reel sedang di-preview/scroll oleh user.
    /// </summary>
    public void SetGameplayPaused(bool paused)
    {
        isGameplayPaused = paused;
    }

    public void AutoBindExistingUI()
    {
        if (backgroundPanel == null) backgroundPanel = GetComponent<Image>();

        if (instructionText == null)
        {
            Transform t = transform.Find("Bakso_Title");
            if (t != null) instructionText = t.GetComponent<Text>();
        }

        if (scoreAndTimerText == null)
        {
            Transform t = transform.Find("Bakso_Score");
            if (t != null) scoreAndTimerText = t.GetComponent<Text>();
        }

        if (playAreaRect == null)
        {
            Transform t = transform.Find("Bakso_PlayArea");
            if (t != null) playAreaRect = t.GetComponent<RectTransform>();
        }

        if (playAreaRect != null && bowlRect == null)
        {
            Transform t = playAreaRect.Find("Mangkok_Player");
            if (t != null) bowlRect = t.GetComponent<RectTransform>();
        }

        if (playAreaRect != null && baksoTemplateRect == null)
        {
            Transform t = playAreaRect.Find("Bakso_Item_Template");
            if (t == null) t = playAreaRect.Find("Bakso_Item");
            if (t != null) baksoTemplateRect = t.GetComponent<RectTransform>();
        }

        // Cari Bakso_ResultOverlay baik di dalam playAreaRect maupun di transform
        if (resultOverlayPanel == null)
        {
            if (playAreaRect != null)
            {
                Transform t = playAreaRect.Find("Bakso_ResultOverlay");
                if (t != null) resultOverlayPanel = t.gameObject;
            }
            if (resultOverlayPanel == null)
            {
                Transform t = transform.Find("Bakso_ResultOverlay");
                if (t != null) resultOverlayPanel = t.gameObject;
            }
        }

        if (resultOverlayPanel != null && resultOverlayText == null)
        {
            resultOverlayText = resultOverlayPanel.GetComponentInChildren<Text>(true);
        }

        if (!Application.isPlaying)
        {
            EnsureBaksoTemplateInPlayArea();
            ApplySpritesToHierarchyInEditOrPlayMode();
        }
    }

    public void BuildPlaceholderUI()
    {
        AutoBindExistingUI();

        if (backgroundPanel == null)
        {
            backgroundPanel = gameObject.AddComponent<Image>();
            backgroundPanel.color = new Color(0.24f, 0.14f, 0.10f, 1f);
            backgroundPanel.raycastTarget = true;
        }

        if (instructionText == null)
        {
            instructionText = PhoneUIHelper.CreateText(
                "Bakso_Title",
                transform,
                "🍜 AMBIL BAKSO\nSEBANYAK-BANYAKNYA!",
                new Color(1f, 0.88f, 0.4f),
                new Vector2(0.06f, 0.81f),
                new Vector2(0.94f, 0.92f),
                TextAnchor.MiddleCenter,
                90
            );
        }

        if (scoreAndTimerText == null)
        {
            scoreAndTimerText = PhoneUIHelper.CreateText(
                "Bakso_Score",
                transform,
                "⏱ 10.0s  |  Bakso: 0",
                Color.white,
                new Vector2(0.06f, 0.72f),
                new Vector2(0.94f, 0.80f),
                TextAnchor.MiddleCenter,
                85
            );
        }

        if (playAreaRect == null)
        {
            playAreaRect = PhoneUIHelper.CreatePanel(
                "Bakso_PlayArea",
                transform,
                new Color(0.16f, 0.09f, 0.06f, 1f),
                new Vector2(0.05f, 0.08f),
                new Vector2(0.95f, 0.70f)
            );
            playAreaRect.GetComponent<Image>().raycastTarget = false;
        }

        if (bowlRect == null && playAreaRect != null)
        {
            bowlRect = PhoneUIHelper.CreatePanel(
                "Mangkok_Player",
                playAreaRect,
                Color.white,
                new Vector2(0.32f, 0.04f),
                new Vector2(0.68f, 0.24f)
            );
            bowlRect.GetComponent<Image>().raycastTarget = false;

            PhoneUIHelper.CreateText(
                "Mangkok_Label",
                bowlRect,
                "🥣 MANGKOK",
                new Color(0.15f, 0.15f, 0.2f),
                new Vector2(0.04f, 0.05f),
                new Vector2(0.96f, 0.95f),
                TextAnchor.MiddleCenter,
                65
            );
        }

        EnsureBaksoTemplateInPlayArea();
        ApplySpritesToHierarchyInEditOrPlayMode();
        EnsureResultOverlayInsidePlayArea();
    }

    private void EnsureBaksoTemplateInPlayArea()
    {
        if (playAreaRect == null) return;

        if (baksoTemplateRect == null)
        {
            Transform existing = playAreaRect.Find("Bakso_Item_Template");
            if (existing == null) existing = playAreaRect.Find("Bakso_Item");
            if (existing != null) baksoTemplateRect = existing.GetComponent<RectTransform>();
        }

        if (baksoTemplateRect == null)
        {
            baksoTemplateRect = PhoneUIHelper.CreatePanel(
                "Bakso_Item_Template",
                playAreaRect,
                Color.white,
                new Vector2(0.415f, 0.68f),
                new Vector2(0.585f, 0.85f)
            );
            Image img = baksoTemplateRect.GetComponent<Image>();
            if (img != null)
            {
                img.raycastTarget = false;
                img.preserveAspect = true;
            }
        }
    }

    private void ApplySpritesToHierarchyInEditOrPlayMode()
    {
        AutoBindBaksoSpritesInEditor();

        // 1. Pasang langsung gambar Mangkok Default (mangkok1.png) ke objek Mangkok_Player di Hierarchy!
        UpdateBowlVisualByCaughtCount();

        // 2. Pasang langsung gambar Bakso (Tak berjudul58_20261127123934.png) ke objek Bakso_Item_Template di Hierarchy!
        if (baksoTemplateRect != null)
        {
            Image baksoImg = baksoTemplateRect.GetComponent<Image>();
            if (baksoImg != null)
            {
                Sprite baksoSpr = GetEffectiveBaksoSprite();
                if (baksoSpr != null)
                {
                    baksoImg.sprite = baksoSpr;
                    baksoImg.color = Color.white;
                    baksoImg.preserveAspect = true;
                }
                baksoImg.raycastTarget = false;
            }
        }
    }

    private void EnsureResultOverlayInsidePlayArea()
    {
        Transform targetParent = playAreaRect != null ? playAreaRect : transform;

        if (resultOverlayPanel == null)
        {
            RectTransform overlayRt = PhoneUIHelper.CreatePanel(
                "Bakso_ResultOverlay",
                targetParent,
                new Color(0.08f, 0.05f, 0.03f, 0.95f),
                Vector2.zero,
                Vector2.one
            );
            overlayRt.GetComponent<Image>().raycastTarget = false;
            resultOverlayPanel = overlayRt.gameObject;

            resultOverlayText = PhoneUIHelper.CreateText(
                "Result_Text",
                overlayRt,
                "WAKTU HABIS!\n\nDapat: 0 Bakso",
                new Color(1f, 0.9f, 0.35f),
                new Vector2(0.06f, 0.12f),
                new Vector2(0.94f, 0.88f),
                TextAnchor.MiddleCenter,
                110
            );

            resultOverlayPanel.SetActive(false);
        }
        else
        {
            if (resultOverlayText == null)
            {
                resultOverlayText = resultOverlayPanel.GetComponentInChildren<Text>(true);
            }
        }
    }

    private void AutoBindBaksoSpritesInEditor()
    {
#if UNITY_EDITOR
        if (bowlEmptySprite == null)
            bowlEmptySprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprite/Ingame/mangkok1.png");
        if (bowlHalfSprite == null)
            bowlHalfSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprite/Ingame/mangkok2.png");
        if (bowlFullSprite == null)
            bowlFullSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprite/Ingame/mangkok3.png");
        if (fallingBaksoSprite == null)
            fallingBaksoSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprite/Ingame/Tak berjudul58_20261127123934.png");
#endif
    }

    /// <summary>
    /// Karena file PNG mangkok (375x666) dan bakso (1080x1920) diekspor di atas kanvas layar HP penuh yang transparan,
    /// saat Play Mode kita bisa memotong (crop) bagian transparan kosongnya agar ukuran mangkok & bakso pas memenuhi kotak RectTransform.
    /// Di Edit Mode, tetap gunakan asset Sprite asli dari Project supaya tersimpan permanen di Inspector/Hierarchy tanpa hilang!
    /// </summary>
    private Sprite GetEffectiveBowlSprite(Sprite sourceAsset, ref Sprite runtimeCroppedCache, Rect tightPixelRect, Vector2 pivot)
    {
        return sourceAsset;
    }

    private Sprite GetEffectiveBaksoSprite()
    {
        return fallingBaksoSprite;
    }

    private void OnValidate()
    {
        if (consciousnessPerBakso < 3.5f)
        {
            consciousnessPerBakso = 3.6f;
            sessionCompleteBonus = 14.0f;
        }
        AutoBindBaksoSpritesInEditor();
        AutoBindExistingUI();
        if (!Application.isPlaying)
        {
            ApplySpritesToHierarchyInEditOrPlayMode();
        }
    }

    private void Awake()
    {
        if (consciousnessPerBakso < 3.5f)
        {
            consciousnessPerBakso = 3.6f;
            sessionCompleteBonus = 14.0f;
        }
        AutoBindBaksoSpritesInEditor();
        BuildPlaceholderUI();
        CacheHierarchyCustomDefaults();
    }

    private void CacheHierarchyCustomDefaults()
    {
        if (hasCachedCustomDefaults) return;

        if (instructionText != null && !string.IsNullOrEmpty(instructionText.text))
        {
            cachedCustomInstructionText = instructionText.text;
            cachedCustomInstructionColor = instructionText.color;
        }

        if (bowlRect != null && playAreaRect != null)
        {
            cachedCustomBowlLocalY = bowlRect.localPosition.y;
            Rect area = playAreaRect.rect;
            if (area.height > 1f)
            {
                cachedCustomBowlNormalizedY = Mathf.Clamp((cachedCustomBowlLocalY - area.yMin) / area.height, 0.04f, 0.45f);
            }
            hasCachedCustomBowlY = true;
        }

        hasCachedCustomDefaults = true;
    }

    private void OnEnable()
    {
        // Pastikan setiap kali panel Bakso aktif (baik dari Swipe maupun dinyalakan saat tes), game di-reset dengan benar
        if (Application.isPlaying)
        {
            ResetMinigame();
        }
    }

    public void ResetMinigame()
    {
        BuildPlaceholderUI();
        CacheHierarchyCustomDefaults();
        ClearAllBaksos();

        caughtCount = 0;
        remainingTime = Mathf.Max(1f, gameDuration);
        isSessionFinished = false;
        isInitializedForPlay = true;
        isGameplayPaused = false;
        spawnTimer = 0.25f;
        bowlNormalizedX = 0.5f;

        if (instructionText != null)
        {
            instructionText.text = !string.IsNullOrEmpty(cachedCustomInstructionText)
                ? cachedCustomInstructionText
                : "🍜 AMBIL BAKSO\nSEBANYAK-BANYAKNYA!";
            instructionText.color = cachedCustomInstructionColor;
        }

        if (bowlRect != null)
        {
            bowlRect.gameObject.SetActive(true);
        }

        // Sembunyikan objek template bakso di Hierarchy saat Play Mode berjalan (karena dipakai sebagai cetakan/prefab jatuh)
        if (baksoTemplateRect != null && Application.isPlaying)
        {
            baksoTemplateRect.gameObject.SetActive(false);
        }

        if (resultOverlayPanel != null)
        {
            resultOverlayPanel.SetActive(false);
        }

        UpdateBowlVisualByCaughtCount();
        UpdateBowlPositionInPlayArea();
        UpdateScoreAndTimerUI();
    }

    private void UpdateBowlVisualByCaughtCount()
    {
        if (bowlRect == null) return;

        Image bowlImg = bowlRect.GetComponent<Image>();
        if (bowlImg == null) return;

        // Aturan ganti gambar mangkok:
        // - Default awal (0 - 2 bakso): mangkok1.png (bowlEmptySprite)
        // - Jika sudah keisi >= 3 bakso (3 - 6 bakso): ganti ke mangkok2.png (bowlHalfSprite)
        // - Jika sudah >= 6 (atau > 6) bakso: ganti ke mangkok3.png (bowlFullSprite)
        // Catatan: semua 3 gambar mangkok (375x666) memakai kotak crop tinggi yang sama (x=82, y=150, w=208, h=196)
        // dengan dasar mangkok di bagian bawah supaya saat berganti dari mangkok 1 -> 2 -> 3 ukuran mangkok tidak berubah/loncat!
        Rect commonBowlCropRect = new Rect(82f, 150f, 208f, 196f);
        Vector2 commonBowlPivot = new Vector2(0.5f, 0.35f);

        Sprite targetBowlSprite = null;
        if (caughtCount >= 6 && bowlFullSprite != null)
        {
            targetBowlSprite = GetEffectiveBowlSprite(bowlFullSprite, ref croppedBowlFullSprite, commonBowlCropRect, commonBowlPivot);
        }
        else if (caughtCount >= 3 && bowlHalfSprite != null)
        {
            targetBowlSprite = GetEffectiveBowlSprite(bowlHalfSprite, ref croppedBowlHalfSprite, commonBowlCropRect, commonBowlPivot);
        }
        else if (bowlEmptySprite != null)
        {
            targetBowlSprite = GetEffectiveBowlSprite(bowlEmptySprite, ref croppedBowlEmptySprite, commonBowlCropRect, commonBowlPivot);
        }

        if (targetBowlSprite != null)
        {
            bowlImg.sprite = targetBowlSprite;
            bowlImg.color = Color.white;
            bowlImg.type = Image.Type.Simple;

            Transform lbl = bowlRect.Find("Mangkok_Label");
            if (lbl != null)
            {
                lbl.gameObject.SetActive(false);
            }
        }
    }

    private void OnDisable()
    {
        ClearAllBaksos();
    }

    private void Update()
    {
        if (!isInitializedForPlay)
        {
            ResetMinigame();
        }

        if (isGameplayPaused || isSessionFinished) return;
        if (playAreaRect == null || bowlRect == null) return;

        // Hitung mundur timer
        remainingTime -= Time.deltaTime;
        if (remainingTime <= 0f)
        {
            remainingTime = 0f;
            FinishBaksoSession();
            return;
        }

        UpdateScoreAndTimerUI();

        // Spawn bakso berkala
        spawnTimer -= Time.deltaTime;
        if (spawnTimer <= 0f)
        {
            spawnTimer = spawnInterval;
            SpawnBakso();
        }

        UpdateFallingBaksos();
    }

    private void FinishBaksoSession()
    {
        isSessionFinished = true;
        ClearAllBaksos();

        if (caughtCount >= 5)
        {
            OnConsciousnessReward?.Invoke(sessionCompleteBonus);
        }

        // 1. Tampilkan hasil di teks atas (yang sudah pasti terlihat di layar)
        if (instructionText != null)
        {
            instructionText.text = "⏱ WAKTU HABIS!";
            instructionText.color = new Color(1f, 0.45f, 0.4f);
        }

        if (scoreAndTimerText != null)
        {
            scoreAndTimerText.text = $"🎉 DAPAT {caughtCount} BAKSO!";
            scoreAndTimerText.color = new Color(0.35f, 1f, 0.55f);
        }

        // 2. Sembunyikan mangkok dan tampilkan panel Result tepat di tengah area bermain
        if (bowlRect != null)
        {
            bowlRect.gameObject.SetActive(false);
        }

        EnsureResultOverlayInsidePlayArea();
        if (resultOverlayPanel != null)
        {
            resultOverlayPanel.SetActive(true);
            resultOverlayPanel.transform.SetAsLastSibling();

            if (resultOverlayText != null)
            {
                resultOverlayText.text = $"⏱ WAKTU HABIS!\n\nKAMU DAPAT:\n{caughtCount} BAKSO";
            }
        }

        Debug.Log($"<color=lime>[Minigame Bakso]</color> Waktu Habis! Result: Dapat {caughtCount} Bakso.");
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (isGameplayPaused || isSessionFinished) return;
        MoveBowlToPointer(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (isGameplayPaused || isSessionFinished) return;
        MoveBowlToPointer(eventData);
    }

    private void MoveBowlToPointer(PointerEventData eventData)
    {
        if (playAreaRect == null) return;

        Camera cam = eventData.pressEventCamera != null ? eventData.pressEventCamera : Camera.main;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            playAreaRect,
            eventData.position,
            cam,
            out Vector2 localPoint))
        {
            Rect r = playAreaRect.rect;
            if (r.width > 1f)
            {
                float normX = (localPoint.x - r.xMin) / r.width;
                bowlNormalizedX = Mathf.Clamp(normX, 0.14f, 0.86f);
                UpdateBowlPositionInPlayArea();
            }
        }
    }

    private void UpdateBowlPositionInPlayArea()
    {
        if (bowlRect == null || playAreaRect == null) return;

        Rect area = playAreaRect.rect;
        if (area.width > 1f && area.height > 1f)
        {
            // Hanya gerakkan posisi X mangkok di dalam koordinat lokal playAreaRect;
            // kunci posisi Y sesuai yang sudah diatur user di Hierarchy!
            float targetLocalX = Mathf.Lerp(area.xMin, area.xMax, bowlNormalizedX);
            float targetLocalY = hasCachedCustomBowlY
                ? cachedCustomBowlLocalY
                : Mathf.Lerp(area.yMin, area.yMax, 0.14f);

            Vector3 pos = bowlRect.localPosition;
            pos.x = targetLocalX;
            pos.y = targetLocalY;
            pos.z = 0f;
            bowlRect.localPosition = pos;
        }
    }

    private void SpawnBakso()
    {
        if (playAreaRect == null) return;

        float randomX = UnityEngine.Random.Range(0.12f, 0.88f);
        float startY = 0.92f;

        RectTransform baksoRect = null;
        Sprite effectiveBaksoSprite = GetEffectiveBaksoSprite();

        // Jika ada Bakso_Item_Template di Hierarchy, duplikat dari template tersebut agar ukuran/scale yang diatur user di Hierarchy ikut terpakai!
        if (baksoTemplateRect != null)
        {
            GameObject cloneObj = Instantiate(baksoTemplateRect.gameObject, playAreaRect);
            cloneObj.name = "Bakso_Item_Active";
            cloneObj.SetActive(true);
            baksoRect = cloneObj.GetComponent<RectTransform>();
        }
        else
        {
            float halfSize = 0.085f;
            baksoRect = PhoneUIHelper.CreatePanel(
                "Bakso_Item_Active",
                playAreaRect,
                effectiveBaksoSprite != null ? Color.white : new Color(0.68f, 0.45f, 0.32f, 1f),
                new Vector2(randomX - halfSize, startY - halfSize),
                new Vector2(randomX + halfSize, startY + halfSize)
            );
        }

        Image baksoImg = baksoRect.GetComponent<Image>();
        if (baksoImg != null)
        {
            baksoImg.raycastTarget = false;
            if (effectiveBaksoSprite != null)
            {
                baksoImg.sprite = effectiveBaksoSprite;
                baksoImg.color = Color.white;
                baksoImg.preserveAspect = true;
            }
        }

        PositionItemInPlayArea(baksoRect, new Vector2(randomX, startY));

        activeBaksos.Add(new FallingBakso
        {
            rect = baksoRect,
            normalizedPos = new Vector2(randomX, startY)
        });
    }

    private void PositionItemInPlayArea(RectTransform itemRect, Vector2 normPos)
    {
        if (itemRect == null || playAreaRect == null) return;

        Rect area = playAreaRect.rect;
        if (area.width > 1f && area.height > 1f)
        {
            float lx = Mathf.Lerp(area.xMin, area.xMax, normPos.x);
            float ly = Mathf.Lerp(area.yMin, area.yMax, normPos.y);
            itemRect.localPosition = new Vector3(lx, ly, 0f);
        }
    }

    private void UpdateFallingBaksos()
    {
        float catchTargetNormY = hasCachedCustomBowlY ? cachedCustomBowlNormalizedY : 0.14f;

        // Hitung lebar & tinggi area tangkapan secara proporsional mengikuti ukuran Mangkok_Player yang diatur user di Hierarchy!
        float catchHalfWidthNorm = 0.18f;
        float catchHalfHeightNorm = 0.12f;
        if (bowlRect != null && playAreaRect != null)
        {
            Rect area = playAreaRect.rect;
            if (area.width > 1f && area.height > 1f)
            {
                float effectiveBowlW = bowlRect.rect.width * Mathf.Abs(bowlRect.localScale.x);
                float effectiveBowlH = bowlRect.rect.height * Mathf.Abs(bowlRect.localScale.y);
                if (effectiveBowlW > 1f)
                    catchHalfWidthNorm = Mathf.Clamp((effectiveBowlW / area.width) * 0.55f, 0.12f, 0.45f);
                if (effectiveBowlH > 1f)
                    catchHalfHeightNorm = Mathf.Clamp((effectiveBowlH / area.height) * 0.45f, 0.08f, 0.35f);
            }
        }

        for (int i = activeBaksos.Count - 1; i >= 0; i--)
        {
            FallingBakso item = activeBaksos[i];
            if (item.rect == null)
            {
                activeBaksos.RemoveAt(i);
                continue;
            }

            item.normalizedPos.y -= fallSpeedNormalized * Time.deltaTime;
            PositionItemInPlayArea(item.rect, item.normalizedPos);

            // Deteksi tangkapan mangkok
            bool overlapX = Mathf.Abs(item.normalizedPos.x - bowlNormalizedX) <= catchHalfWidthNorm;
            bool overlapY = Mathf.Abs(item.normalizedPos.y - catchTargetNormY) <= catchHalfHeightNorm;

            if (overlapX && overlapY)
            {
                caughtCount++;
                UpdateBowlVisualByCaughtCount();
                OnConsciousnessReward?.Invoke(consciousnessPerBakso);
                UpdateScoreAndTimerUI();

                Destroy(item.rect.gameObject);
                activeBaksos.RemoveAt(i);
                continue;
            }

            if (item.normalizedPos.y < -0.05f)
            {
                Destroy(item.rect.gameObject);
                activeBaksos.RemoveAt(i);
            }
        }
    }

    private void UpdateScoreAndTimerUI()
    {
        if (scoreAndTimerText != null)
        {
            scoreAndTimerText.color = Color.white;
            scoreAndTimerText.text = $"⏱ {remainingTime:F1}s   |   Bakso: {caughtCount}";
        }
    }

    private void ClearAllBaksos()
    {
        for (int i = 0; i < activeBaksos.Count; i++)
        {
            if (activeBaksos[i].rect != null)
            {
                if (Application.isPlaying)
                    Destroy(activeBaksos[i].rect.gameObject);
                else
                    DestroyImmediate(activeBaksos[i].rect.gameObject);
            }
        }
        activeBaksos.Clear();
    }
}
