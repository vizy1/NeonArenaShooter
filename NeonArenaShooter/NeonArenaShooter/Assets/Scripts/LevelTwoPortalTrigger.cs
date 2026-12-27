using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class LevelTwoPortalTrigger : MonoBehaviour
{
    private ArenaBootstrap arena;
    private bool used;

    public void Initialize(ArenaBootstrap bootstrap)
    {
        arena = bootstrap;
        BoxCollider trigger = GetComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.enabled = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (used || arena == null)
            return;

        PlayerController player = other.GetComponent<PlayerController>();
        if (player == null)
            player = other.GetComponentInParent<PlayerController>();
        if (player == null)
            return;

        used = true;
        arena.EnterSecondLevel();
    }

    public void ResetTrigger()
    {
        used = false;
    }
}
