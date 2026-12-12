using UnityEngine;
using TMPro;

/// <summary>
/// Self-contained SpeechBubble prefab controller (one prefab for Left-of-Monster, one for Right-of-Monster).
/// Owns all visual alignment (sprite, NumberText RectTransform, CandyIcon Transform, and base offset from Monster)
/// so tweaking either prefab updates all monsters across all levels without code or LevelData overwriting text positions.
/// </summary>
public class MonsterSpeechBubble : MonoBehaviour
{
    [Header("-- Child Visual References --")]
    [Tooltip("TextMeshPro displaying the remaining candy count. Alignment and RectTransform are controlled by this prefab.")]
    public TextMeshPro numberText;

    [Tooltip("SpriteRenderer displaying the required candy icon inside the speech bubble.")]
    public SpriteRenderer candyIconRenderer;

    [Header("-- Candy Icon Sprites --")]
    [Tooltip("Icon displayed when attached to a Pink monster (RedCandy).")]
    public Sprite pinkCandyIcon;

    [Tooltip("Icon displayed when attached to a Blue monster (BlueCandy).")]
    public Sprite blueCandyIcon;

    [Header("-- Default Placement Relative to Monster --")]
    [Tooltip("Base world-space (X, Y) offset from the Monster body before Monster.speechBubbleVerticalOffset is added.")]
    public Vector2 defaultOffsetFromMonster = new Vector2(2.08f, 0.74f);

    /// <summary>
    /// Updates the displayed remaining candy count without altering the NumberText RectTransform.
    /// </summary>
    public void SetNumber(int remainingAmount)
    {
        if (numberText == null)
        {
            numberText = GetComponentInChildren<TextMeshPro>(true);
        }

        if (numberText != null)
        {
            numberText.text = Mathf.Max(0, remainingAmount).ToString();
        }
    }

    /// <summary>
    /// Sets the candy icon sprite for Pink vs Blue monsters without altering CandyIcon's localPosition or scale.
    /// </summary>
    public void SetCandyType(bool isBlue, LevelDatabase fallbackDatabase = null)
    {
        if (candyIconRenderer == null)
        {
            candyIconRenderer = FindCandyIconRenderer();
        }

        if (candyIconRenderer == null) return;

        Sprite targetSprite = isBlue ? blueCandyIcon : pinkCandyIcon;
        if (targetSprite == null && fallbackDatabase != null)
        {
            targetSprite = isBlue ? fallbackDatabase.blueCandyIcon : fallbackDatabase.pinkCandyIcon;
        }

        if (targetSprite != null && candyIconRenderer.sprite != targetSprite)
        {
            candyIconRenderer.sprite = targetSprite;
        }
    }

    /// <summary>
    /// Computes the desired world position for this speech bubble given a Monster's world position and vertical offset.
    /// </summary>
    public Vector3 GetTargetWorldPosition(Vector3 monsterWorldPosition, float verticalOffset)
    {
        return new Vector3(
            monsterWorldPosition.x + defaultOffsetFromMonster.x,
            monsterWorldPosition.y + defaultOffsetFromMonster.y + verticalOffset,
            monsterWorldPosition.z);
    }

    private SpriteRenderer FindCandyIconRenderer()
    {
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(true);
        foreach (SpriteRenderer sr in renderers)
        {
            if (sr != null && sr.gameObject != gameObject)
            {
                return sr;
            }
        }
        return null;
    }
}
