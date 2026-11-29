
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
    [SerializeField] private GameObject[] mainMenuObjects;

    [Header("Level Panel")]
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

        // Sembunyikan semua panel saat awal
        if (levelPanel != null)
            levelPanel.SetActive(false);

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

    // DETECT ESCAPE KEY
    private void Update()
    {
        // ESC hanya berfungsi ketika Level Panel terbuka
        if (levelPanel == null || !levelPanel.activeSelf)
            return;

        if (Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CloseLevelPanel();

            Debug.Log(
                "[MainMenu] Level Panel ditutup menggunakan ESC."
            );
        }
    }

    // SHOW OR HIDE MAIN MENU
    private void SetMainMenuVisible(bool visible)
    {
        if (mainMenuObjects == null)
            return;

        foreach (GameObject menuObject in mainMenuObjects)
        {
            if (menuObject != null)
                menuObject.SetActive(visible);
        }
    }

    // PLAY BUTTON: OPEN LEVEL PANEL
    public void OpenLevelPanel()
    {
        if (settingsPanel != null)
            settingsPanel.SetActive(false);

        if (creditPanel != null)
            creditPanel.SetActive(false);

        // Matikan tampilan Main Menu
        SetMainMenuVisible(false);

        // Tampilkan Level Panel
        if (levelPanel != null)
        {
            levelPanel.SetActive(true);

            Debug.Log("[MainMenu] Level Panel berhasil dibuka.");
        }
        else
        {
            Debug.LogError(
                "[MainMenu] Level Panel belum dihubungkan!"
            );
        }
    }

    // BACK BUTTON / ESC: RETURN TO MAIN MENU
    public void CloseLevelPanel()
    {
        if (levelPanel != null)
            levelPanel.SetActive(false);

        SetMainMenuVisible(true);

        Debug.Log("[MainMenu] Kembali ke Main Menu.");
    }

    // START GAME: DIPANGGIL DARI LEVEL PANEL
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
            settingsPanel.SetActive(true);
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
            creditPanel.SetActive(true);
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
