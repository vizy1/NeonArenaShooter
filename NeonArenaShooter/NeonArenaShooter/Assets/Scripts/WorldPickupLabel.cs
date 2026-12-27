using UnityEngine;

public class WorldPickupLabel : MonoBehaviour
{
    private Transform targetCamera;
    private Renderer[] labelRenderers;
    private float maxDistance = 20f;

    private void Awake()
    {
        labelRenderers = GetComponentsInChildren<Renderer>(true);
    }

    private void LateUpdate()
    {
        if (targetCamera == null && Camera.main != null)
            targetCamera = Camera.main.transform;
        if (targetCamera == null)
            return;

        Vector3 toCamera = targetCamera.position - transform.position;
        if (toCamera.sqrMagnitude > 0.001f)
            // TextMesh front faces local -Z in this project setup; add a half-turn
            // so the readable side faces the player instead of showing mirrored glyphs.
            transform.rotation = Quaternion.LookRotation(toCamera.normalized, Vector3.up)
                * Quaternion.Euler(0f, 180f, 0f);

        bool visible = toCamera.sqrMagnitude <= maxDistance * maxDistance;
        if (labelRenderers != null)
        {
            for (int i = 0; i < labelRenderers.Length; i++)
            {
                if (labelRenderers[i] != null)
                    labelRenderers[i].enabled = visible;
            }
        }
    }
}
