using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class LevelTwoExitTrigger : MonoBehaviour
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
        if (used || arena == null || !arena.ExitUnlocked)
            return;

        PlayerController player = other.GetComponent<PlayerController>();
        if (player == null)
            player = other.GetComponentInParent<PlayerController>();
        if (player == null)
            return;

        used = true;
        arena.CompleteLevel();
    }

    public void ResetTrigger()
    {
        used = false;
    }
}
