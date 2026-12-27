using UnityEngine;

// Lightweight trigger hit zones attached to each enemy root. The root CharacterController
// remains responsible for movement collisions; these triggers only classify weapon hits.
public enum EnemyBodyPart
{
    Head,
    Chest,
    Abdomen,
    Arm,
    Leg,
    Body
}

[DisallowMultipleComponent]
public class EnemyHitbox : MonoBehaviour
{
    public EnemyAI Owner { get; private set; }
    public EnemyBodyPart BodyPart { get; private set; }
    public float DamageMultiplier { get; private set; }
    public bool IsHeadshot { get { return BodyPart == EnemyBodyPart.Head; } }

    public void Initialize(EnemyAI owner, EnemyBodyPart bodyPart, float multiplier)
    {
        Owner = owner;
        BodyPart = bodyPart;
        DamageMultiplier = multiplier;
    }
}
