using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class EnemyAI : MonoBehaviour
{
    private PlayerController target;
    private CharacterController controller;
    private bool isJetpackSniper;
    private bool combatActive;
    private bool isDead;
    private float nextShotTime;
    private float verticalVelocity;
    private float health = 100f;
    private float strafeSeed;
    private float hoverBaseHeight;
    private float hoverPhase;
    private float attackAnimationUntil;
    private float recoilStartTime;
    private float recoilDuration;
    private float recoilAmount;

    private GameObject visualModel;
    private Transform visualRecoilPivot;
    private Animator animator;
    private Animation legacyAnimation;
    private AnimationClip idleClip;
    private AnimationClip moveClip;
    private AnimationClip attackClip;
    private AnimationClip deathClip;
    private AnimationClip flightClip;
    private string currentlyPlayingLegacy;
    private bool hasAnimatorController;

    private const float GroundGravity = 24f;
    private const float SoldierDamagePercent = 2f;
    private const float SniperDamagePercent = 30f;
    private const float MaxMoveStep = 0.02f;

    public bool IsJetpackSniper { get { return isJetpackSniper; } }
    public bool CombatActive { get { return combatActive; } }

    public void Initialize(PlayerController player, CharacterController enemyController, bool jetpackSniper)
    {
        target = player;
        controller = enemyController;
        isJetpackSniper = jetpackSniper;

        ConfigureCharacterController();
        CreateBodyHitboxes();
        strafeSeed = Random.Range(0f, 20f);
        hoverPhase = Random.Range(0f, 6.28f);
        hoverBaseHeight = transform.position.y;
        nextShotTime = Time.time + Random.Range(1f, 2.2f);
        health = 100f;
        combatActive = false;
        isDead = false;
    }

    private void ConfigureCharacterController()
    {
        if (controller == null)
            return;

        controller.enabled = false;
        controller.height = 1.9f;
        controller.radius = isJetpackSniper ? 0.44f : 0.48f;
        controller.center = new Vector3(0f, 0.95f, 0f);
        controller.stepOffset = 0.28f;
        controller.slopeLimit = 48f;
        controller.skinWidth = 0.06f;
        controller.minMoveDistance = 0f;
        controller.detectCollisions = true;
        controller.enableOverlapRecovery = true;
        controller.enabled = true;
        Physics.SyncTransforms();
    }

    private void CreateBodyHitboxes()
    {
        // Sizes are expressed in the enemy root's local coordinates (human height ~1.9m).
        // The separate CharacterController remains untouched and keeps world collision stable.
        CreateBoxHitbox("Head Hitbox", EnemyBodyPart.Head, 2.5f,
            new Vector3(0f, 1.68f, 0f), new Vector3(0.30f, 0.30f, 0.30f));
        CreateBoxHitbox("Chest Hitbox", EnemyBodyPart.Chest, 1.0f,
            new Vector3(0f, 1.28f, 0f), new Vector3(0.66f, 0.48f, 0.42f));
        CreateBoxHitbox("Abdomen Hitbox", EnemyBodyPart.Abdomen, 0.9f,
            new Vector3(0f, 0.91f, 0f), new Vector3(0.56f, 0.30f, 0.38f));
        CreateBoxHitbox("Left Arm Hitbox", EnemyBodyPart.Arm, 0.75f,
            new Vector3(-0.39f, 1.23f, 0f), new Vector3(0.23f, 0.56f, 0.28f));
        CreateBoxHitbox("Right Arm Hitbox", EnemyBodyPart.Arm, 0.75f,
            new Vector3(0.39f, 1.23f, 0f), new Vector3(0.23f, 0.56f, 0.28f));
        CreateBoxHitbox("Left Leg Hitbox", EnemyBodyPart.Leg, 0.8f,
            new Vector3(-0.17f, 0.48f, 0f), new Vector3(0.25f, 0.78f, 0.30f));
        CreateBoxHitbox("Right Leg Hitbox", EnemyBodyPart.Leg, 0.8f,
            new Vector3(0.17f, 0.48f, 0f), new Vector3(0.25f, 0.78f, 0.30f));
    }

    private void CreateBoxHitbox(string hitboxName, EnemyBodyPart part, float multiplier, Vector3 center, Vector3 size)
    {
        GameObject zone = new GameObject(hitboxName);
        zone.layer = gameObject.layer;
        zone.transform.SetParent(transform, false);
        zone.transform.localPosition = center;
        zone.transform.localRotation = Quaternion.identity;
        BoxCollider box = zone.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = size;
        EnemyHitbox hitbox = zone.AddComponent<EnemyHitbox>();
        hitbox.Initialize(this, part, multiplier);
    }

    public void SetVisualModel(GameObject model)
    {
        visualModel = model;
        if (visualModel == null)
            return;

        // A separate visual pivot provides clean firing recoil without moving the
        // CharacterController or disturbing the root bone / collision capsule.
        GameObject pivotObject = new GameObject("Enemy Visual Recoil Pivot");
        visualRecoilPivot = pivotObject.transform;
        visualRecoilPivot.SetParent(transform, false);
        visualRecoilPivot.localPosition = Vector3.zero;
        visualRecoilPivot.localRotation = Quaternion.identity;
        visualRecoilPivot.localScale = Vector3.one;
        visualRecoilPivot.gameObject.layer = visualModel.layer;
        visualModel.transform.SetParent(visualRecoilPivot, false);

        FitVisualToCollisionCapsule();

        animator = visualModel.GetComponentInChildren<Animator>(true);
        legacyAnimation = visualModel.GetComponentInChildren<Animation>(true);

        if (animator != null)
        {
            string controllerPath = isJetpackSniper
                ? "AnimationControllers/JetpackSniper"
                : "AnimationControllers/BasicSoldier";
            RuntimeAnimatorController runtimeController = Resources.Load<RuntimeAnimatorController>(controllerPath);

            if (runtimeController != null)
            {
                animator.runtimeAnimatorController = runtimeController;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.updateMode = AnimatorUpdateMode.Normal;
                hasAnimatorController = true;
                animator.Play(isJetpackSniper ? "Base Layer.Flight" : "Base Layer.Idle", 0, 0f);
            }
            else
            {
                Debug.LogWarning("Neon Arena: не найден Animator Controller " + controllerPath + ". Открой Unity и дождись генерации в Console или выбери Neon Arena > Build Enemy Animation Controllers.");
            }
        }

        if (!hasAnimatorController && legacyAnimation != null)
            SetupLegacyAnimations();

        if (isJetpackSniper)
            CreateJetpackVisuals();
    }

    private void FitVisualToCollisionCapsule()
    {
        Renderer[] renderers = visualModel.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0)
            return;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        if (bounds.size.y < 0.1f || bounds.size.y > 10f)
            return;

        // The GLB files are authored at human scale. Fit any importer/root
        // variation to the solid CharacterController and align the feet with
        // its bottom so no part of the visual model sinks into the floor.
        float desiredHeight = 1.82f;
        float scaleFactor = Mathf.Clamp(desiredHeight / bounds.size.y, 0.75f, 1.3f);
        visualModel.transform.localScale *= scaleFactor;
        Physics.SyncTransforms();

        renderers = visualModel.GetComponentsInChildren<Renderer>(true);
        bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        Vector3 correction = new Vector3(
            transform.position.x - bounds.center.x,
            transform.position.y - bounds.min.y,
            transform.position.z - bounds.center.z);
        visualModel.transform.position += correction;
        Physics.SyncTransforms();
    }

    private void SetupLegacyAnimations()
    {
        if (legacyAnimation == null)
            return;

        System.Collections.Generic.List<AnimationClip> clips = new System.Collections.Generic.List<AnimationClip>();
        foreach (AnimationState state in legacyAnimation)
        {
            if (state.clip != null && !clips.Contains(state.clip))
                clips.Add(state.clip);
        }

        clips.Sort(delegate(AnimationClip a, AnimationClip b)
        {
            return a.length.CompareTo(b.length);
        });

        if (clips.Count == 0)
            return;

        idleClip = FindLegacyClip(clips, "human_000108");
        moveClip = FindLegacyClip(clips, "human_000113");
        // 049 is the stable weapon-ready pose used for shot reactions. 115 is
        // the full-body fall/death clip and must never be played as a firing pose.
        attackClip = FindLegacyClip(clips, "human_000049");
        deathClip = FindLegacyClip(clips, "human_000115");
        flightClip = FindLegacyClip(clips, "human_000107");
        if (idleClip == null) idleClip = clips[0];
        if (moveClip == null) moveClip = clips[Mathf.Min(1, clips.Count - 1)];
        if (attackClip == null) attackClip = idleClip;
        if (flightClip == null) flightClip = idleClip;

        foreach (AnimationClip clip in clips)
        {
            AnimationState state = legacyAnimation[clip.name];
            if (state != null)
                state.wrapMode = WrapMode.Loop;
        }

        if (isJetpackSniper)
            PlayLegacyClip(flightClip, WrapMode.Loop);
        else
            PlayLegacyClip(idleClip, WrapMode.Loop);
    }

    private AnimationClip FindLegacyClip(System.Collections.Generic.List<AnimationClip> clips, string clipName)
    {
        for (int i = 0; i < clips.Count; i++)
        {
            if (string.Equals(clips[i].name, clipName, System.StringComparison.OrdinalIgnoreCase))
                return clips[i];
        }
        for (int i = 0; i < clips.Count; i++)
        {
            if (clips[i].name.IndexOf(clipName, System.StringComparison.OrdinalIgnoreCase) >= 0)
                return clips[i];
        }
        return null;
    }

    private void PlayLegacyClip(AnimationClip clip, WrapMode mode)
    {
        if (legacyAnimation == null || clip == null || currentlyPlayingLegacy == clip.name)
            return;

        AnimationState state = legacyAnimation[clip.name];
        if (state == null)
            return;

        state.wrapMode = mode;
        state.speed = 1f;
        legacyAnimation.CrossFade(clip.name, 0.14f);
        currentlyPlayingLegacy = clip.name;
    }

    private void PlayAttackAnimation()
    {
        recoilStartTime = Time.time;
        recoilDuration = isJetpackSniper ? 0.34f : 0.15f;
        recoilAmount = isJetpackSniper ? 0.065f : 0.035f;
        attackAnimationUntil = Time.time + recoilDuration;

        if (hasAnimatorController && animator != null)
        {
            AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
            if (IsAnimatorState(current, "Attack"))
                return;

            if (animator.IsInTransition(0) && IsAnimatorState(animator.GetNextAnimatorStateInfo(0), "Attack"))
                return;

            animator.ResetTrigger("Attack");
            animator.SetTrigger("Attack");
            return;
        }

        attackAnimationUntil = Time.time + (isJetpackSniper ? 0.7f : 0.42f);
        if (legacyAnimation != null && attackClip != null)
            PlayLegacyClip(attackClip, WrapMode.Once);
    }


    private bool IsAnimatorState(AnimatorStateInfo stateInfo, string stateName)
    {
        return stateInfo.IsName(stateName) || stateInfo.IsName("Base Layer." + stateName);
    }

    private void CreateJetpackVisuals()
    {
        GameObject thruster = new GameObject("Jetpack Thruster FX");
        thruster.transform.SetParent(transform, false);
        thruster.transform.localPosition = new Vector3(0f, 0.6f, -0.5f);

        ParticleSystem particles = thruster.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = particles.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.09f);
        main.startColor = new Color(0.15f, 0.78f, 1f, 0.85f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 90;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 28f;

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = 0.07f;
        shape.rotation = new Vector3(90f, 0f, 0f);

        ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
        color.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(new Color(0.8f, 0.95f, 1f), 0f),
                new GradientColorKey(new Color(0.08f, 0.55f, 1f), 1f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0.9f, 0f),
                new GradientAlphaKey(0f, 1f)
            });
        color.color = gradient;

        ParticleSystemRenderer particleRenderer = thruster.GetComponent<ParticleSystemRenderer>();
        Shader particleShader = Shader.Find("Particles/Standard Unlit");
        if (particleShader == null)
            particleShader = Shader.Find("Sprites/Default");
        if (particleShader != null)
        {
            particleRenderer.material = new Material(particleShader);
            particleRenderer.material.color = new Color(0.1f, 0.65f, 1f);
        }

        particles.Play();
    }

    public void SetCombatActive(bool active)
    {
        combatActive = active && !isDead;
        if (combatActive)
            nextShotTime = Time.time + Random.Range(0.6f, 1.8f);
    }

    private void Update()
    {
        if (!combatActive || isDead || target == null || target.IsDead || controller == null || !controller.enabled)
            return;

        Vector3 toPlayer = target.transform.position - transform.position;
        Vector3 flatToPlayer = new Vector3(toPlayer.x, 0f, toPlayer.z);
        float distance = flatToPlayer.magnitude;
        Vector3 direction = distance > 0.01f ? flatToPlayer.normalized : transform.forward;

        Vector3 movement = BuildMovement(direction, distance);
        movement = AvoidWalls(movement, direction);

        if (isJetpackSniper)
            MoveWithJetpack(movement);
        else
            MoveOnGround(movement);

        if (direction.sqrMagnitude > 0.01f)
        {
            Quaternion lookRotation = Quaternion.LookRotation(direction, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, lookRotation, Time.deltaTime * 5.5f);
        }

        UpdateAnimation(movement);

        float maxRange = isJetpackSniper ? 58f : 34f;
        if (distance < maxRange && Time.time >= nextShotTime && HasLineOfSight())
            ShootAtPlayer();
    }

    private Vector3 BuildMovement(Vector3 direction, float distance)
    {
        if (isJetpackSniper)
        {
            if (distance < 19f)
                return -direction;
            if (distance > 37f)
                return direction;
        }
        else
        {
            if (distance > 8.5f)
                return direction;
            if (distance < 5f)
                return -direction * 0.65f;
        }

        float strafe = Mathf.Sin(Time.time * (isJetpackSniper ? 0.8f : 1.25f) + strafeSeed) >= 0f ? 1f : -1f;
        return Vector3.Cross(direction, Vector3.up) * strafe;
    }

    private Vector3 AvoidWalls(Vector3 desired, Vector3 directionToPlayer)
    {
        if (desired.sqrMagnitude < 0.01f || controller == null)
            return Vector3.zero;

        Vector3 normalized = desired.normalized;
        float radius = Mathf.Max(0.2f, controller.radius * 0.9f);
        Vector3 capsuleBottom = transform.position + Vector3.up * (controller.center.y - controller.height * 0.5f + radius);
        Vector3 capsuleTop = transform.position + Vector3.up * (controller.center.y + controller.height * 0.5f - radius);
        float castDistance = controller.radius + 1.25f;
        RaycastHit hit;
        int obstacleMask = ~((1 << 8) | (1 << 9));

        if (Physics.CapsuleCast(capsuleBottom, capsuleTop, radius, normalized,
            out hit, castDistance, obstacleMask, QueryTriggerInteraction.Ignore))
        {
            Vector3 tangent = Vector3.ProjectOnPlane(normalized, hit.normal);
            if (tangent.sqrMagnitude < 0.01f)
                tangent = Vector3.Cross(hit.normal, Vector3.up);
            if (Vector3.Dot(tangent, directionToPlayer) < 0f)
                tangent = -tangent;

            if (tangent.sqrMagnitude > 0.01f)
                normalized = tangent.normalized;
        }

        return normalized;
    }

    private void MoveOnGround(Vector3 movement)
    {
        if (controller.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;
        else
            verticalVelocity -= GroundGravity * Time.deltaTime;

        float speed = 3.4f;
        CollisionFlags flags = MoveInSteps((movement * speed) + Vector3.up * verticalVelocity);
        if ((flags & CollisionFlags.Below) != 0)
            verticalVelocity = -2f;
    }

    private void MoveWithJetpack(Vector3 movement)
    {
        float hoverOffset = Mathf.Sin(Time.time * 1.65f + hoverPhase) * 0.32f;
        float targetHeight = hoverBaseHeight + hoverOffset;
        float verticalSpeed = Mathf.Clamp((targetHeight - transform.position.y) * 2.6f, -2.6f, 2.6f);
        float speed = 4.2f;

        // The CharacterController remains enabled while flying. It still blocks
        // the jetpack unit against solid world geometry and cannot pass through walls.
        MoveInSteps((movement * speed) + Vector3.up * verticalSpeed);

        if (visualModel != null)
        {
            float lean = Mathf.Clamp(Vector3.Dot(transform.right, movement) * -9f, -9f, 9f);
            Quaternion targetRotation = Quaternion.Euler(0f, 0f, lean);
            visualModel.transform.localRotation = Quaternion.Slerp(
                visualModel.transform.localRotation, targetRotation, Time.deltaTime * 3f);
        }
    }

    private CollisionFlags MoveInSteps(Vector3 velocity)
    {
        if (controller == null || !controller.enabled)
            return CollisionFlags.None;

        float remaining = Time.deltaTime;
        CollisionFlags combined = CollisionFlags.None;
        int worldMask = ~((1 << 8) | (1 << 9));
        while (remaining > 0f)
        {
            float step = Mathf.Min(MaxMoveStep, remaining);
            Vector3 requested = velocity * step;
            Vector3 horizontal = new Vector3(requested.x, 0f, requested.z);
            if (horizontal.sqrMagnitude > 0.000001f)
                horizontal = ClipHorizontalStep(horizontal, worldMask);

            combined |= controller.Move(horizontal + Vector3.up * requested.y);
            remaining -= step;
        }

        RecoverIfBelowMainFloor();
        return combined;
    }

    private Vector3 ClipHorizontalStep(Vector3 displacement, int worldMask)
    {
        float distance = displacement.magnitude;
        if (distance < 0.0001f)
            return Vector3.zero;

        Vector3 direction = displacement / distance;
        float radius = Mathf.Max(0.18f, controller.radius * 0.94f);
        Vector3 bottom = transform.position + Vector3.up * (controller.center.y - controller.height * 0.5f + radius);
        Vector3 top = transform.position + Vector3.up * (controller.center.y + controller.height * 0.5f - radius);
        RaycastHit hit;
        if (!Physics.CapsuleCast(bottom, top, radius, direction, out hit,
            distance + controller.skinWidth, worldMask, QueryTriggerInteraction.Ignore))
            return displacement;

        // Do not let an intersecting wall push the root through itself. Stop just
        // before the contact and preserve the component parallel to the wall.
        if (Mathf.Abs(hit.normal.y) > 0.55f || Vector3.Dot(direction, hit.normal) > -0.05f)
            return displacement;

        float safeDistance = Mathf.Clamp(hit.distance - controller.skinWidth - 0.012f, 0f, distance);
        Vector3 allowed = direction * safeDistance;
        Vector3 remainder = displacement - allowed;
        Vector3 slide = Vector3.ProjectOnPlane(remainder, hit.normal);
        slide.y = 0f;

        if (slide.sqrMagnitude > 0.000001f)
        {
            float slideDistance = slide.magnitude;
            Vector3 slideDirection = slide / slideDistance;
            Vector3 shiftedPosition = transform.position + allowed;
            Vector3 shiftedBottom = shiftedPosition + Vector3.up * (controller.center.y - controller.height * 0.5f + radius);
            Vector3 shiftedTop = shiftedPosition + Vector3.up * (controller.center.y + controller.height * 0.5f - radius);
            RaycastHit slideHit;
            if (Physics.CapsuleCast(shiftedBottom, shiftedTop, radius, slideDirection,
                out slideHit, slideDistance + controller.skinWidth, worldMask, QueryTriggerInteraction.Ignore) &&
                Vector3.Dot(slideDirection, slideHit.normal) < -0.05f)
            {
                float slideSafe = Mathf.Clamp(slideHit.distance - controller.skinWidth - 0.012f, 0f, slideDistance);
                slide = slideDirection * slideSafe;
            }
        }

        return allowed + slide;
    }

    private void RecoverIfBelowMainFloor()
    {
        if (isJetpackSniper || controller == null || !controller.enabled || transform.position.y > -0.08f)
            return;

        // Main Floor is the only object on layer 10, so this cannot snap a soldier
        // onto the top of a crate/platform while it is walking underneath it.
        RaycastHit groundHit;
        Vector3 rayOrigin = new Vector3(transform.position.x, 4f, transform.position.z);
        if (Physics.Raycast(rayOrigin, Vector3.down, out groundHit, 12f, 1 << 10, QueryTriggerInteraction.Ignore))
        {
            controller.enabled = false;
            Vector3 corrected = transform.position;
            corrected.y = groundHit.point.y + 0.025f;
            transform.position = corrected;
            controller.enabled = true;
            verticalVelocity = 0f;
            Physics.SyncTransforms();
        }
    }

    private void LateUpdate()
    {
        // Recoil is a short, deterministic impulse on the visual pivot only. It
        // never changes the collision capsule position or the enemy navigation.
        if (visualRecoilPivot != null)
        {
            float p = recoilDuration > 0.001f
                ? Mathf.Clamp01((Time.time - recoilStartTime) / recoilDuration)
                : 1f;
            float envelope = p < 1f ? Mathf.Sin(p * Mathf.PI) : 0f;
            visualRecoilPivot.localPosition = Vector3.back * (recoilAmount * envelope);
            visualRecoilPivot.localRotation = Quaternion.Euler(-3.2f * envelope, 0f, isJetpackSniper ? 0f : 0.8f * envelope);
        }

        if (isJetpackSniper || visualModel == null || controller == null || !controller.enabled)
            return;

        Renderer[] renderers = visualModel.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return;

        Bounds visualBounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            visualBounds.Encapsulate(renderers[i].bounds);

        float footError = controller.bounds.min.y - visualBounds.min.y;
        if (Mathf.Abs(footError) < 0.22f && Mathf.Abs(footError) > 0.003f)
            visualModel.transform.position += Vector3.up * Mathf.Clamp(footError, -0.025f, 0.025f);
    }

    private void UpdateAnimation(Vector3 movement)
    {
        if (hasAnimatorController && animator != null)
        {
            if (!isJetpackSniper)
            {
                Vector3 actualVelocity = controller != null ? controller.velocity : movement;
                actualVelocity.y = 0f;
                animator.SetBool("Moving", actualVelocity.sqrMagnitude > 0.16f);
            }
            return;
        }

        if (legacyAnimation == null)
            return;

        if (Time.time < attackAnimationUntil && attackClip != null)
            PlayLegacyClip(attackClip, WrapMode.Once);
        else if (isJetpackSniper)
            PlayLegacyClip(flightClip, WrapMode.Loop);
        else if (movement.sqrMagnitude > 0.1f)
            PlayLegacyClip(moveClip, WrapMode.Loop);
        else
            PlayLegacyClip(idleClip, WrapMode.Loop);
    }

    private bool HasLineOfSight()
    {
        Vector3 origin = transform.position + Vector3.up * (isJetpackSniper ? 1.55f : 1.4f);
        Vector3 targetPoint = target.transform.position + Vector3.up * 1.2f;
        Vector3 ray = targetPoint - origin;
        float distance = ray.magnitude;
        if (distance <= 0.01f)
            return true;

        RaycastHit hit;
        int mask = ~(1 << 9);
        if (Physics.Raycast(origin, ray.normalized, out hit, distance + 0.35f, mask, QueryTriggerInteraction.Ignore))
        {
            PlayerController hitPlayer = hit.collider.GetComponent<PlayerController>();
            if (hitPlayer == null)
                hitPlayer = hit.collider.GetComponentInParent<PlayerController>();
            return hitPlayer == target;
        }

        return false;
    }

    private void ShootAtPlayer()
    {
        if (isJetpackSniper)
            nextShotTime = Time.time + Random.Range(3.0f, 4.1f);
        else
            nextShotTime = Time.time + Random.Range(0.23f, 0.34f);

        Vector3 origin = transform.position + Vector3.up * (isJetpackSniper ? 1.5f : 1.35f) + transform.forward * 0.48f;
        Vector3 targetPoint = target.transform.position + Vector3.up * 1.2f;
        Vector3 direction = (targetPoint - origin).normalized;

        float spread = isJetpackSniper ? 0.0025f : 0.055f;
        direction = (direction + Random.insideUnitSphere * spread).normalized;

        Color boltColor = isJetpackSniper
            ? new Color(1f, 0.25f, 0.06f)
            : new Color(1f, 0.035f, 0.045f);

        GameObject bolt = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bolt.name = isJetpackSniper ? "Sniper High Velocity Round" : "Rifle Rapid Bolt";
        bolt.layer = 9;
        bolt.transform.position = origin;
        bolt.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        bolt.transform.localScale = isJetpackSniper
            ? new Vector3(0.11f, 0.11f, 0.42f)
            : new Vector3(0.09f, 0.09f, 0.2f);

        Renderer renderer = bolt.GetComponent<Renderer>();
        renderer.material.color = boltColor;
        if (renderer.material.HasProperty("_EmissionColor"))
        {
            renderer.material.EnableKeyword("_EMISSION");
            renderer.material.SetColor("_EmissionColor", boltColor * (isJetpackSniper ? 4f : 2.3f));
        }

        Collider boltCollider = bolt.GetComponent<Collider>();
        if (boltCollider != null)
            Destroy(boltCollider);

        TrailRenderer trail = bolt.AddComponent<TrailRenderer>();
        trail.time = isJetpackSniper ? 0.24f : 0.14f;
        trail.startWidth = isJetpackSniper ? 0.13f : 0.08f;
        trail.endWidth = 0.005f;
        Shader trailShader = Shader.Find("Sprites/Default");
        if (trailShader != null)
            trail.material = new Material(trailShader);
        trail.startColor = boltColor;
        trail.endColor = new Color(boltColor.r, boltColor.g, boltColor.b, 0f);

        EnemyProjectile projectile = bolt.AddComponent<EnemyProjectile>();
        float projectileSpeed = isJetpackSniper ? 115f : 38f;
        float damagePercent = isJetpackSniper ? SniperDamagePercent : SoldierDamagePercent;
        projectile.Initialize(direction, target, projectileSpeed, damagePercent);

        if (ArenaBootstrap.Instance != null && ArenaBootstrap.Instance.ProjectileRoot != null)
            bolt.transform.SetParent(ArenaBootstrap.Instance.ProjectileRoot, true);

        PlayAttackAnimation();
    }

    public bool TakeDamage(float amount)
    {
        bool killed;
        return TakeDamage(amount, out killed);
    }

    // Returns true when damage was accepted; killed reports whether this hit defeated the enemy.
    public bool TakeDamage(float amount, out bool killed)
    {
        killed = false;
        // Enemies are invulnerable while staged in the safe room; the arena
        // trigger must activate the encounter before the player can damage them.
        if (isDead || !combatActive)
            return false;

        health -= amount;
        if (health <= 0f)
        {
            killed = true;
            isDead = true;
            combatActive = false;
            if (controller != null)
                controller.enabled = false;

            bool hasDeathAnimation = false;
            if (hasAnimatorController && animator != null)
            {
                animator.ResetTrigger("Attack");
                animator.SetTrigger("Die");
                hasDeathAnimation = true;
            }
            else if (legacyAnimation != null && deathClip != null)
            {
                PlayLegacyClip(deathClip, WrapMode.Once);
                hasDeathAnimation = true;
            }

            if (ArenaBootstrap.Instance != null)
                ArenaBootstrap.Instance.OnEnemyDefeated(this);

            // Keep the defeated character in the arena long enough for the
            // supplied 115 fall animation to finish before removing the object.
            Destroy(gameObject, hasDeathAnimation ? Mathf.Max(1.85f, deathClip != null ? deathClip.length : 0f) : 0.18f);
        }

        return true;
    }
}
