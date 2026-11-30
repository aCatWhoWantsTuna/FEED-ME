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
        if (Mouse.current == null || crushPrefab == null) return;

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            if (mainCam == null) mainCam = Camera.main;

            Vector2 screenPos = Mouse.current.position.ReadValue();
            float zDist = Mathf.Abs(mainCam.transform.position.z);
            Vector3 worldPos = mainCam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, zDist));
            worldPos.z = 0f;

            Instantiate(crushPrefab, worldPos, Quaternion.identity);
        }
    }
}