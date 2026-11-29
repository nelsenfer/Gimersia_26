
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public class MainMenuController : MonoBehaviour
{
    private const string VolumeKey = "MasterVolume";

    [Header("Scene Settings")]
    [SerializeField] private string gameplaySceneName = "GameplayScene";

    [Header("Main Menu Objects")]
    [SerializeField] private GameObject background;
    [SerializeField] private GameObject menuPole;
    [SerializeField] private GameObject gameTitle;

    [Header("Level Selection")]
    [SerializeField] private GameObject levelBackground;
    [SerializeField] private GameObject levelPanel;

    [Header("Settings Panel")]
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private Slider masterVolumeSlider;

    [Header("Credits Panel")]
    [SerializeField] private GameObject creditPanel;

    private void Start()
    {
        // Tampilkan Main Menu saat permainan dimulai
        SetMainMenuVisible(true);

        // Sembunyikan panel Level saat awal
        if (levelBackground != null)
            levelBackground.SetActive(false);

        if (levelPanel != null)
            levelPanel.SetActive(false);

        // Sembunyikan panel lainnya saat awal
        if (settingsPanel != null)
            settingsPanel.SetActive(false);

        if (creditPanel != null)
            creditPanel.SetActive(false);

        // Load saved master volume
        float savedVolume = PlayerPrefs.GetFloat(
            VolumeKey, 1f
        );

        AudioListener.volume = savedVolume;

        // Initialize volume slider
        if (masterVolumeSlider != null)
        {
            masterVolumeSlider.minValue = 0f;
            masterVolumeSlider.maxValue = 1f;

            masterVolumeSlider.SetValueWithoutNotify(
                savedVolume
            );

            masterVolumeSlider.onValueChanged.AddListener(
                SetMasterVolume
            );
        }
    }

    private void Update()
    {
        // ESC untuk menutup Level Panel
        if (levelPanel == null || !levelPanel.activeSelf)
            return;

        if (Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CloseLevelPanel();

            Debug.Log(
                "[MainMenu] Kembali ke Main Menu menggunakan ESC."
            );
        }
    }

    // SHOW OR HIDE MAIN MENU OBJECTS
    private void SetMainMenuVisible(bool visible)
    {
        if (background != null)
            background.SetActive(visible);

        if (menuPole != null)
            menuPole.SetActive(visible);

        if (gameTitle != null)
            gameTitle.SetActive(visible);
    }

    // PLAY BUTTON: OPEN LEVEL PANEL
    public void OpenLevelPanel()
    {
        // Matikan seluruh elemen Main Menu
        SetMainMenuVisible(false);

        // Tutup panel lainnya
        if (settingsPanel != null)
            settingsPanel.SetActive(false);

        if (creditPanel != null)
            creditPanel.SetActive(false);

        // Tampilkan Level Background terlebih dahulu
        if (levelBackground != null)
        {
            levelBackground.SetActive(true);

            // Atur background berada di belakang Level Panel
            levelBackground.transform.SetAsLastSibling();
        }
        else
        {
            Debug.LogWarning(
                "[MainMenu] Level Background belum dihubungkan!"
            );
        }

        // Tampilkan Level Panel di atas background
        if (levelPanel != null)
        {
            levelPanel.SetActive(true);

            // Pastikan Level Panel berada paling depan
            levelPanel.transform.SetAsLastSibling();

            Debug.Log(
                "[MainMenu] Level Background dan Level Panel dibuka."
            );
        }
        else
        {
            Debug.LogError(
                "[MainMenu] Level Panel belum dihubungkan!"
            );
        }
    }

    // BACK BUTTON / ESC
    public void CloseLevelPanel()
    {
        // Sembunyikan Level Panel
        if (levelPanel != null)
            levelPanel.SetActive(false);

        // Sembunyikan Level Background
        if (levelBackground != null)
            levelBackground.SetActive(false);

        // Kembalikan Main Menu
        SetMainMenuVisible(true);

        Debug.Log("[MainMenu] Kembali ke Main Menu.");
    }

    // START GAME
    public void PlayGame()
    {
        if (!Application.CanStreamedLevelBeLoaded(gameplaySceneName))
        {
            Debug.LogError(
                "Gameplay Scene tidak ditemukan: " +
                gameplaySceneName
            );

            return;
        }

        PlayerPrefs.Save();

        Debug.Log("[MainMenu] Starting Gameplay...");

        SceneManager.LoadScene(gameplaySceneName);
    }

    // SETTINGS BUTTON
    public void OpenSettings()
    {
        if (creditPanel != null)
            creditPanel.SetActive(false);

        if (settingsPanel != null)
        {
            settingsPanel.SetActive(true);
            settingsPanel.transform.SetAsLastSibling();
        }
    }

    // CLOSE SETTINGS
    public void CloseSettings()
    {
        if (settingsPanel != null)
            settingsPanel.SetActive(false);
    }

    // CREDITS BUTTON
    public void OpenCredits()
    {
        if (settingsPanel != null)
            settingsPanel.SetActive(false);

        if (creditPanel != null)
        {
            creditPanel.SetActive(true);
            creditPanel.transform.SetAsLastSibling();
        }
    }

    // CLOSE CREDITS
    public void CloseCredits()
    {
        if (creditPanel != null)
            creditPanel.SetActive(false);
    }

    // MASTER VOLUME
    public void SetMasterVolume(float value)
    {
        AudioListener.volume = Mathf.Clamp01(value);

        PlayerPrefs.SetFloat(
            VolumeKey,
            AudioListener.volume
        );

        PlayerPrefs.Save();
    }

    // EXIT BUTTON
    public void QuitGame()
    {
        Debug.Log("Closing Game...");

        PlayerPrefs.Save();

        Application.Quit();
    }

    private void OnDestroy()
    {
        if (masterVolumeSlider != null)
        {
            masterVolumeSlider.onValueChanged.RemoveListener(
                SetMasterVolume
            );
        }
    }
}
