using UnityEngine;
using UnityEngine.InputSystem;

public class MenuClickEffect : MonoBehaviour
{
    public GameObject crushPrefab;

    private Camera mainCam;

    void Awake()
    {
        mainCam = Camera.main;
    }

    void Update()
    {
        Pointer pointer = Pointer.current;
        if (pointer == null || crushPrefab == null) return;

        if (pointer.press.wasPressedThisFrame)
        {
            if (mainCam == null) mainCam = Camera.main;
            if (mainCam == null) return;

            Vector2 screenPos = pointer.position.ReadValue();
            float zDist = Mathf.Abs(mainCam.transform.position.z);
            Vector3 worldPos = mainCam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, zDist));
            worldPos.z = 0f;

            Instantiate(crushPrefab, worldPos, Quaternion.identity);
        }
    }
}