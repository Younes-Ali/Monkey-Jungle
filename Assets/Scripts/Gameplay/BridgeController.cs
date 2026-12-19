using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A bridge made of planks that slides out of the ground / water when its switch is activated.
/// Put all plank objects under one empty parent and give that parent to Bridge Root.
/// The colliders are switched off while the bridge is retracted, so it cannot be walked on.
/// </summary>
public class BridgeController : MonoBehaviour
{
    [Header("Parts")]
    public Transform bridgeRoot;
    [Tooltip("Local offset from the extended position to the hidden (retracted) position.")]
    public Vector2 retractedOffset = new Vector2(0f, -5f);
    public float speed = 3.5f;
    public bool startsExtended = false;

    [Header("Events")]
    public UnityEvent onExtended = new UnityEvent();
    public UnityEvent onRetracted = new UnityEvent();

    private Vector3 extendedPosition;
    private Vector3 retractedPosition;
    private Collider2D[] colliders;
    private bool extended;
    private bool moving;
    private bool targetExtending;

    public bool IsExtended { get { return extended; } }

    private void Awake()
    {
        if (bridgeRoot == null) bridgeRoot = transform;
        extendedPosition = bridgeRoot.position;
        retractedPosition = extendedPosition + (Vector3)retractedOffset;
        colliders = bridgeRoot.GetComponentsInChildren<Collider2D>(true);

        if (startsExtended)
        {
            bridgeRoot.position = extendedPosition;
            extended = true;
        }
        else
        {
            bridgeRoot.position = retractedPosition;
            extended = false;
            SetColliders(false);
        }
    }

    // ------------------------------------------------------------------ public API
    public void Extend() { SetExtended(true); }
    public void Retract() { SetExtended(false); }
    public void Toggle() { SetExtended(!targetExtending); }

    public void SetExtended(bool value)
    {
        targetExtending = value;
        moving = true;
        if (value) SetColliders(true); // so the monkey can stand on it while it slides out
    }

    private void Update()
    {
        if (!moving) return;

        Vector3 goal = targetExtending ? extendedPosition : retractedPosition;
        bridgeRoot.position = Vector3.MoveTowards(bridgeRoot.position, goal, speed * Time.deltaTime);

        if ((bridgeRoot.position - goal).sqrMagnitude < 0.0001f)
        {
            bridgeRoot.position = goal;
            moving = false;
            extended = targetExtending;
            SetColliders(extended);
            if (extended)
            {
                AudioManager.Play("sfx_bridge", 0.75f, 1f, 0.03f);
                onExtended?.Invoke();
            }
            else onRetracted?.Invoke();
        }
    }

    private void SetColliders(bool value)
    {
        if (colliders == null) return;
        for (int i = 0; i < colliders.Length; i++)
            if (colliders[i] != null) colliders[i].enabled = value;
    }
}
