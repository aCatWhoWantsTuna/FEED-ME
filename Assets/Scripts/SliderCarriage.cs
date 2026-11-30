using UnityEngine;
using UnityEngine.InputSystem; 

[RequireComponent(typeof(Rigidbody2D))]
public class SliderCarriage : MonoBehaviour
{
    private SliderTrack track;
    private Rigidbody2D rb;
    private Camera mainCam;

    private bool isDragging = false;
    private bool isHovering = false;    
    private float dragOffsetDist = 0f;
    private Vector3 targetWorldPos;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        track = GetComponentInParent<SliderTrack>();
        mainCam = Camera.main;
        targetWorldPos = transform.position;
    }

    // ==========
    void OnMouseEnter()
    {
        isHovering = true;
        UpdateCursor();
    }

    void OnMouseExit()
    {
        isHovering = false;
        UpdateCursor();
    }

    void OnDisable()
    {
        isHovering = false;
        isDragging = false;
        UpdateCursor();
    }

    private void UpdateCursor()
    {
        if (CursorSwitcher.instance != null)
        {
            CursorSwitcher.instance.SetSlideCursor(isHovering || isDragging);
        }
    }
    // ==========

    void OnMouseDown()
    {
        if (track == null || track.pointA == null || track.pointB == null) return;
        if (mainCam == null) mainCam = Camera.main;

        targetWorldPos = transform.position;
        if (rb != null)
        {
            rb.position = transform.position;
        }
        
        isDragging = true;
        UpdateCursor();

        // calc the dist between mouse&carriage(so that it won't sudd shift)
        float mouseProj = GetProjectedDistance(GetMouseWorldPosition());
        float currentProj = GetProjectedDistance(transform.position);
        dragOffsetDist = currentProj - mouseProj;
    }

    void OnMouseDrag()
    {
        if (!isDragging || track == null) return;

        Vector3 posA = track.pointA.position;
        Vector3 posB = track.pointB.position;
        Vector3 dir = posB - posA;
        float maxDist = dir.magnitude;

        if (maxDist < 0.001f) return;

        float mouseProj = GetProjectedDistance(GetMouseWorldPosition());
        float clampedDist = Mathf.Clamp(mouseProj + dragOffsetDist, 0f, maxDist);

        targetWorldPos = posA + dir.normalized * clampedDist;
    }

    void OnMouseUp()
    {
        isDragging = false;
        UpdateCursor();
    }

    void FixedUpdate()
    {
        if (isDragging)
        {
            rb.MovePosition(targetWorldPos);
        }
    }

    private float GetProjectedDistance(Vector3 worldPos)
    {
        Vector3 posA = track.pointA.position;
        Vector3 dir = (track.pointB.position - posA).normalized;
        return Vector3.Dot(worldPos - posA, dir);
    }

    private Vector3 GetMouseWorldPosition()
    {
        Vector2 screenPos = Mouse.current.position.ReadValue(); 
        Vector3 mouseScreen = new Vector3(screenPos.x, screenPos.y, Mathf.Abs(mainCam.transform.position.z - transform.position.z));
        Vector3 worldPos = mainCam.ScreenToWorldPoint(mouseScreen);
        worldPos.z = transform.position.z;
        return worldPos;
    }
}