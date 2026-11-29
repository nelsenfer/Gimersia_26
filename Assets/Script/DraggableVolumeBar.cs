
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class DraggableVolumeBar :
    MonoBehaviour,
    IPointerDownHandler,
    IDragHandler,
    IPointerUpHandler
{
    [Header("Bar Settings")]
    [SerializeField] private Image fillImage;

    [Header("Volume Settings")]
    [SerializeField] private string volumeKey = "SoundVolume";
    [SerializeField, Range(0f, 1f)]
    private float defaultVolume = 1f;

    [Header("Audio Sources")]
    [SerializeField] private AudioSource[] audioSources;

    private RectTransform barRect;
    private float currentVolume;

    public void ConfigureBar(Image fill, string prefKey, float defaultVal = 1f)
    {
        fillImage = fill;
        volumeKey = prefKey;
        defaultVolume = defaultVal;

        if (barRect == null) barRect = GetComponent<RectTransform>();
        if (fillImage != null)
        {
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImage.raycastTarget = false;

            currentVolume = PlayerPrefs.GetFloat(volumeKey, defaultVolume);
            SetVolume(currentVolume);
        }
    }

    private void Awake()
    {
        barRect = GetComponent<RectTransform>();

        // Jika objek ini bernama "Music", pastikan volumeKey-nya menggunakan "MusicVolume" agar terpisah dari SoundVolume!
        if (gameObject.name.IndexOf("Music", System.StringComparison.OrdinalIgnoreCase) >= 0 &&
            (string.IsNullOrEmpty(volumeKey) || volumeKey.IndexOf("Sound", System.StringComparison.OrdinalIgnoreCase) >= 0))
        {
            volumeKey = "MusicVolume";
        }

        if (fillImage == null)
        {
            Debug.LogError(
                "[DraggableVolumeBar] Fill Image belum dihubungkan!",
                this
            );

            enabled = false;
            return;
        }

        // Configure fill image
        fillImage.type = Image.Type.Filled;
        fillImage.fillMethod = Image.FillMethod.Horizontal;
        fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;

        // Biar input diterima oleh bar induk
        fillImage.raycastTarget = false;

        // Load saved volume
        currentVolume = PlayerPrefs.GetFloat(
            volumeKey,
            defaultVolume
        );

        SetVolume(currentVolume);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        UpdateVolumeFromMouse(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        UpdateVolumeFromMouse(eventData);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        PlayerPrefs.SetFloat(volumeKey, currentVolume);
        PlayerPrefs.Save();

        Debug.Log(
            "[" + volumeKey + "] Volume: " +
            Mathf.RoundToInt(currentVolume * 100f) + "%"
        );
    }

    private void UpdateVolumeFromMouse(
        PointerEventData eventData)
    {
        Vector2 localPoint;

        bool insideRect =
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                barRect,
                eventData.position,
                eventData.pressEventCamera,
                out localPoint
            );

        if (!insideRect || barRect.rect.width <= 0f)
            return;

        float normalizedValue = Mathf.InverseLerp(
            barRect.rect.xMin,
            barRect.rect.xMax,
            localPoint.x
        );

        SetVolume(normalizedValue);
    }

    private void SetVolume(float value)
    {
        currentVolume = Mathf.Clamp01(value);

        // Update visual bar
        fillImage.fillAmount = currentVolume;

        // Jika bar ini mengatur MusicVolume, langsung terapkan secara real-time ke BGM GameplayAudioManager!
        if (!string.IsNullOrEmpty(volumeKey) &&
            volumeKey.IndexOf("Music", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            GameplayAudioManager.SetMusicVolumeMultiplier(currentVolume);
        }
        // Jika bar ini mengatur SoundVolume / MasterVolume, langsung terapkan juga ke AudioListener.volume
        // agar seluruh suara 2D & 3D (termasuk mobil NPC, mesin player, & SFX HP di GameplayScene) ikut berubah real-time!
        else if (string.IsNullOrEmpty(volumeKey) ||
                 volumeKey.IndexOf("Sound", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                 volumeKey.IndexOf("Master", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            AudioListener.volume = currentVolume;
        }

        // Update all assigned audio sources
        if (audioSources != null)
        {
            foreach (AudioSource source in audioSources)
            {
                if (source != null)
                {
                    source.volume = currentVolume;
                }
            }
        }
    }
}
