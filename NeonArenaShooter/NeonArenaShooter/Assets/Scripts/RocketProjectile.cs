using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class RocketProjectile : MonoBehaviour
{
    private float damage = 85f;
    private float radius = 5f;
    private float fuseTime = 4f;
    private bool grenadeMode;
    private bool exploded;
    private PlayerController owner;
    private WeaponSystem hitReporter;

    public void Initialize(float explosionDamage, float explosionRadius, float fuse, PlayerController playerOwner, WeaponSystem reporter = null)
    {
        damage = explosionDamage;
        radius = explosionRadius;
        fuseTime = fuse;
        owner = playerOwner;
        hitReporter = reporter;
    }

    public void SetGrenadeMode()
    {
        grenadeMode = true;
    }

    private void Update()
    {
        if (exploded)
            return;
        fuseTime -= Time.deltaTime;
        if (fuseTime <= 0f)
            Explode();
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!grenadeMode)
            Explode();
    }

    private void Explode()
    {
        if (exploded)
            return;

        exploded = true;
        Vector3 explosionPosition = transform.position;
        Collider[] hitColliders = Physics.OverlapSphere(explosionPosition, radius, ~0, QueryTriggerInteraction.Collide);
        System.Collections.Generic.HashSet<EnemyAI> damagedEnemies = new System.Collections.Generic.HashSet<EnemyAI>();
        for (int i = 0; i < hitColliders.Length; i++)
        {
            EnemyAI enemy = hitColliders[i].GetComponent<EnemyAI>();
            if (enemy == null) enemy = hitColliders[i].GetComponentInParent<EnemyAI>();
            if (enemy != null && damagedEnemies.Add(enemy))
            {
                float distance = Vector3.Distance(explosionPosition, enemy.transform.position);
                float multiplier = Mathf.Clamp01(1f - distance / radius);
                bool killed;
                bool accepted = enemy.TakeDamage(damage * Mathf.Max(0.2f, multiplier), out killed);
                if (accepted && hitReporter != null) hitReporter.ShowHitMarker(false, killed);
            }
        }

        // The player is deliberately excluded from rocket/grenade damage. Rockets can still launch the player.
        if (!grenadeMode && owner != null && !owner.IsDead)
            owner.TryRocketJump(explosionPosition);

        Color explosionColor = grenadeMode ? new Color(0.2f, 1f, 0.35f) : new Color(1f, 0.32f, 0.06f);
        ArenaEffects.Explosion(explosionPosition, explosionColor, radius);
        Destroy(gameObject);
    }
}
