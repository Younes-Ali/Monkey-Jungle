using UnityEngine;

/// <summary>
/// Scrolls a background layer relative to the main camera for a parallax effect.
/// followX / followY: 0 = fixed in the world, 1 = locked to the camera.
/// Runs late so it reacts after CameraFollow2D has moved the camera.
/// </summary>
[DefaultExecutionOrder(1000)]
public class ParallaxLayer : MonoBehaviour
{
    [Tooltip("0 = fixed in the world, 1 = locked to the camera")]
    public float followX = 0.62f;
    [Tooltip("0 = fixed in the world, 1 = locked to the camera")]
    public float followY = 0.35f;
    public Transform cam;

    private Vector3 startPos;
    private Vector3 camStart;
    private bool started;

    private void Start()
    {
        CaptureStart();
    }

    private void CaptureStart()
    {
        if (cam == null && Camera.main != null) cam = Camera.main.transform;
        startPos = transform.position;
        camStart = cam != null ? cam.position : Vector3.zero;
        started = true;
    }

    private void LateUpdate()
    {
        if (!started) CaptureStart();
        if (cam == null) return;

        Vector3 delta = cam.position - camStart;
        transform.position = new Vector3(startPos.x + delta.x * followX,
                                         startPos.y + delta.y * followY,
                                         startPos.z);
    }
}
