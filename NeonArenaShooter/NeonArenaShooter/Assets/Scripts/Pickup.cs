using UnityEngine;

public class Pickup : MonoBehaviour
{
    public enum PickupType
    {
        Health,
        Ammo,
        Grenades
    }

    private PickupType type;
    private PlayerController player;
    private Vector3 startPosition;
    private float phase;

    public void Initialize(PickupType pickupType, PlayerController target)
    {
        type = pickupType;
        player = target;
        startPosition = transform.position;
        phase = Random.Range(0f, 6.28f);
    }

    private void Update()
    {
        transform.Rotate(Vector3.up, 55f * Time.deltaTime, Space.World);
        Vector3 position = startPosition;
        position.y += Mathf.Sin(Time.time * 2f + phase) * 0.12f;
        transform.position = position;

        if (player == null || player.IsDead)
            return;

        if (Vector3.Distance(player.transform.position + Vector3.up, transform.position) < 1.55f)
            Collect();
    }

    private void Collect()
    {
        if (type == PickupType.Health)
        {
            if (player.CurrentHealth >= player.MaxHealth)
                return;
            player.Heal(player.MaxHealth * 0.4f);
        }
        else
        {
            WeaponSystem weapons = player.GetComponent<WeaponSystem>();
            if (weapons == null)
                return;

            if (type == PickupType.Ammo)
                weapons.AddAmmoPercent(0.5f);
            else
                weapons.AddGrenadesPercent(0.5f);
        }

        Destroy(gameObject);
    }
}
