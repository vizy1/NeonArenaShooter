using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class ArenaProgressTrigger : MonoBehaviour
{
    private ArenaBootstrap arena;
    private bool isExitTrigger;
    private bool triggered;

    public void Initialize(ArenaBootstrap bootstrap, bool exitTrigger)
    {
        arena = bootstrap;
        isExitTrigger = exitTrigger;

        BoxCollider trigger = GetComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.enabled = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (triggered || arena == null)
            return;

        PlayerController player = other.GetComponent<PlayerController>();
        if (player == null)
            player = other.GetComponentInParent<PlayerController>();

        if (player == null)
            return;

        if (isExitTrigger)
        {
            if (arena.ExitUnlocked)
            {
                triggered = true;
                arena.CompleteLevel();
            }
        }
        else
        {
            triggered = true;
            arena.ActivateArena();
        }
    }

    public void ResetTrigger()
    {
        triggered = false;
    }
}
