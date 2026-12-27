using UnityEngine;

/// <summary>
/// Simple lift door. The BoxCollider stays solid while closed and is disabled
/// immediately when the door starts opening.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class ArenaDoorController : MonoBehaviour
{
    private Vector3 closedPosition;
    private Vector3 openPosition;
    private BoxCollider doorCollider;
    private bool targetOpen;
    private float travelSpeed = 7f;

    public bool IsOpen { get { return targetOpen; } }

    public void Initialize(bool startOpen, float liftHeight)
    {
        doorCollider = GetComponent<BoxCollider>();
        doorCollider.isTrigger = false;
        doorCollider.enabled = !startOpen;

        closedPosition = transform.position;
        openPosition = closedPosition + Vector3.up * liftHeight;
        targetOpen = startOpen;
        transform.position = startOpen ? openPosition : closedPosition;
    }

    public void OpenDoor()
    {
        targetOpen = true;
        // Keep the solid collider enabled until the panel has physically lifted
        // above the player's head. This avoids walking through a still-visible door.
        if (doorCollider != null)
            doorCollider.enabled = true;
    }

    public void CloseDoor()
    {
        targetOpen = false;
        if (doorCollider != null)
            doorCollider.enabled = true;
    }

    public void ResetDoor(bool open)
    {
        targetOpen = open;
        transform.position = open ? openPosition : closedPosition;
        if (doorCollider != null)
            doorCollider.enabled = !open;
    }

    private void Update()
    {
        Vector3 target = targetOpen ? openPosition : closedPosition;
        transform.position = Vector3.MoveTowards(transform.position, target, travelSpeed * Time.deltaTime);

        if (doorCollider != null)
        {
            if (targetOpen)
            {
                // The lower edge must be above a 1.8 m player plus a safety margin.
                bool safelyRaised = transform.position.y >= closedPosition.y + 5.25f;
                doorCollider.enabled = !safelyRaised;
            }
            else
            {
                doorCollider.enabled = true;
            }
        }
    }
}
