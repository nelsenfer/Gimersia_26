
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public class MainMenuController : MonoBehaviour
{
    private const string VolumeKey = "MasterVolume";
    private const string SelectedLevelKey = "SelectedLevel";
    private const string HighestUnlockedLevelKey = "HighestUnlockedLevel";

    // Reset progres hanya saat aplikasi/game baru dimulai.
    // Tidak dipanggil ketika berpindah scene atau kembali ke Main Menu.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetLevelProgressOnSessionStart()
    {
        PlayerPrefs.SetInt(HighestUnlockedLevelKey, 1);
        PlayerPrefs.SetInt(SelectedLevelKey, 1);
        PlayerPrefs.Save();

        Debug.Log(
            "[MainMenu] Sesi baru dimulai. " +
            "Level 1 terbuka, Level 2 dan 3 terkunci."
        );
    }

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
        // Tampilkan Main Menu saat permainan dimulai.
        SetMainMenuVisible(true);

        // Sembunyikan panel Level saat awal.
        if (levelBackground != null)
            levelBackground.SetActive(false);

        if (levelPanel != null)
            levelPanel.SetActive(false);

        // Sembunyikan panel lainnya saat awal.
        if (settingsPanel != null)
            settingsPanel.SetActive(false);

        if (creditPanel != null)
            creditPanel.SetActive(false);

        // Load saved master volume.
        float savedVolume = PlayerPrefs.GetFloat(VolumeKey, 1f);

        AudioListener.volume = savedVolume;

        // Initialize volume slider.
        if (masterVolumeSlider != null)
        {
            masterVolumeSlider.minValue = 0f;
            masterVolumeSlider.maxValue = 1f;

            masterVolumeSlider.SetValueWithoutNotify(savedVolume);

            masterVolumeSlider.onValueChanged.AddListener(SetMasterVolume);
        }
    }

    private void Update()
    {
        // ESC untuk menutup Level Panel.
        if (levelPanel == null || !levelPanel.activeSelf)
            return;

        if (Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CloseLevelPanel();

            Debug.Log("[MainMenu] Kembali ke Main Menu menggunakan ESC.");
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
        SetMainMenuVisible(false);

        if (settingsPanel != null)
            settingsPanel.SetActive(false);

        if (creditPanel != null)
            creditPanel.SetActive(false);

        if (levelBackground != null)
        {
            levelBackground.SetActive(true);
            levelBackground.transform.SetAsLastSibling();
        }
        else
        {
            Debug.LogWarning(
                "[MainMenu] Level Background belum dihubungkan!"
            );
        }

        if (levelPanel != null)
        {
            levelPanel.SetActive(true);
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
        if (levelPanel != null)
            levelPanel.SetActive(false);

        if (levelBackground != null)
            levelBackground.SetActive(false);

        SetMainMenuVisible(true);

        Debug.Log("[MainMenu] Kembali ke Main Menu.");
    }

    // SELECT LEVEL
    public void PlaySelectedLevel(int levelNumber)
    {
        if (levelNumber < 1 || levelNumber > 3)
        {
            Debug.LogWarning(
                "[Level Selection] Nomor level tidak valid!"
            );

            return;
        }

        // Periksa level tertinggi yang sudah terbuka.
        int highestUnlockedLevel = PlayerPrefs.GetInt(
            HighestUnlockedLevelKey, 1
        );

        // Tolak jika level masih terkunci.
        if (levelNumber > highestUnlockedLevel)
        {
            Debug.LogWarning(
                "[Level Selection] Level " +
                levelNumber + " masih terkunci!"
            );

            return;
        }

        // Simpan level yang dipilih.
        PlayerPrefs.SetInt(SelectedLevelKey, levelNumber);
        PlayerPrefs.Save();

        Debug.Log(
            "[Level Selection] Level " + levelNumber + " dipilih."
        );

        // Masuk ke GameplayScene yang sama.
        PlayGame();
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

        PlayerPrefs.SetFloat(VolumeKey, AudioListener.volume);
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
            masterVolumeSlider.onValueChanged.RemoveListener(SetMasterVolume);
        }
    }
}
