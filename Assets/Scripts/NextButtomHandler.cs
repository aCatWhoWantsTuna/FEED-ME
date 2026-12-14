using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class NextButtonHandler : MonoBehaviour
{
    public VictoryUIAnimator animator;
    public string nextSceneName;

    [Header("-- Buttons (Prevent Double Clicks) --")]
    public Button nextButton;
    public Button levelSelectButton;
    public Button theEndButton;

    public void OnNextButtonClicked()
    {
        DisableButtons();
        Time.timeScale = 1f;

        // Find parent canvas to persist across the scene transition during the exit animation
        Canvas uiCanvas = PrepareCanvasForTransition();

        // Advance using LevelController if levels are registered in LevelDatabase; play Ending scene after final level
        if (LevelController.IsFinalLevel())
        {
            if (uiCanvas != null)
            {
                // Render below CircleTransitionManager so the expanding black circle covers the Victory UI
                uiCanvas.sortingOrder = 500;
            }

            LevelController.LoadEndingScene();
            StartCoroutine(DestroyCanvasAfterEndingTransition(uiCanvas));
            return;
        }

        if (LevelDatabase.Instance != null && LevelDatabase.Instance.levels.Count > 0)
        {
            if (LevelController.HasActiveLevelRequest)
            {
                LevelController.LoadNextLevel();
            }
            else if (!string.IsNullOrEmpty(nextSceneName))
            {
                int targetIdx = LevelDatabase.Instance.GetLevelIndexByName(nextSceneName);
                if (targetIdx >= 0)
                {
                    LevelController.LoadLevelByIndex(targetIdx);
                }
                else
                {
                    SceneManager.LoadScene(nextSceneName);
                }
            }
            else
            {
                LevelController.LoadNextLevel();
            }
        }
        else if (!string.IsNullOrEmpty(nextSceneName))
        {
            SceneManager.LoadScene(nextSceneName);
        }

        PlayExitAndCleanup(uiCanvas);
    }

    /// <summary>
    /// Callback for the Level Select button on VictoryPanel: returns to Level_0 and opens the Level Select screen.
    /// </summary>
    public void OnLevelSelectButtonClicked()
    {
        DisableButtons();
        Time.timeScale = 1f;

        Canvas uiCanvas = PrepareCanvasForTransition();
        LevelController.ReturnToLevelSelect();
        PlayExitAndCleanup(uiCanvas);
    }

    private void DisableButtons()
    {
        if (nextButton != null) nextButton.interactable = false;
        if (levelSelectButton != null) levelSelectButton.interactable = false;
        if (theEndButton != null) theEndButton.interactable = false;
    }

    private Canvas PrepareCanvasForTransition()
    {
        Canvas uiCanvas = animator != null ? animator.GetComponentInParent<Canvas>() : null;
        if (uiCanvas != null)
        {
            // Hide all other Canvas children (e.g., FrameOverlay and in-game HUD) so only the Victory UI persists during the exit animation
            Transform victoryRoot = animator.transform;
            while (victoryRoot.parent != null && victoryRoot.parent != uiCanvas.transform)
            {
                victoryRoot = victoryRoot.parent;
            }

            for (int i = 0; i < uiCanvas.transform.childCount; i++)
            {
                Transform child = uiCanvas.transform.GetChild(i);
                if (child != victoryRoot)
                {
                    child.gameObject.SetActive(false);
                }
            }

            // Detach canvas and keep it alive during scene switch
            uiCanvas.transform.SetParent(null);
            DontDestroyOnLoad(uiCanvas.gameObject);
            uiCanvas.sortingOrder = 999; // Render on top layer
        }
        return uiCanvas;
    }

    private IEnumerator DestroyCanvasAfterEndingTransition(Canvas uiCanvas)
    {
        // Wait for CircleTransitionManager's 0.5s pause + 0.5s circle expansion so the screen is fully black before removing the Victory panel
        yield return new WaitForSecondsRealtime(1.05f);

        if (uiCanvas != null)
        {
            Destroy(uiCanvas.gameObject);
        }
    }

    private void PlayExitAndCleanup(Canvas uiCanvas)
    {
        if (animator != null)
        {
            StartCoroutine(animator.PlayExitSequence(() =>
            {
                if (uiCanvas != null)
                {
                    Destroy(uiCanvas.gameObject);
                }
            }));
        }
        else if (uiCanvas != null)
        {
            Destroy(uiCanvas.gameObject);
        }
    }
}