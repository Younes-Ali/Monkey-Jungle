using System.Collections;
using UnityEngine;

/// <summary>
/// Smooth 2D follow camera. Put it on the Main Camera (orthographic).
/// If Target is empty it finds the object tagged "Player" automatically.
/// Optional: look-ahead in the walking direction, level bounds, camera shake.
/// </summary>
[RequireComponent(typeof(Camera))]
public class CameraFollow2D : MonoBehaviour
{
    [Header("Target")]
    public Transform target;
    public Vector2 offset = new Vector2(0f, 1.5f);

    [Header("Smoothing")]
    public float smoothTime = 0.15f;
    public float lookAheadDistance = 1.5f;
    public float lookAheadSpeed = 3f;

    [Header("Level bounds (world units)")]
    public bool useBounds = false;
    public Vector2 minBounds = new Vector2(-20f, -10f);
    public Vector2 maxBounds = new Vector2(100f, 30f);

    private Camera cam;
    private Vector3 basePosition;
    private Vector3 velocity;
    private float lookAhead;
    private float lastTargetX;
    private Vector3 shakeOffset;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        basePosition = transform.position;
    }

    private void Start()
    {
        FindTarget();
        if (target != null)
        {
            basePosition = ClampToBounds(DesiredPosition(0f));
            transform.position = basePosition;
            lastTargetX = target.position.x;
        }
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            FindTarget();
            if (target == null) return;
            lastTargetX = target.position.x;
        }

        float dx = target.position.x - lastTargetX;
        lastTargetX = target.position.x;
        if (Mathf.Abs(dx) > 0.0005f)
        {
            float wanted = Mathf.Sign(dx) * lookAheadDistance;
            lookAhead = Mathf.MoveTowards(lookAhead, wanted, lookAheadSpeed * Time.deltaTime);
        }

        Vector3 desired = ClampToBounds(DesiredPosition(lookAhead));
        basePosition = Vector3.SmoothDamp(basePosition, desired, ref velocity, smoothTime);
        transform.position = basePosition + shakeOffset;
    }

    private Vector3 DesiredPosition(float ahead)
    {
        return new Vector3(target.position.x + offset.x + ahead,
                           target.position.y + offset.y,
                           transform.position.z);
    }

    private Vector3 ClampToBounds(Vector3 p)
    {
        if (!useBounds || cam == null || !cam.orthographic) return p;
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;

        float minX = minBounds.x + halfW, maxX = maxBounds.x - halfW;
        float minY = minBounds.y + halfH, maxY = maxBounds.y - halfH;
        p.x = minX > maxX ? (minBounds.x + maxBounds.x) * 0.5f : Mathf.Clamp(p.x, minX, maxX);
        p.y = minY > maxY ? (minBounds.y + maxBounds.y) * 0.5f : Mathf.Clamp(p.y, minY, maxY);
        return p;
    }

    private void FindTarget()
    {
        if (target != null) return;
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null) target = player.transform;
    }

    /// <summary>Camera shake for events (falling rocks, landing, door opening).</summary>
    public void Shake(float duration = 0.25f, float magnitude = 0.2f)
    {
        StopAllCoroutines();
        StartCoroutine(ShakeRoutine(duration, magnitude));
    }

    private IEnumerator ShakeRoutine(float duration, float magnitude)
    {
        float t = 0f;
        while (t < duration)
        {
            float fade = 1f - t / duration;
            shakeOffset = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0f) * magnitude * fade;
            t += Time.deltaTime;
            yield return null;
        }
        shakeOffset = Vector3.zero;
    }

    private void OnDrawGizmosSelected()
    {
        if (!useBounds) return;
        Gizmos.color = Color.yellow;
        Vector3 c = new Vector3((minBounds.x + maxBounds.x) * 0.5f, (minBounds.y + maxBounds.y) * 0.5f, 0f);
        Vector3 s = new Vector3(maxBounds.x - minBounds.x, maxBounds.y - minBounds.y, 0f);
        Gizmos.DrawWireCube(c, s);
    }
}
