using UnityEngine;

[RequireComponent(typeof(SpriteRenderer), typeof(Collider2D), typeof(Rigidbody2D))]
public class BreakableCookie : MonoBehaviour
{
    [Header("-- appearance --")]
    public Sprite crackedSprite; 
    public Sprite brokenSprite;  

    [Header("-- candy determination setting --")]
    public string[] candyTags = { "Candy" };
    
    [Tooltip("以防同一顆小彈跳")]
    public float hitCooldown = 0.15f;

    [Header("-- falling setting --")]
    public float fallGravityScale = 2f; 
    public float destroyDelay = 3f;     

    private SpriteRenderer sr;
    private Collider2D col;
    private Rigidbody2D rb;

    private int hitCount = 0;
    private float lastHitTime = -999f;
    private bool isBroken = false;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        col = GetComponent<Collider2D>();
        rb = GetComponent<Rigidbody2D>();

        this.enabled = true;
        if (col != null)
        {
            col.enabled = true;
        }

        rb.bodyType = RigidbodyType2D.Kinematic;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        Debug.Log($"[Cookie] hits: {collision.gameObject.name} (Tag: {collision.gameObject.tag}) | isBroken: {isBroken} | hitCount: {hitCount}");
        if (isBroken) return;

        if (Time.time - lastHitTime < hitCooldown) return;

        if (!IsCandy(collision.gameObject)) return;

        lastHitTime = Time.time;
        hitCount++;

        if (hitCount == 1)
        {
            if (crackedSprite != null)
            {
                sr.sprite = crackedSprite;
            }
            if (AudioManager.instance != null)
            {
                AudioManager.instance.PlaySFX("cookie_crack"); 
                // Debug.Log($"Cookie Hit {hitCount} at {Time.time:F3}");
            }
        }
        else if (hitCount >= 2)
        {
            if (AudioManager.instance != null)
            {
                AudioManager.instance.PlaySFX("cookie_crack"); 
                // Debug.Log($"Cookie Hit {hitCount} at {Time.time:F3}");
            }
            BreakAndFall();
        }
    }

    private bool IsCandy(GameObject obj)
    {
        foreach (string tagName in candyTags)
        {
            if (obj.CompareTag(tagName))
            {
                return true;
            }
        }
        return false;
    }

    private void BreakAndFall()
    {
        transform.SetParent(null); // if cookie is on the slider
        isBroken = true;

        if (brokenSprite != null)
        {
            sr.sprite = brokenSprite;
        }

        col.enabled = false;

        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = fallGravityScale;

        Destroy(gameObject, destroyDelay);
    }
}