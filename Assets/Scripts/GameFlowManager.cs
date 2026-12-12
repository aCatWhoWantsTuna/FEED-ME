using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

[System.Serializable]
public class CandyWave
{
    public GameObject candyPrefab;
    public int amount;
    public Sprite candyIcon;
}

public class GameFlowManager : MonoBehaviour
{
    [Header("-- Make Candy Settings --")]
    public CandyWave[] candyWaves;
    public Transform spawnPoint;
    public float spawnInterval = 0.9f;
    public float spawnRandomOffset = 0.05f;

    [Header("-- Preview UI Setting --")]
    public Transform previewPanel;
    public GameObject previewItemPrefab;
    public GameObject arrowPrefab;

    private List<GameObject> spawnedItems = new List<GameObject>();
    private GameObject exitArrow;

    [Header("-- UI Button Setting --")]
    public Image playPauseButtonImage;
    public Sprite playIcon;
    public Sprite pauseIcon;
    [Tooltip("Optional TextMeshProUGUI inside the top-left of the game frame displaying the current level (e.g., LEVEL 5).")]
    public TextMeshProUGUI levelTitleText;

    [Header("-- Pipe Animation --")]
    public Transform pipeTransform;
    public float pipeSquashScale = 0.9f;     // Vertical squash scale factor
    public float pipeSquashScale_x = 1.1f;   // Horizontal stretch scale factor
    public float pipeSquashTime = 0.05f;     // Duration to squash
    public float pipeRecoverTime = 0.1f;     // Duration to recover

    [Header("-- Win Condition --")]
    public Monster[] allMonstersInLevel;
    public GameObject victoryPanel;

    [Header("-- Game Over & Stuck Hint --")]
    [Tooltip("Popup panel in the scene shown when all candies are gone without winning.")]
    public GameObject gameOverPanel;
    [Tooltip("Retry button inside GameOverPanel (restarts the current level).")]
    public Button gameOverRetryButton;
    [Tooltip("Menu / Level Select button inside GameOverPanel (returns to Level Select).")]
    public Button gameOverMenuButton;
    [Tooltip("Delay (seconds) after the last candy disappears before showing GameOverPanel.")]
    public float gameOverDelay = 0.35f;

    [Tooltip("Hint object in the scene shown near the Reset button when candies remain stuck.")]
    public GameObject stuckRetryHint;
    [Tooltip("Seconds with no change in active candy count (after queue finishes) before showing the Retry? hint.")]
    public float stuckHintDelay = 10f;

    private Coroutine spawnCoroutine;
    private bool isPlaying = false;
    private int spawnedCount = 0;

    /// <summary>
    /// Returns true while the pipe is actively spawning candies (useful for custom obstacle scripts).
    /// </summary>
    public bool IsSpawning => isPlaying;

    private List<GameObject> spawnQueue = new List<GameObject>();
    private int[] remainingWaveAmounts;
    private int totalCandies = 0;
    private int currentWaveIndex = 0;
    private bool isGameEnded = false;

    private readonly List<GameObject> activeCandies = new List<GameObject>();
    private float emptyFieldTimer = 0f;
    private int lastObservedCandyCount = -1;
    private float stuckTimer = 0f;

    void Start()
    {
        InitializeLevelIfNeeded();
        BuildSpawnQueue();
        GeneratePreviewUI();
        InitializeFailAndHintUI();

        // Prevent UI button selection from triggering a duplicate Submit on Spacebar press
        if (playPauseButtonImage != null)
        {
            Button playPauseBtn = playPauseButtonImage.GetComponent<Button>();
            if (playPauseBtn != null)
            {
                Navigation nav = playPauseBtn.navigation;
                nav.mode = Navigation.Mode.None;
                playPauseBtn.navigation = nav;
            }
        }
    }

