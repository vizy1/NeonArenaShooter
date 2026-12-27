using UnityEngine;

public class EnemyProjectile : MonoBehaviour
{
    private Vector3 direction;
    private PlayerController target;
    private float speed = 35f;
    private float damagePercent = 2f;
    private float lifeTime = 6f;
    private const float HitRadius = 0.1f;

    public void Initialize(Vector3 shootDirection, PlayerController player, float projectileSpeed, float damageAsPercent)
    {
        direction = shootDirection.normalized;
        target = player;
        speed = Mathf.Max(1f, projectileSpeed);
        damagePercent = Mathf.Max(0f, damageAsPercent);
        transform.forward = direction;
    }

    private void Update()
    {
        float step = speed * Time.deltaTime;
        RaycastHit hit;

        // Enemy shots hit the player or solid environment geometry, but never
        // get blocked by their own squad colliders.
        int collisionMask = ~(1 << 9);
        if (Physics.SphereCast(transform.position, HitRadius, direction, out hit, step + 0.08f, collisionMask, QueryTriggerInteraction.Ignore))
        {
            PlayerController player = hit.collider.GetComponent<PlayerController>();
            if (player == null)
                player = hit.collider.GetComponentInParent<PlayerController>();

            if (player != null && !player.IsDead)
                player.TakeDamage(player.MaxHealth * damagePercent * 0.01f);

            Destroy(gameObject);
            return;
        }

        transform.position += direction * step;
        lifeTime -= Time.deltaTime;
        if (lifeTime <= 0f)
            Destroy(gameObject);
    }
}
