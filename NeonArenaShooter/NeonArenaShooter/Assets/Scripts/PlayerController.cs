using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    public float MaxHealth = 100f;
    public float CurrentHealth { get; private set; }
    public bool IsDead { get; private set; }

    private CharacterController characterController;
    private Camera playerCamera;
    private WeaponSystem weaponSystem;
    private float verticalVelocity;
    private float cameraPitch;
    private float cameraRoll;
    private int jumpsRemaining = 2;
    private const float WalkSpeed = 7f;
    private const float SprintSpeed = 10.5f;
    private const float JumpForce = 9f;
    private const float Gravity = 22f;
    private const float StandingHeight = 1.8f;
    private const float CrouchingHeight = 1.05f;
    private const float StandingCameraHeight = 1.57f;
    private const float CrouchingCameraHeight = 0.93f;
    private const float CrouchTransitionSpeed = 8.5f;
    private bool isCrouching;
    private bool isWallRunning;
    private Vector3 currentWallNormal;
    private Vector3 wallJumpMomentum;
    private float wallRunBlockedUntil;

    public bool IsCrouching { get { return isCrouching; } }

    public void Initialize(CharacterController controller, Camera camera)
    {
        characterController = controller;
        playerCamera = camera;
        CurrentHealth = MaxHealth;
        IsDead = false;
    }

    public void SetWeaponSystem(WeaponSystem weapons)
    {
        weaponSystem = weapons;
    }

    private void Start()
    {
        GameSettings.Load();
    }

    private void Update()
    {
        ArenaGameManager manager = ArenaGameManager.Instance;
        if (IsDead || manager == null || !manager.GameplayActive)
            return;

        float sensitivity = GameSettings.MouseSensitivity;
        float mouseX = Input.GetAxis("Mouse X") * sensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * sensitivity;
        transform.Rotate(Vector3.up * mouseX);
        cameraPitch -= GameSettings.InvertMouseY ? -mouseY : mouseY;
        cameraPitch = Mathf.Clamp(cameraPitch, -88f, 88f);

        UpdateCrouch();

        bool grounded = characterController.isGrounded;
        if (grounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
            jumpsRemaining = 2;
        }

        if (Input.GetKeyDown(KeyCode.Space))
        {
            if (isWallRunning && currentWallNormal.sqrMagnitude > 0.5f)
            {
                // Wall kick: strong lift plus a clear push away from the surface.
                wallJumpMomentum = currentWallNormal.normalized * 8.5f + transform.forward * 3.8f;
                verticalVelocity = JumpForce * 1.12f;
                jumpsRemaining = 1; // retain one extra air jump after the wall kick
                wallRunBlockedUntil = Time.time + 0.32f;
                isWallRunning = false;
                currentWallNormal = Vector3.zero;
            }
            else if (jumpsRemaining > 0)
            {
                verticalVelocity = JumpForce;
                jumpsRemaining--;
            }
        }

        float horizontal = Input.GetAxisRaw("Horizontal");
        float vertical = Input.GetAxisRaw("Vertical");
        Vector3 inputDirection = transform.right * horizontal + transform.forward * vertical;
        inputDirection = Vector3.ClampMagnitude(inputDirection, 1f);

        bool sprinting = !isCrouching && Input.GetKey(KeyCode.LeftShift);
        float moveSpeed = isCrouching ? 3.6f : (sprinting ? SprintSpeed : WalkSpeed);
        Vector3 moveDirection = inputDirection;
        bool wallRunning = false;
        Vector3 wallRunDirection;
        Vector3 wallNormal;

        if (!isCrouching && !grounded && sprinting && Time.time >= wallRunBlockedUntil &&
            inputDirection.sqrMagnitude > 0.08f && TryFindWallRunDirection(inputDirection, out wallRunDirection, out wallNormal))
        {
            wallRunning = true;
            moveDirection = wallRunDirection;
            moveSpeed = SprintSpeed * 1.05f;
            currentWallNormal = wallNormal;
            verticalVelocity = Mathf.Clamp(verticalVelocity, -1.6f, 1.4f);
            verticalVelocity -= Gravity * 0.12f * Time.deltaTime;
        }
        else
        {
            verticalVelocity -= Gravity * Time.deltaTime;
        }

        Vector3 horizontalVelocity = moveDirection * moveSpeed;
        if (wallJumpMomentum.sqrMagnitude > 0.04f)
        {
            horizontalVelocity += wallJumpMomentum;
            wallJumpMomentum = Vector3.MoveTowards(wallJumpMomentum, Vector3.zero, 18f * Time.deltaTime);
        }
        characterController.Move((horizontalVelocity + Vector3.up * verticalVelocity) * Time.deltaTime);
        isWallRunning = wallRunning;
        if (!wallRunning && Time.time > wallRunBlockedUntil) currentWallNormal = Vector3.zero;

        float targetRoll = 0f;
        if (wallRunning)
            targetRoll = Vector3.Dot(transform.right, moveDirection) > 0.1f ? -11f : 11f;

        cameraRoll = Mathf.Lerp(cameraRoll, targetRoll, Time.deltaTime * 8f);
        playerCamera.transform.localRotation = Quaternion.Euler(cameraPitch, 0f, cameraRoll);
    }


    private void UpdateCrouch()
    {
        bool wantsCrouch = Input.GetKey(KeyCode.C);
        if (wantsCrouch)
            isCrouching = true;
        else if (isCrouching && CanStandUp())
            isCrouching = false;

        float desiredHeight = isCrouching ? CrouchingHeight : StandingHeight;
        float nextHeight = Mathf.MoveTowards(characterController.height, desiredHeight,
            CrouchTransitionSpeed * Time.deltaTime);
        characterController.height = nextHeight;
        characterController.center = new Vector3(0f, nextHeight * 0.5f, 0f);

        Vector3 cameraPosition = playerCamera.transform.localPosition;
        float desiredCameraY = isCrouching ? CrouchingCameraHeight : StandingCameraHeight;
        cameraPosition.y = Mathf.MoveTowards(cameraPosition.y, desiredCameraY,
            CrouchTransitionSpeed * Time.deltaTime);
        playerCamera.transform.localPosition = cameraPosition;
    }

    private bool CanStandUp()
    {
        if (characterController == null)
            return true;

        float radius = characterController.radius * 0.92f;
        Vector3 bottom = transform.position + Vector3.up * (radius + 0.02f);
        Vector3 top = transform.position + Vector3.up * (StandingHeight - radius);
        int mask = ~(1 << gameObject.layer);
        Collider[] overlaps = Physics.OverlapCapsule(bottom, top, radius, mask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < overlaps.Length; i++)
        {
            Collider hit = overlaps[i];
            if (hit == null || hit.transform == transform || hit.transform.IsChildOf(transform))
                continue;
            if (hit.isTrigger)
                continue;
            return false;
        }
        return true;
    }

    private bool TryFindWallRunDirection(Vector3 inputDirection, out Vector3 wallDirection, out Vector3 wallNormal)
    {
        wallDirection = Vector3.zero;
        wallNormal = Vector3.zero;
        Vector3 origin = transform.position + Vector3.up * 1.1f;
        RaycastHit hit;
        bool found = Physics.Raycast(origin, transform.right, out hit, 1.05f) ||
                     Physics.Raycast(origin, -transform.right, out hit, 1.05f);
        if (!found || Mathf.Abs(Vector3.Dot(hit.normal, Vector3.up)) > 0.28f)
            return false;

        Vector3 tangent = Vector3.Cross(hit.normal, Vector3.up).normalized;
        if (Vector3.Dot(tangent, inputDirection) < 0f)
            tangent = -tangent;
        if (Vector3.Dot(tangent, inputDirection.normalized) < 0.35f)
            return false;

        wallDirection = tangent;
        wallNormal = hit.normal;
        return true;
    }

    public void AddWeaponRecoil(float pitch, float yaw)
    {
        cameraPitch = Mathf.Clamp(cameraPitch - pitch, -88f, 88f);
        transform.Rotate(Vector3.up * yaw);
    }

    // Rocket jump uses the full normal jump impulse (100% jump height).
    public void TryRocketJump(Vector3 explosionPosition)
    {
        Vector3 flatOffset = transform.position - explosionPosition;
        flatOffset.y = 0f;
        bool explosionBelowFeet = explosionPosition.y <= transform.position.y + 0.45f;
        if (flatOffset.magnitude <= 1.65f && explosionBelowFeet)
        {
            verticalVelocity = Mathf.Max(verticalVelocity, JumpForce);
            jumpsRemaining = Mathf.Max(jumpsRemaining, 1);
        }
    }

    public void TeleportThroughPortal(Vector3 destination, Quaternion rotation)
    {
        if (characterController != null)
            characterController.enabled = false;

        transform.SetPositionAndRotation(destination, rotation);
        Physics.SyncTransforms();

        if (characterController != null)
            characterController.enabled = true;
    }

    // Used for campaign transitions rather than ordinary Portal Gun traversal.
    // It clears movement state so a jump/crouch from level one cannot leak into level two.
    public void TeleportToLevel(Vector3 destination, Quaternion rotation)
    {
        if (characterController != null)
            characterController.enabled = false;

        transform.SetPositionAndRotation(destination, rotation);
        verticalVelocity = 0f;
        wallJumpMomentum = Vector3.zero;
        isWallRunning = false;
        currentWallNormal = Vector3.zero;
        jumpsRemaining = 2;
        cameraPitch = 0f;
        cameraRoll = 0f;
        isCrouching = false;

        if (characterController != null)
        {
            characterController.height = StandingHeight;
            characterController.center = new Vector3(0f, StandingHeight * 0.5f, 0f);
        }
        if (playerCamera != null)
        {
            playerCamera.transform.localRotation = Quaternion.identity;
            playerCamera.transform.localPosition = new Vector3(0f, StandingCameraHeight, 0f);
        }

        Physics.SyncTransforms();
        if (characterController != null)
            characterController.enabled = true;
    }

    public void TakeDamage(float amount)
    {
        if (IsDead)
            return;

        CurrentHealth = Mathf.Clamp(CurrentHealth - amount, 0f, MaxHealth);
        if (CurrentHealth <= 0f)
        {
            IsDead = true;
            if (weaponSystem != null)
            {
                weaponSystem.CancelAltModes();
                weaponSystem.enabled = false;
            }
            ArenaGameManager manager = ArenaGameManager.Instance;
            if (manager != null)
                manager.OnPlayerDeath();
        }
    }

    public void Heal(float amount)
    {
        if (!IsDead)
            CurrentHealth = Mathf.Clamp(CurrentHealth + amount, 0f, MaxHealth);
    }

    public void Respawn()
    {
        PortalGunController portalGun = GetComponent<PortalGunController>();
        if (portalGun != null)
            portalGun.ClearPortals();

        if (characterController != null)
            characterController.enabled = false;
        if (ArenaBootstrap.Instance != null)
            transform.position = ArenaBootstrap.Instance.PlayerSpawnPoint;
        transform.rotation = ArenaBootstrap.Instance != null
            ? ArenaBootstrap.Instance.PlayerSpawnRotation
            : Quaternion.identity;
        cameraPitch = 0f;
        cameraRoll = 0f;
        verticalVelocity = 0f;
        wallJumpMomentum = Vector3.zero;
        isWallRunning = false;
        currentWallNormal = Vector3.zero;
        jumpsRemaining = 2;
        isCrouching = false;
        if (characterController != null)
        {
            characterController.height = StandingHeight;
            characterController.center = new Vector3(0f, StandingHeight * 0.5f, 0f);
        }
        if (playerCamera != null)
            playerCamera.transform.localPosition = new Vector3(0f, StandingCameraHeight, 0f);
        CurrentHealth = MaxHealth;
        IsDead = false;
        if (characterController != null)
            characterController.enabled = true;
        if (weaponSystem != null)
        {
            weaponSystem.enabled = true;
            weaponSystem.ResetWeapons();
        }
    }
}