    /// <summary>
    /// Checks if a LevelData asset should be loaded into the scene on startup,
    /// and ensures allMonstersInLevel is populated.
    /// </summary>
    private void InitializeLevelIfNeeded()
    {
        // Ensure PauseMenuManager exists in gameplay scenes
        if (GetComponent<PauseMenuManager>() == null && FindAnyObjectByType<PauseMenuManager>() == null)
        {
            gameObject.AddComponent<PauseMenuManager>();
        }

        LevelEditorManager editorManager = GetComponent<LevelEditorManager>();
        if (editorManager == null)
        {
            editorManager = FindAnyObjectByType<LevelEditorManager>();
        }

        LevelData levelToLoad = null;
        if (editorManager != null)
        {
            levelToLoad = editorManager.GetRuntimeLevelDataToLoad();
        }
        else if (LevelController.HasActiveLevelRequest)
        {
            levelToLoad = LevelController.GetCurrentLevelData();
        }

        if (levelToLoad != null)
        {
            if (editorManager == null)
            {
                editorManager = gameObject.AddComponent<LevelEditorManager>();
            }
            editorManager.ApplyLevelDataToScene(levelToLoad);
        }

        UpdateLevelTitleUI(levelToLoad);

        // Auto-discover monsters in the scene if none are assigned or if references are missing
        bool needsMonsterRefresh = allMonstersInLevel == null || allMonstersInLevel.Length == 0;
        if (!needsMonsterRefresh)
        {
            foreach (Monster m in allMonstersInLevel)
            {
                if (m == null)
                {
                    needsMonsterRefresh = true;
                    break;
                }
            }
        }

        if (needsMonsterRefresh)
        {
            allMonstersInLevel = FindObjectsByType<Monster>(FindObjectsInactive.Exclude);
        }
    }

    /// <summary>
    /// Updates the in-frame Level Title label (e.g., "LEVEL 5") based on the active LevelData.
    /// </summary>
    public void UpdateLevelTitleUI(LevelData levelData)
    {
        if (levelTitleText == null)
        {
            Canvas canvas = previewPanel != null ? previewPanel.GetComponentInParent<Canvas>() : FindAnyObjectByType<Canvas>();
            if (canvas != null)
            {
                Transform titleTf = canvas.transform.Find("LevelTitleText");
                if (titleTf != null)
                {
                    levelTitleText = titleTf.GetComponent<TextMeshProUGUI>();
                }
            }
        }

        if (levelTitleText == null) return;

        string rawName = levelData != null && !string.IsNullOrEmpty(levelData.levelName)
            ? levelData.levelName
            : SceneManager.GetActiveScene().name;

        levelTitleText.text = FormatLevelDisplayTitle(rawName);
    }

