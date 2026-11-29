
using UnityEngine;
using UnityEngine.UI;

public class LevelUnlockButton : MonoBehaviour
{
    private const string HighestUnlockedLevelKey = "HighestUnlockedLevel";

    [Header("Level References")]
    [SerializeField] private Button levelButton;
    [SerializeField] private GameObject darkFog;

    [Header("Level Settings")]
    [SerializeField, Range(1, 3)] private int levelNumber = 1;

    private bool isUnlocked;

    private void Awake()
    {
        if (levelButton == null)
            levelButton = GetComponent<Button>();
    }

    private void OnEnable()
    {
        RefreshUnlockState();
    }

    // Membaca progres level yang tersimpan.
    public void RefreshUnlockState()
    {
        int highestUnlockedLevel = PlayerPrefs.GetInt(
            HighestUnlockedLevelKey,
            1
        );

        isUnlocked = levelNumber <= highestUnlockedLevel;

        UpdateVisual();

        Debug.Log(
            $"[Level Unlock] Level {levelNumber} | " +
            $"Highest Unlocked: {highestUnlockedLevel} | " +
            $"Status: {(isUnlocked ? "UNLOCKED" : "LOCKED")}"
        );
    }

    // Membuka level dan menyimpan progres.
    public void UnlockLevel()
    {
        int highestUnlockedLevel = PlayerPrefs.GetInt(
            HighestUnlockedLevelKey,
            1
        );

        if (levelNumber > highestUnlockedLevel)
        {
            PlayerPrefs.SetInt(
                HighestUnlockedLevelKey,
                levelNumber
            );

            PlayerPrefs.Save();
        }

        RefreshUnlockState();
    }

    // Mengunci level secara manual.
    public void LockLevel()
    {
        if (levelNumber <= 1)
            return;

        int highestUnlockedLevel = PlayerPrefs.GetInt(
            HighestUnlockedLevelKey,
            1
        );

        if (highestUnlockedLevel >= levelNumber)
        {
            PlayerPrefs.SetInt(
                HighestUnlockedLevelKey,
                levelNumber - 1
            );

            PlayerPrefs.Save();
        }

        RefreshUnlockState();
    }

    private void UpdateVisual()
    {
        if (levelButton != null)
            levelButton.interactable = isUnlocked;

        if (darkFog != null)
            darkFog.SetActive(!isUnlocked);
    }
}
