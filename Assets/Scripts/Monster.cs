using System.Collections;
using UnityEngine;
using TMPro;

public class Monster : MonoBehaviour
{
    [Header("-- Target Setting --")]
    public string targetColorTag = "RedCandy";
    public int targetAmount = 3;

    [HideInInspector]
    public bool isSatisfied = false;

    [Header("-- Speech Bubble Settings --")]
    [Tooltip("Which side of the monster the speech bubble appears on (Left or Right prefab).")]
    public SpeechBubbleDirection speechBubbleSide = SpeechBubbleDirection.RightOfMonster;

    [Tooltip("Vertical (up/down) offset in world units added on top of the active SpeechBubble prefab's default position.")]
    public float speechBubbleVerticalOffset = 0f;

    [Tooltip("Nested Left SpeechBubble prefab instance (sits to the LEFT of the monster).")]
    public MonsterSpeechBubble speechBubbleLeft;

    [Tooltip("Nested Right SpeechBubble prefab instance (sits to the RIGHT of the monster).")]
    public MonsterSpeechBubble speechBubbleRight;

    [Header("-- Visual References --")]
    [HideInInspector]
    public GameObject speechBubble;
    [HideInInspector]
    public TextMeshPro numberText;
    public Sprite normalSprite;
    public Sprite eat1Sprite;
    public Sprite eat2Sprite;
    public Sprite restSprite;
    public GameObject crushEffectPrefab;

    [Header("-- Mouth Detection --")]
    public float detectRadius = 3f;

    [Header("-- Pedestal & Alert --")]
    public GameObject pedestal;
    public GameObject noCandyAlert;

    private int currentAmount = 0;
    private SpriteRenderer mySpriteRenderer;
    private Collider2D myCollider;
    private int animState = 0;
    private float animTimer = 0f;
    private Vector3 originalScale;
#if UNITY_EDITOR
    private bool pendingEditorBubbleRefresh = false;
#endif

    /// <summary>
    /// Returns the MonsterSpeechBubble currently selected by speechBubbleSide.
    /// </summary>
    public MonsterSpeechBubble ActiveSpeechBubble =>
        speechBubbleSide == SpeechBubbleDirection.LeftOfMonster ? speechBubbleLeft : speechBubbleRight;

    void Start()
    {
        mySpriteRenderer = GetComponent<SpriteRenderer>();
        myCollider = GetComponent<Collider2D>();
        originalScale = transform.localScale;

        ApplyEquippedOutfit();

        if (noCandyAlert != null)
        {
            noCandyAlert.SetActive(false);
        }

        ChangeAnimState(0);
        RefreshSpeechBubble();
    }

    /// <summary>
    /// Replaces this monster's Visual References (normal, eat1, eat2, rest) with the currently equipped outfit
    /// from OutfitDatabase, matching this monster's color (BlueCandy vs RedCandy/Pink).
    /// </summary>
    public void ApplyEquippedOutfit(string outfitIdOverride = null)
    {
        OutfitDatabase db = OutfitDatabase.Instance;
        if (db == null) return;

        bool isBlue = targetColorTag == "BlueCandy";
        string targetId = string.IsNullOrEmpty(outfitIdOverride)
            ? PlayerProgressManager.GetEquippedOutfitId(isBlue)
            : outfitIdOverride;

        OutfitData outfit = db.GetOutfitById(targetId) ?? db.GetDefaultOutfit();
        if (outfit == null) return;

        MonsterOutfitSprites sprites = outfit.GetSpritesForColor(isBlue);
        if (sprites == null) return;

        if (sprites.normalSprite != null) normalSprite = sprites.normalSprite;
        if (sprites.eat1Sprite != null) eat1Sprite = sprites.eat1Sprite;
        if (sprites.eat2Sprite != null) eat2Sprite = sprites.eat2Sprite;
        if (sprites.restSprite != null) restSprite = sprites.restSprite;

        if (mySpriteRenderer == null)
        {
            mySpriteRenderer = GetComponent<SpriteRenderer>();
        }

        if (mySpriteRenderer != null)
        {
            if (isSatisfied)
            {
                if (restSprite != null) mySpriteRenderer.sprite = restSprite;
            }
            else if (animState == 1)
            {
                if (eat1Sprite != null) mySpriteRenderer.sprite = eat1Sprite;
            }
            else if (animState == 2)
            {
                if (eat2Sprite != null) mySpriteRenderer.sprite = eat2Sprite;
            }
            else
            {
                if (normalSprite != null) mySpriteRenderer.sprite = normalSprite;
            }
        }
    }