    private static string FormatLevelDisplayTitle(string rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName)) return "LEVEL 1";

        string trimmed = rawName.Trim();
        // Extract trailing digits from names like "Lv5", "Level_5", "Level 5"
        int digitStart = trimmed.Length;
        while (digitStart > 0 && char.IsDigit(trimmed[digitStart - 1]))
        {
            digitStart--;
        }

        if (digitStart < trimmed.Length)
        {
            string numberPart = trimmed.Substring(digitStart);
            return "LEVEL " + numberPart;
        }

        return trimmed.ToUpperInvariant();
    }

    /// <summary>
    /// Rebuilds the candy spawn queue and wave tracking arrays from candyWaves.
    /// </summary>
    public void BuildSpawnQueue()
    {
        spawnQueue.Clear();
        spawnedCount = 0;
        currentWaveIndex = 0;

        if (candyWaves == null)
        {
            remainingWaveAmounts = new int[0];
            totalCandies = 0;
            return;
        }

        remainingWaveAmounts = new int[candyWaves.Length];
        for (int w = 0; w < candyWaves.Length; w++)
        {
            CandyWave wave = candyWaves[w];
            if (wave == null || wave.candyPrefab == null) continue;

            remainingWaveAmounts[w] = wave.amount;
            for (int i = 0; i < wave.amount; i++)
            {
                spawnQueue.Add(wave.candyPrefab);
            }
        }

        totalCandies = spawnQueue.Count;
    }

    void Update()
    {
        if (isGameEnded) return;

        // Toggle candy spawning play/pause with Spacebar during active gameplay
        if (Time.timeScale > 0f &&
            (victoryPanel == null || !victoryPanel.activeInHierarchy) &&
            Keyboard.current != null &&
            Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            TogglePlayPause();
        }

        if (Keyboard.current.rKey.wasPressedThisFrame)
        {
            ResetGame();
        }

        CheckWinCondition();
        if (isGameEnded) return;

        CheckFailOrStuckCondition();
    }

    private void CheckWinCondition()
    {
        if (allMonstersInLevel == null || allMonstersInLevel.Length == 0) return;
        if (isGameEnded) return;

        bool allSatisfied = true;

        foreach (Monster m in allMonstersInLevel)
        {
            if (m == null || !m.isSatisfied)
            {
                allSatisfied = false;
                break;
            }
        }

        if (allSatisfied)
        {
            isGameEnded = true;
            SetStuckHintVisible(false);
            StartCoroutine(VictoryDelayRoutine());
        }
    }

    // =====================================================================
    // Game Over & Stuck Candy Hint Logic
    // =====================================================================

    private void InitializeFailAndHintUI()
    {
        Canvas canvas = previewPanel != null
            ? previewPanel.GetComponentInParent<Canvas>()
            : FindAnyObjectByType<Canvas>();

        if (gameOverPanel == null && canvas != null)
        {
            Transform existing = canvas.transform.Find("GameOverPanel");
            if (existing != null) gameOverPanel = existing.gameObject;
        }

        if (gameOverPanel != null)
        {
            BindGameOverButtons();
            gameOverPanel.SetActive(false);
        }

        if (stuckRetryHint == null && canvas != null)
        {
            Transform existing = canvas.transform.Find("StuckRetryHint");
            if (existing != null) stuckRetryHint = existing.gameObject;
        }

        if (stuckRetryHint != null)
        {
            // Match the tutorial text pop-in animation when StuckRetryHint becomes active
            if (stuckRetryHint.GetComponent<PopInEffect>() == null)
            {
                stuckRetryHint.AddComponent<PopInEffect>();
            }
            stuckRetryHint.SetActive(false);
        }
    }

    private int GetActiveCandyCount()
    {
        activeCandies.RemoveAll(c => c == null);
        return activeCandies.Count;
    }

    private void CheckFailOrStuckCondition()
    {
        if (Time.timeScale <= 0f) return;
        if (totalCandies <= 0 || spawnedCount < totalCandies) return;

        int currentCandyCount = GetActiveCandyCount();

        if (currentCandyCount == 0)
        {
            // All candies have left the scene without satisfying all monsters -> Game Over
            SetStuckHintVisible(false);
            stuckTimer = 0f;
            lastObservedCandyCount = 0;

            emptyFieldTimer += Time.deltaTime;
            if (emptyFieldTimer >= gameOverDelay)
            {
                TriggerGameOver();
            }
            return;
        }

        // Candies still exist in the scene after the queue finished
        emptyFieldTimer = 0f;

        if (lastObservedCandyCount != currentCandyCount)
        {
            lastObservedCandyCount = currentCandyCount;
            stuckTimer = 0f;
            SetStuckHintVisible(false);
        }
        else
        {
            stuckTimer += Time.deltaTime;
            if (stuckTimer >= stuckHintDelay)
            {
                SetStuckHintVisible(true);
            }
        }
    }

    private void TriggerGameOver()
    {
        if (isGameEnded) return;
        isGameEnded = true;

        SetStuckHintVisible(false);
        if (gameOverPanel == null) return;

        gameOverPanel.transform.SetAsLastSibling();
        gameOverPanel.SetActive(true);

        DrawManager drawManager = GetComponent<DrawManager>();
        if (drawManager == null) drawManager = FindAnyObjectByType<DrawManager>();
        if (drawManager != null)
        {
            if (drawManager.customPenCursor != null)
            {
                drawManager.customPenCursor.SetActive(false);
            }
            drawManager.enabled = false;
        }

        Cursor.visible = true;
    }

    private void SetStuckHintVisible(bool visible)
    {
        if (stuckRetryHint != null && stuckRetryHint.activeSelf != visible)
        {
            stuckRetryHint.SetActive(visible);
        }
    }

    private void BindGameOverButtons()
    {
        if (gameOverPanel == null) return;


        if (gameOverRetryButton != null)
        {
            gameOverRetryButton.onClick.RemoveAllListeners();
            gameOverRetryButton.onClick.AddListener(ResetGame);
        }
        if (gameOverMenuButton != null)
        {
            gameOverMenuButton.onClick.RemoveAllListeners();
            gameOverMenuButton.onClick.AddListener(ReturnToLevelSelect);
        }
    }

    /// <summary>
    /// Returns to the Level Select screen in the Menu scene.
    /// </summary>
    public void ReturnToLevelSelect()
    {
        LevelController.ReturnToLevelSelect();
    }

    // Wait briefly after winning so the eating animation can finish playing
    private IEnumerator VictoryDelayRoutine()
    {
        yield return new WaitForSeconds(0.5f);

        Debug.Log("All candies eaten! Victory!");

        // Award level candy reward to player currency
        LevelData completedLevel = LevelController.GetCurrentLevelData();
        if (completedLevel == null && LevelDatabase.Instance != null)
        {
            int idx = LevelDatabase.Instance.GetLevelIndexByName(SceneManager.GetActiveScene().name);
            completedLevel = LevelDatabase.Instance.GetLevelByIndex(idx);
        }
        if (completedLevel != null)
        {
            PlayerProgressManager.RecordLevelCompleted(completedLevel);
        }

        if (victoryPanel != null && !victoryPanel.activeSelf)
        {
            victoryPanel.SetActive(true);
            Time.timeScale = 0f;

            if (AudioManager.instance != null)
            {
                // Fade out BGM on the final level
                if (LevelController.IsFinalLevel())
                {
                    AudioManager.instance.FadeOutBGM(1.5f);
                }
            }
        }
    }

    /// <summary>
    /// Builds the candy preview queue UI in bottom-to-top wave order, with a single exit arrow at the bottom.
    /// </summary>
    public void GeneratePreviewUI()
    {
        if (previewPanel == null || previewItemPrefab == null || candyWaves == null) return;

        ClearPreviewUI();

        // Pre-allocate slots so spawnedItems[i] always aligns with candyWaves[i]
        for (int i = 0; i < candyWaves.Length; i++)
        {
            spawnedItems.Add(null);
        }

        // Instantiate from last wave to first so VerticalLayoutGroup places Wave 0 at the bottom without sibling reordering
        bool hasAnyWave = false;
        for (int i = candyWaves.Length - 1; i >= 0; i--)
        {
            CandyWave wave = candyWaves[i];
            if (wave == null || wave.candyPrefab == null) continue;

            spawnedItems[i] = CreateWavePreviewItem(wave);
            hasAnyWave = true;
        }

        if (hasAnyWave && arrowPrefab != null)
        {
            exitArrow = Instantiate(arrowPrefab, previewPanel);
        }

        RefreshQueueVisuals(0);
    }

    private void ClearPreviewUI()
    {
        foreach (Transform child in previewPanel)
        {
            Destroy(child.gameObject);
        }
        spawnedItems.Clear();
        exitArrow = null;
    }

    private GameObject CreateWavePreviewItem(CandyWave wave)
    {
        GameObject item = Instantiate(previewItemPrefab, previewPanel);

        Transform iconTransform = item.transform.Find("Icon");
        if (iconTransform != null && wave.candyIcon != null && iconTransform.TryGetComponent(out Image iconImage))
        {
            iconImage.sprite = wave.candyIcon;
        }

        SetPreviewItemAmountText(item, wave.amount);
        return item;
    }

    private static void SetPreviewItemAmountText(GameObject item, int amount)
    {
        if (item == null) return;
        Transform textTransform = item.transform.Find("AmountText");
        if (textTransform != null && textTransform.TryGetComponent(out TextMeshProUGUI tmp))
        {
            tmp.text = "x " + amount;
        }
    }

    public void TogglePlayPause()
    {
        if (spawnedCount >= totalCandies) return;

        if (isPlaying)
        {
            if (spawnCoroutine != null) StopCoroutine(spawnCoroutine);
            if (playPauseButtonImage != null) playPauseButtonImage.sprite = playIcon;
            isPlaying = false;
        }
        else
        {
            spawnCoroutine = StartCoroutine(SpawnCandiesRoutine());
            if (playPauseButtonImage != null) playPauseButtonImage.sprite = pauseIcon;
            isPlaying = true;
        }
    }

    public void ResetGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private IEnumerator SpawnCandiesRoutine()
    {
        while (spawnedCount < totalCandies)
        {
            float randomX = Random.Range(-spawnRandomOffset, spawnRandomOffset);
            Vector3 finalSpawnPos = spawnPoint.position + new Vector3(randomX, 0f, 0f);

            GameObject spawnedCandy = Instantiate(spawnQueue[spawnedCount], finalSpawnPos, Quaternion.identity);
            activeCandies.Add(spawnedCandy);

            // Trigger pipe squash animation
            if (pipeTransform != null)
            {
                StartCoroutine(AnimatePipeSquash());
            }

            if (remainingWaveAmounts != null && currentWaveIndex < remainingWaveAmounts.Length)
            {
                remainingWaveAmounts[currentWaveIndex]--;
                UpdatePreviewUI(currentWaveIndex, remainingWaveAmounts[currentWaveIndex]);

                if (remainingWaveAmounts[currentWaveIndex] <= 0)
                {
                    currentWaveIndex++;
                    RefreshQueueVisuals(currentWaveIndex);
                }
            }

            spawnedCount++;
            yield return new WaitForSeconds(spawnInterval);
        }

        if (playPauseButtonImage != null) playPauseButtonImage.sprite = playIcon;
        isPlaying = false;
        spawnCoroutine = null;
    }

    private IEnumerator AnimatePipeSquash()
    {
        if (pipeTransform == null) yield break;

        Vector3 originalScale = pipeTransform.localScale;
        Vector3 squashedScale = new Vector3(
            originalScale.x * pipeSquashScale_x,
            originalScale.y * pipeSquashScale,
            originalScale.z);

        float elapsedTime = 0f;
        while (elapsedTime < pipeSquashTime)
        {
            pipeTransform.localScale = Vector3.Lerp(originalScale, squashedScale, elapsedTime / pipeSquashTime);
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        pipeTransform.localScale = squashedScale; // Ensure exact target squash scale

        // Recover back to original scale
        elapsedTime = 0f;
        while (elapsedTime < pipeRecoverTime)
        {
            pipeTransform.localScale = Vector3.Lerp(squashedScale, originalScale, elapsedTime / pipeRecoverTime);
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        pipeTransform.localScale = originalScale; // Ensure exact original scale restoration
    }

    // Updates the preview UI item for the specified wave index and remaining candy count
    public void UpdatePreviewUI(int waveIndex, int remainingAmount)
    {
        if (waveIndex < 0 || waveIndex >= spawnedItems.Count) return;

        GameObject currentUI = spawnedItems[waveIndex];
        if (currentUI == null) return;

        if (remainingAmount > 0)
        {
            SetPreviewItemAmountText(currentUI, remainingAmount);
            return;
        }

        Destroy(currentUI);
        spawnedItems[waveIndex] = null;

        // Destroy the single bottom arrow only when no waves remain
        if (exitArrow != null && !HasRemainingWavesAfter(waveIndex))
        {
            Destroy(exitArrow);
            exitArrow = null;
        }
    }

    private bool HasRemainingWavesAfter(int waveIndex)
    {
        for (int i = waveIndex + 1; i < spawnedItems.Count; i++)
        {
            if (spawnedItems[i] != null) return true;
        }
        return false;
    }

    // Updates the opacity of preview queue items so the active wave is fully opaque
    private void RefreshQueueVisuals(int activeIndex)
    {
        for (int i = 0; i < spawnedItems.Count; i++)
        {
            if (spawnedItems[i] != null)
            {
                CanvasGroup cg = spawnedItems[i].GetComponent<CanvasGroup>();
                if (cg != null)
                {
                    // Active wave is fully opaque; upcoming waves are semi-transparent
                    cg.alpha = (i == activeIndex) ? 1f : 0.4f;
                }
            }
        }
    }
}
