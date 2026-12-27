using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class SafeZoneDoorTrigger : MonoBehaviour
{
    private ArenaBootstrap arena;
    private PlayerController player;
    private bool playerNearby;

    public void Initialize(ArenaBootstrap bootstrap)
    {
        arena = bootstrap;
        BoxCollider trigger = GetComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.enabled = true;
    }

    private void Update()
    {
        if (arena == null)
            return;

        if (player == null)
            player = FindObjectOfType<PlayerController>();

        if (player == null || arena.CombatActive || arena.EntryDoorOpen)
        {
            playerNearby = false;
            return;
        }

        Vector3 flatOffset = player.transform.position - transform.position;
        flatOffset.y = 0f;
        playerNearby = flatOffset.sqrMagnitude <= 4.8f * 4.8f;

        if (playerNearby && Input.GetKeyDown(KeyCode.E) && ArenaGameManager.Instance != null && ArenaGameManager.Instance.GameplayActive)
        {
            arena.OpenSafeZoneDoor();
            playerNearby = false;
        }
    }

    private void OnGUI()
    {
        if (!playerNearby || arena == null || ArenaGameManager.Instance == null || !ArenaGameManager.Instance.GameplayActive)
            return;

        GUIStyle style = new GUIStyle(GUI.skin.box);
        style.fontSize = 20;
        style.alignment = TextAnchor.MiddleCenter;
        style.normal.textColor = Color.white;
        GUI.Box(new Rect(Screen.width * 0.5f - 190f, Screen.height * 0.72f, 380f, 42f), "[E] ОТКРЫТЬ ДВЕРЬ НА АРЕНУ", style);
    }
}