    void Update()
    {
        if (currentAmount >= targetAmount) return;

        // Breathing animation while in normal idle state
        if (animState == 0)
        {
            float breath = (Mathf.Sin(Time.time * 4f) + 1f) / 2f;
            float currentY = originalScale.y + (breath * 0.01f);
            transform.localScale = new Vector3(originalScale.x, currentY, originalScale.z);
        }

        // Detect nearby candies to open mouth (centered on the eating collider)
        Collider2D[] colliders = Physics2D.OverlapCircleAll(GetMouthDetectCenter(), detectRadius);
        bool foundCandy = false;
        foreach (Collider2D col in colliders)
        {
            if (col.gameObject.tag.Contains("Candy"))
            {
                foundCandy = true;
                break;
            }
        }

        // Transition mouth animation states
        if (foundCandy)
        {
            if (animState == 0)
            {
                ChangeAnimState(1);
            }
            else if (animState == 1)
            {
                animTimer += Time.deltaTime;
                if (animTimer >= 0.1f) ChangeAnimState(2);
            }
        }
        else
        {
            if (animState == 2)
            {
                ChangeAnimState(1);
            }
            else if (animState == 1)
            {
                animTimer += Time.deltaTime;
                if (animTimer >= 0.1f) ChangeAnimState(0);
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (currentAmount >= targetAmount) return;

        if (other.gameObject.tag.Contains("Candy"))
        {
            // Spawn pop effect
            if (crushEffectPrefab != null)
            {
                Vector3 effectPos = new Vector3(transform.position.x, transform.position.y + 1.5f, transform.position.z);
                Instantiate(crushEffectPrefab, effectPos, Quaternion.identity);
            }

            string eatenCandyTag = other.tag;
            Destroy(other.gameObject);

            if (AudioManager.instance != null)
            {
                AudioManager.instance.PlaySFX("candy_crush");
            }

            if (eatenCandyTag == targetColorTag)
            {
                currentAmount++;

                if (currentAmount >= targetAmount)
                {
                    isSatisfied = true;
                    HideSpeechBubble();
                    if (mySpriteRenderer != null) mySpriteRenderer.sprite = restSprite;
                    transform.localScale = originalScale;
                }
                else
                {
                    UpdateBubbleText();
                }
            }
            else
            {
                // Notify monsters that needed the eaten candy color
                Monster[] allMonsters = FindObjectsByType<Monster>(FindObjectsInactive.Exclude);
                foreach (Monster m in allMonsters)
                {
                    if (m != this && m.targetColorTag == eatenCandyTag)
                    {
                        m.ShowMissedAlert();
                    }
                }
            }
        }
    }

    private void ChangeAnimState(int newState)
    {
        animState = newState;
        animTimer = 0f;

        if (mySpriteRenderer == null)
        {
            mySpriteRenderer = GetComponent<SpriteRenderer>();
        }

        if (newState == 0)
        {
            if (mySpriteRenderer != null) mySpriteRenderer.sprite = normalSprite;
        }
        else if (newState == 1)
        {
            if (mySpriteRenderer != null) mySpriteRenderer.sprite = eat1Sprite;
            transform.localScale = new Vector3(originalScale.x, originalScale.y * 1.2f, originalScale.z);
        }
        else if (newState == 2)
        {
            if (mySpriteRenderer != null) mySpriteRenderer.sprite = eat2Sprite;
            transform.localScale = new Vector3(originalScale.x, originalScale.y * 1.3f, originalScale.z);
        }
    }

    public void UpdateBubbleText()
    {
        int remain = Mathf.Max(0, targetAmount - currentAmount);
        MonsterSpeechBubble activeBubble = ActiveSpeechBubble;
        if (activeBubble != null)
        {
            activeBubble.SetNumber(remain);
            numberText = activeBubble.numberText;
            return;
        }

        if (numberText != null)
        {
            numberText.text = remain.ToString();
        }
    }

    /// <summary>
    /// Hides all speech bubbles belonging to this monster (called when satisfied).
    /// </summary>
    public void HideSpeechBubble()
    {
        if (speechBubbleLeft != null) speechBubbleLeft.gameObject.SetActive(false);
        if (speechBubbleRight != null) speechBubbleRight.gameObject.SetActive(false);
        if (speechBubble != null) speechBubble.SetActive(false);
    }

    /// <summary>
    /// Switches which side of the monster the speech bubble is placed on and refreshes its layout.
    /// </summary>
    public void SetSpeechBubbleSide(SpeechBubbleDirection side, LevelDatabase database = null)
    {
        speechBubbleSide = side;
        RefreshSpeechBubble(database);
    }

    /// <summary>
    /// Sets the vertical (up/down) offset for the active speech bubble and refreshes its position.
    /// </summary>
    public void SetSpeechBubbleVerticalOffset(float verticalOffset, LevelDatabase database = null)
    {
        speechBubbleVerticalOffset = verticalOffset;
        RefreshSpeechBubble(database);
    }

    /// <summary>
    /// Activates the selected Left or Right SpeechBubble prefab instance, positions it using its prefab default offset
    /// plus speechBubbleVerticalOffset, updates its candy icon color, and refreshes the remaining candy count.
    /// Never modifies NumberText RectTransform or CandyIcon localPosition so prefab alignment is always preserved.
    /// </summary>
    public void RefreshSpeechBubble(LevelDatabase database = null)
    {
        ResolveSpeechBubbleReferences();

        bool isLeft = speechBubbleSide == SpeechBubbleDirection.LeftOfMonster;
        MonsterSpeechBubble activeBubble = isLeft ? speechBubbleLeft : speechBubbleRight;
        MonsterSpeechBubble inactiveBubble = isLeft ? speechBubbleRight : speechBubbleLeft;

        if (inactiveBubble != null && inactiveBubble.gameObject.activeSelf)
        {
            inactiveBubble.gameObject.SetActive(false);
        }

        if (activeBubble != null)
        {
            bool shouldBeActive = !isSatisfied;
            if (activeBubble.gameObject.activeSelf != shouldBeActive)
            {
                activeBubble.gameObject.SetActive(shouldBeActive);
            }

            activeBubble.transform.position = activeBubble.GetTargetWorldPosition(
                transform.position,
                speechBubbleVerticalOffset);

            bool isBlue = targetColorTag == "BlueCandy";
            activeBubble.SetCandyType(isBlue, database ?? LevelDatabase.Instance);

            speechBubble = activeBubble.gameObject;
            numberText = activeBubble.numberText;
            activeBubble.SetNumber(Mathf.Max(0, targetAmount - currentAmount));
        }
        else
        {
            UpdateBubbleText();
        }
    }

    private void ResolveSpeechBubbleReferences()
    {
        if (speechBubbleLeft != null && speechBubbleRight != null) return;

        Transform searchRoot = transform.parent != null ? transform.parent : transform;
        MonsterSpeechBubble[] bubbles = searchRoot.GetComponentsInChildren<MonsterSpeechBubble>(true);
        foreach (MonsterSpeechBubble bubble in bubbles)
        {
            if (bubble == null) continue;
            string bubbleName = bubble.gameObject.name;
            if (speechBubbleLeft == null && bubbleName.IndexOf("Left", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                speechBubbleLeft = bubble;
            }
            else if (speechBubbleRight == null && bubbleName.IndexOf("Right", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                speechBubbleRight = bubble;
            }
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (Application.isPlaying) return;
        if (!gameObject.scene.IsValid()) return;
        if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(gameObject)) return;

        if (pendingEditorBubbleRefresh) return;
        pendingEditorBubbleRefresh = true;
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null) return;
            pendingEditorBubbleRefresh = false;
            if (Application.isPlaying || !gameObject.scene.IsValid()) return;
            RefreshSpeechBubble(LevelDatabase.Instance);
        };
    }
#endif

    private Vector3 GetMouthDetectCenter()
    {
        Collider2D col = myCollider != null ? myCollider : GetComponent<Collider2D>();
        return col != null ? transform.TransformPoint(col.offset) : transform.position;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(GetMouthDetectCenter(), detectRadius);
    }

    public void ShowMissedAlert()
    {
        if (isSatisfied) return;
        if (noCandyAlert != null && !noCandyAlert.activeSelf)
        {
            noCandyAlert.SetActive(true);
            StartCoroutine(PopUpAlert());

            if (AudioManager.instance != null)
            {
                AudioManager.instance.PlaySFX("alert");
            }
        }
    }

    private IEnumerator PopUpAlert()
    {
        Transform alertTransform = noCandyAlert.transform;
        Vector3 alertOriginalScale = alertTransform.localScale;
        Vector3 finalScale = alertOriginalScale;

        // Start from zero scale
        alertTransform.localScale = Vector3.zero;

        // First pop-up overshoot phase
        float time = 0f;
        float duration1 = 0.15f;
        Vector3 overShootScale = alertOriginalScale * 1.3f;

        while (time < duration1)
        {
            alertTransform.localScale = Vector3.Lerp(Vector3.zero, overShootScale, time / duration1);
            time += Time.deltaTime;
            yield return null;
        }

        // Second settle phase
        time = 0f;
        float duration2 = 0.1f;

        while (time < duration2)
        {
            alertTransform.localScale = Vector3.Lerp(overShootScale, finalScale, time / duration2);
            time += Time.deltaTime;
            yield return null;
        }

        alertTransform.localScale = finalScale;
    }

    // =====================================================================
    // Level Editor & Data Serialization Helpers
    // =====================================================================

    /// <summary>
    /// Exports this monster's configuration and transform data into a MonsterSpawnData entry.
    /// Text and icon alignment live on the Left/Right SpeechBubble prefabs and are not serialized per-level.
    /// </summary>
    public MonsterSpawnData ToSpawnData(LevelDatabase database)
    {
        Transform groupRoot = transform.parent != null ? transform.parent : transform;
        MonsterType type = (targetColorTag == "BlueCandy") ? MonsterType.Blue : MonsterType.Pink;

        return new MonsterSpawnData
        {
            monsterType = type,
            targetColorTag = targetColorTag,
            targetAmount = targetAmount,
            groupPosition = groupRoot.position,
            monsterWorldPosition = transform.position,
            speechBubbleDirection = speechBubbleSide,
            speechBubbleVerticalOffset = speechBubbleVerticalOffset
        };
    }

    /// <summary>
    /// Applies MonsterSpawnData to this monster and its parent MonsterGroup.
    /// </summary>
    public void ApplySpawnData(MonsterSpawnData data, LevelDatabase database)
    {
        if (data == null) return;

        targetColorTag = string.IsNullOrEmpty(data.targetColorTag)
            ? (data.monsterType == MonsterType.Blue ? "BlueCandy" : "RedCandy")
            : data.targetColorTag;
        targetAmount = data.targetAmount;
        currentAmount = 0;
        isSatisfied = false;

        Transform groupRoot = transform.parent != null ? transform.parent : transform;
        if (groupRoot != transform)
        {
            // Position the parent group so the Monster body lands at the exact saved world position
            Vector3 worldOffset = transform.position - groupRoot.position;
            groupRoot.position = data.monsterWorldPosition - worldOffset;
        }
        else
        {
            transform.position = data.monsterWorldPosition;
        }

        speechBubbleSide = data.speechBubbleDirection;
        speechBubbleVerticalOffset = data.speechBubbleVerticalOffset;
        RefreshSpeechBubble(database);

        if (Application.isPlaying)
        {
            ApplyEquippedOutfit();
        }
    }
}
