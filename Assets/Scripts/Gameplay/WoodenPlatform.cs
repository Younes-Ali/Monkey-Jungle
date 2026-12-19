using UnityEngine;

[RequireComponent(typeof(BoxCollider2D))]
[RequireComponent(typeof(PlatformEffector2D))]
public class WoodenPlatform : MonoBehaviour
{
    private void Awake()
    {
        BoxCollider2D col = GetComponent<BoxCollider2D>();
        PlatformEffector2D effector = GetComponent<PlatformEffector2D>();

        if (col == null || effector == null)
        {
            Debug.LogError("Required components are missing!", gameObject);
            enabled = false;
            return;
        }

        col.usedByEffector = true;
        col.isTrigger = false;

        effector.useOneWay = true;
        effector.surfaceArc = 160f;

        Debug.Log("Wooden Platform initialized successfully!", gameObject);
    }
}