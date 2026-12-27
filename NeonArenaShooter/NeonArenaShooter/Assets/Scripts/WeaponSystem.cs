using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WeaponSystem : MonoBehaviour
{
    private class WeaponData
    {
        public string Name;
        public int ClipSize;
        public int Clip;
        public int Reserve;
        public int MaxReserve;
        public float Damage;
        public float FireRate;
        public float Range;
        public int Pellets;
        public float Spread;
        public bool IsRocket;
        public Color ViewColor;
        public float RecoilPitch;
        public float RecoilYaw;
        public float RecoilPosition;
        public float NextShotTime;

        public WeaponData(string name, int clipSize, int reserve, float damage, float fireRate,
            float range, int pellets, float spread, bool rocket, Color color,
            float recoilPitch, float recoilYaw, float recoilPosition)
        {
            Name = name;
            ClipSize = clipSize;
            Clip = clipSize;
            Reserve = reserve;
            MaxReserve = reserve;
            Damage = damage;
            FireRate = fireRate;
            Range = range;
            Pellets = pellets;
            Spread = spread;
            IsRocket = rocket;
            ViewColor = color;
            RecoilPitch = recoilPitch;
            RecoilYaw = recoilYaw;
            RecoilPosition = recoilPosition;
        }
    }

    private readonly List<WeaponData> weapons = new List<WeaponData>();
    private Camera playerCamera;
    private PlayerController player;
    private AudioSource audioSource;
    private AudioClip[] shotClips;
    private int currentWeaponIndex;
    private int grenades = 3;
    private const int MaxGrenades = 6;
    private Transform viewModelRoot;
    private GameObject muzzleFlash;
    private Light muzzleLight;
    private float muzzleFlashEndTime;
    private Vector3 viewModelHome = new Vector3(0.52f, -0.41f, 0.78f);
    private Vector3 importedMuzzlePosition;
    private bool hasImportedMuzzlePosition;
    private Vector3 recoilOffset;
    private Vector3 recoilRotation;
    private bool isAiming;
    private bool isScoped;
    private bool isRocketAiming;
    private int burstShotsRemaining;
    private float nextBurstShotTime;
    private Texture2D scopeMaskTexture;
    private Texture2D whiteTexture;
    private PortalGunController portalGun;
    private bool isReloading;
    private float reloadStartedAt;
    private float reloadDuration = 1.4f;
    private int reloadWeaponIndex = -1;
    private int reloadAmmoAmount;
    private Coroutine reloadCoroutine;
    private Transform leftHandRoot;
    private Transform rightHandRoot;
    private bool hideLeftHandOutsideReload;
    private GameObject reloadAmmoVisual;
    private Vector3 leftHandHome;
    private Vector3 rightHandHome;
    private Vector3 sightLocalPoint = new Vector3(0f, 0.13f, 0.37f);
    private bool hasSightPoint;
    private float hitMarkerEndTime;
    private float hitMarkerStartTime;
    private Color hitMarkerColor = Color.white;
    private bool hitMarkerVisible;

    public string CurrentWeaponName
    {
        get { return weapons.Count > 0 ? weapons[currentWeaponIndex].Name : "Нет оружия"; }
    }

    public string CurrentAmmoText
    {
        get
        {
            if (weapons.Count == 0)
                return "0 / 0";
            if (currentWeaponIndex == 5)
                return "ЛКМ / ПКМ";
            WeaponData weapon = weapons[currentWeaponIndex];
            return weapon.Clip + " / " + weapon.Reserve;
        }
    }

    public int Grenades { get { return grenades; } }
    public int CurrentWeaponIndex { get { return currentWeaponIndex; } }

    public void SetPortalGun(PortalGunController controller) { portalGun = controller; }
    public string AlternateFireHint
    {
        get
        {
            if (currentWeaponIndex == 0) return "ПКМ — точное прицеливание (центр экрана)";
            if (currentWeaponIndex == 1) return "ПКМ — выстрел из двух стволов";
            if (currentWeaponIndex == 2) return "ПКМ — очередь из трёх";
            if (currentWeaponIndex == 4) return "ПКМ — оптический прицел";
            if (currentWeaponIndex == 3) return "ПКМ — точное наведение";
            if (currentWeaponIndex == 5) return "ЛКМ — синий портал / ПКМ — оранжевый портал";
            return "";
        }
    }

    public void Initialize(Camera camera)
    {
        playerCamera = camera;
        player = GetComponent<PlayerController>();
        weapons.Clear();
        weapons.Add(new WeaponData("Автомат", 30, 180, 18f, 10f, 90f, 1, 0.012f, false, new Color(0.2f, 0.8f, 0.9f), 1.2f, 0.35f, 0.05f));
        weapons.Add(new WeaponData("Двустволка", 2, 40, 10f, 1.1f, 30f, 8, 0.075f, false, new Color(0.8f, 0.59f, 0.28f), 5.2f, 1.2f, 0.17f));
        weapons.Add(new WeaponData("Пистолет", 12, 120, 27f, 4f, 65f, 1, 0.018f, false, new Color(0.75f, 0.78f, 0.84f), 2.1f, 0.45f, 0.08f));
        weapons.Add(new WeaponData("Ракетница", 1, 12, 85f, 0.8f, 65f, 1, 0f, true, new Color(0.95f, 0.3f, 0.12f), 3.8f, 0.25f, 0.2f));
        weapons.Add(new WeaponData("Снайперская винтовка", 5, 30, 100f, 0.9f, 180f, 1, 0.001f, false, new Color(0.55f, 0.8f, 0.55f), 4.5f, 0.2f, 0.16f));
        weapons.Add(new WeaponData("Портальное устройство", 2, 0, 0f, 1f, 85f, 1, 0f, false, new Color(0.12f, 0.65f, 1f), 0.3f, 0.05f, 0.01f));

        currentWeaponIndex = 0;
        audioSource = playerCamera.gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        shotClips = new AudioClip[6];
        shotClips[0] = CreateShotClip("Auto fire", 105f, 0.075f, 0.52f);
        shotClips[1] = CreateShotClip("Double barrel boom", 58f, 0.24f, 0.95f);
        shotClips[2] = CreateShotClip("Pistol shot", 170f, 0.085f, 0.68f);
        shotClips[3] = CreateShotClip("Rocket launch", 72f, 0.32f, 0.9f);
        shotClips[4] = CreateShotClip("Sniper crack", 125f, 0.2f, 0.9f);
        shotClips[5] = CreateShotClip("Portal pulse", 420f, 0.11f, 0.38f);

        CreateReticleTextures();
        CreateViewModel();
    }

    private void Update()
    {
        ArenaGameManager manager = ArenaGameManager.Instance;
        if (playerCamera == null || weapons.Count == 0 || manager == null || !manager.GameplayActive)
            return;

        if (Input.GetKeyDown(KeyCode.Alpha1)) SwitchWeapon(0);
        if (Input.GetKeyDown(KeyCode.Alpha2)) SwitchWeapon(1);
        if (Input.GetKeyDown(KeyCode.Alpha3)) SwitchWeapon(2);
        if (Input.GetKeyDown(KeyCode.Alpha4)) SwitchWeapon(3);
        if (Input.GetKeyDown(KeyCode.Alpha5)) SwitchWeapon(4);
        if (Input.GetKeyDown(KeyCode.Alpha6)) SwitchWeapon(5);
        if (Input.GetKeyDown(KeyCode.R)) Reload();
        if (Input.GetKeyDown(KeyCode.G) && !isReloading) ThrowGrenade();

        if (currentWeaponIndex == 5)
        {
            if (Input.GetMouseButtonDown(0) && portalGun != null)
            {
                portalGun.PlacePortal(0);
                PlayShotSound(5);
            }
            if (Input.GetMouseButtonDown(1) && portalGun != null)
            {
                portalGun.PlacePortal(1);
                PlayShotSound(5);
            }
        }

        isAiming = !isReloading && currentWeaponIndex == 0 && Input.GetMouseButton(1);
        isScoped = !isReloading && currentWeaponIndex == 4 && Input.GetMouseButton(1);
        isRocketAiming = !isReloading && currentWeaponIndex == 3 && Input.GetMouseButton(1);

        if (!isReloading && currentWeaponIndex == 1 && Input.GetMouseButtonDown(1))
            TryFire(true);
        if (!isReloading && currentWeaponIndex == 2 && Input.GetMouseButtonDown(1))
            StartPistolBurst();

        UpdateBurst();

        if (!isReloading && currentWeaponIndex != 5 && Input.GetMouseButton(0) && Cursor.lockState == CursorLockMode.Locked && burstShotsRemaining <= 0)
            TryFire(false);

        float desiredFov = 92f;
        if (isAiming) desiredFov = 84f;
        if (isRocketAiming) desiredFov = 76f;
        if (isScoped) desiredFov = 34f;
        playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, desiredFov, Time.deltaTime * 12f);

        if (muzzleFlash != null && Time.time >= muzzleFlashEndTime)
        {
            muzzleFlash.SetActive(false);
            if (muzzleLight != null)
                muzzleLight.enabled = false;
        }

        UpdateViewModel();
    }

    private void LateUpdate()
    {
        recoilOffset = Vector3.Lerp(recoilOffset, Vector3.zero, Time.deltaTime * 10f);
        recoilRotation = Vector3.Lerp(recoilRotation, Vector3.zero, Time.deltaTime * 11f);
    }

    private void UpdateViewModel()
    {
        if (viewModelRoot == null)
            return;

        if (isScoped)
        {
            if (viewModelRoot.gameObject.activeSelf)
                viewModelRoot.gameObject.SetActive(false);
            return;
        }

        if (!viewModelRoot.gameObject.activeSelf)
            viewModelRoot.gameObject.SetActive(true);

        Vector3 targetPosition = viewModelHome;
        Quaternion targetRotation = Quaternion.identity;

        // Keep the receiver and hand rig low-right in the view while aiming.
        // Moving the whole rifle onto the optical axis makes the receiver and
        // oversized iron sight block the centre of the screen. The reticle is
        // drawn as a tiny screen-space point instead.
        if (isAiming)
        {
            targetPosition = new Vector3(0.56f, -0.43f, 0.82f);
        }
        else if (isRocketAiming)
        {
            targetPosition = new Vector3(0.53f, -0.42f, 0.80f);
        }

        float reloadWave = 0f;
        if (isReloading)
        {
            if (hideLeftHandOutsideReload && leftHandRoot != null && !leftHandRoot.gameObject.activeSelf)
                leftHandRoot.gameObject.SetActive(true);
            float p = Mathf.Clamp01((Time.time - reloadStartedAt) / Mathf.Max(0.01f, reloadDuration));
            reloadWave = Mathf.Sin(p * Mathf.PI);
            targetPosition += new Vector3(0f, -0.15f * reloadWave, -0.10f * reloadWave);

            // A distinct handling motion per weapon family: break the shotgun,
            // dip the launcher, and pull the bolt/slide on the rifles and pistol.
            float tilt = currentWeaponIndex == 1 ? 43f :
                (currentWeaponIndex == 3 ? 24f : (currentWeaponIndex == 4 ? 29f :
                (currentWeaponIndex == 5 ? 16f : 18f)));
            float roll = currentWeaponIndex == 1 ? -17f : (currentWeaponIndex == 2 ? 9f : -8f);
            targetRotation *= Quaternion.Euler(tilt * reloadWave, 0f, roll * reloadWave);

            // Left hand reaches to the magazine / shell port, inserts the visible
            // round or energy cell, then returns to the support grip.
            float returnGrip = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((p - 0.68f) / 0.32f));
            Vector3 reloadHandPosition = leftHandHome + new Vector3(0.10f, -0.10f, -0.19f);
            if (leftHandRoot != null)
                leftHandRoot.localPosition = Vector3.Lerp(reloadHandPosition, leftHandHome, returnGrip);
            if (rightHandRoot != null)
                rightHandRoot.localPosition = rightHandHome + new Vector3(0.025f, -0.025f, -0.06f) * reloadWave;

            if (reloadAmmoVisual != null)
            {
                bool showAmmo = p > 0.18f && p < 0.88f;
                if (reloadAmmoVisual.activeSelf != showAmmo)
                    reloadAmmoVisual.SetActive(showAmmo);
                float insert = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((p - 0.42f) / 0.30f));
                reloadAmmoVisual.transform.localPosition = Vector3.Lerp(
                    new Vector3(0f, 0.02f, 0.18f), new Vector3(0f, -0.09f, 0.045f), insert);
                reloadAmmoVisual.transform.localRotation = Quaternion.Euler(90f * insert, 0f, 0f);
            }
        }
        else
        {
            if (leftHandRoot != null) leftHandRoot.localPosition = Vector3.Lerp(leftHandRoot.localPosition, leftHandHome, Time.deltaTime * 12f);
            if (rightHandRoot != null) rightHandRoot.localPosition = Vector3.Lerp(rightHandRoot.localPosition, rightHandHome, Time.deltaTime * 12f);
            if (reloadAmmoVisual != null && reloadAmmoVisual.activeSelf)
                reloadAmmoVisual.SetActive(false);
            if (hideLeftHandOutsideReload && leftHandRoot != null && leftHandRoot.gameObject.activeSelf)
                leftHandRoot.gameObject.SetActive(false);
        }

        viewModelRoot.localPosition = Vector3.Lerp(viewModelRoot.localPosition, targetPosition + recoilOffset, Time.deltaTime * 14f);
        viewModelRoot.localRotation = Quaternion.Slerp(viewModelRoot.localRotation,
            targetRotation * Quaternion.Euler(recoilRotation), Time.deltaTime * 14f);
    }

    private void SwitchWeapon(int index)
    {
        if (index < 0 || index >= weapons.Count || index == currentWeaponIndex)
            return;
        CancelAltModes();
        if (reloadCoroutine != null) StopCoroutine(reloadCoroutine);
        isReloading = false;
        reloadCoroutine = null;
        currentWeaponIndex = index;
        CreateViewModel();
    }

    public void CancelAltModes()
    {
        isAiming = false;
        isScoped = false;
        isRocketAiming = false;
        burstShotsRemaining = 0;
        if (playerCamera != null)
            playerCamera.fieldOfView = 92f;
        if (viewModelRoot != null)
            viewModelRoot.gameObject.SetActive(true);
        if (muzzleFlash != null)
            muzzleFlash.SetActive(false);
        if (muzzleLight != null)
            muzzleLight.enabled = false;
    }

    private void StartPistolBurst()
    {
        WeaponData weapon = weapons[currentWeaponIndex];
        if (Time.time < weapon.NextShotTime || weapon.Clip <= 0)
            return;
        burstShotsRemaining = Mathf.Min(3, weapon.Clip);
        nextBurstShotTime = Time.time;
    }

    private void UpdateBurst()
    {
        if (burstShotsRemaining <= 0 || currentWeaponIndex != 2 || Time.time < nextBurstShotTime)
            return;
        FireOneRound(false);
        burstShotsRemaining--;
        nextBurstShotTime = Time.time + 0.105f;
    }

    private void TryFire(bool doubleBarrel)
    {
        if (isReloading) return;
        WeaponData weapon = weapons[currentWeaponIndex];
        if (Time.time < weapon.NextShotTime)
            return;

        int ammoCost = doubleBarrel && currentWeaponIndex == 1 ? 2 : 1;
        if (weapon.Clip < ammoCost)
        {
            Reload();
            return;
        }

        if (weapon.IsRocket)
        {
            weapon.NextShotTime = Time.time + 1f / weapon.FireRate;
            weapon.Clip--;
            FireRocket(weapon);
            ApplyRecoil(weapon);
            return;
        }

        FireOneRound(doubleBarrel);
    }

    private void FireOneRound(bool doubleBarrel)
    {
        WeaponData weapon = weapons[currentWeaponIndex];
        int ammoCost = doubleBarrel && currentWeaponIndex == 1 ? 2 : 1;
        if (weapon.Clip < ammoCost)
            return;

        weapon.NextShotTime = Time.time + 1f / weapon.FireRate;
        weapon.Clip -= ammoCost;
        int pellets = weapon.Pellets;
        if (doubleBarrel)
            pellets *= 2;

        float currentSpread = weapon.Spread;
        if (isAiming)
            currentSpread *= 0.28f;
        if (currentWeaponIndex == 2 && burstShotsRemaining > 0)
            currentSpread *= 1.4f;

        for (int i = 0; i < pellets; i++)
        {
            Vector3 direction = playerCamera.transform.forward;
            direction += playerCamera.transform.right * Random.Range(-currentSpread, currentSpread);
            direction += playerCamera.transform.up * Random.Range(-currentSpread, currentSpread);
            direction.Normalize();

            // Query trigger hit zones as well as the root CharacterController.
            // We deliberately choose the nearest EnemyHitbox so body-part multipliers
            // are not hidden by the enemy's broad movement capsule.
            RaycastHit[] hits = Physics.RaycastAll(playerCamera.transform.position, direction,
                weapon.Range, 1 << 9, QueryTriggerInteraction.Collide);
            if (hits != null && hits.Length > 0)
            {
                System.Array.Sort(hits, delegate(RaycastHit a, RaycastHit b) { return a.distance.CompareTo(b.distance); });
                EnemyHitbox selectedHitbox = null;
                EnemyAI selectedEnemy = null;
                for (int h = 0; h < hits.Length; h++)
                {
                    EnemyHitbox hitbox = hits[h].collider.GetComponent<EnemyHitbox>();
                    EnemyAI candidate = hitbox != null ? hitbox.Owner : hits[h].collider.GetComponent<EnemyAI>();
                    if (candidate == null) candidate = hits[h].collider.GetComponentInParent<EnemyAI>();
                    if (candidate == null) continue;

                    // The first enemy collider blocks targets behind it. If that first
                    // collider is the broad movement capsule, keep looking only for a
                    // detailed hitbox belonging to that same enemy.
                    if (selectedEnemy == null) selectedEnemy = candidate;
                    if (candidate == selectedEnemy && hitbox != null)
                    {
                        selectedHitbox = hitbox;
                        break;
                    }
                }

                if (selectedEnemy != null)
                {
                    float multiplier = selectedHitbox != null ? selectedHitbox.DamageMultiplier : 1f;
                    bool headshot = selectedHitbox != null && selectedHitbox.IsHeadshot;
                    bool killed;
                    bool accepted = selectedEnemy.TakeDamage(weapon.Damage * multiplier, out killed);
                    if (accepted) ShowHitMarker(headshot, killed);
                }
            }
        }

        PlayShotSound(currentWeaponIndex);
        ShowMuzzleFlash();
        ApplyRecoil(weapon, doubleBarrel ? 1.6f : 1f);
    }

    public void ShowHitMarker(bool headshot, bool killed)
    {
        // Headshots keep their signature yellow even when they are lethal.
        hitMarkerColor = headshot ? new Color(1f, 0.82f, 0.12f, 1f) :
            (killed ? new Color(1f, 0.18f, 0.16f, 1f) : Color.white);
        hitMarkerStartTime = Time.unscaledTime;
        hitMarkerEndTime = hitMarkerStartTime + 0.24f;
        hitMarkerVisible = true;
    }

    private void ApplyRecoil(WeaponData weapon, float multiplier = 1f)
    {
        recoilOffset += new Vector3(0f, -weapon.RecoilPosition * 0.5f * multiplier, -weapon.RecoilPosition * multiplier);
        recoilRotation += new Vector3(-weapon.RecoilPitch * 1.3f * multiplier,
            Random.Range(-weapon.RecoilYaw, weapon.RecoilYaw) * multiplier,
            Random.Range(-weapon.RecoilYaw * 0.7f, weapon.RecoilYaw * 0.7f) * multiplier);
        if (player != null)
            player.AddWeaponRecoil(weapon.RecoilPitch * multiplier, Random.Range(-weapon.RecoilYaw, weapon.RecoilYaw) * multiplier);
    }

    private void FireRocket(WeaponData weapon)
    {
        Vector3 spawnPosition = playerCamera.transform.position + playerCamera.transform.forward * 0.85f;
        GameObject rocket = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        rocket.name = "Player Rocket";
        rocket.transform.position = spawnPosition;
        rocket.transform.localScale = Vector3.one * 0.32f;
        Renderer renderer = rocket.GetComponent<Renderer>();
        renderer.material.color = new Color(1f, 0.3f, 0.08f);
        GameObject rocketModel = ModelLibrary.Spawn("Models/Projectiles/Rocket", rocket.transform, Vector3.zero, Quaternion.identity, Vector3.one * 0.32f);
        if (rocketModel != null) renderer.enabled = false;
        TrailRenderer rocketTrail = rocket.AddComponent<TrailRenderer>();
        rocketTrail.time = 0.28f;
        rocketTrail.startWidth = 0.15f;
        rocketTrail.endWidth = 0.015f;
        Shader rocketTrailShader = Shader.Find("Sprites/Default");
        if (rocketTrailShader != null) rocketTrail.material = new Material(rocketTrailShader);
        rocketTrail.startColor = new Color(1f, 0.45f, 0.08f, 0.9f);
        rocketTrail.endColor = new Color(1f, 0.08f, 0.01f, 0f);
        Collider rocketCollider = rocket.GetComponent<Collider>();
        CharacterController playerCollider = GetComponent<CharacterController>();
        if (rocketCollider != null && playerCollider != null)
            Physics.IgnoreCollision(rocketCollider, playerCollider, true);

        Rigidbody body = rocket.AddComponent<Rigidbody>();
        body.useGravity = false;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.linearVelocity = playerCamera.transform.forward * 32f;

        RocketProjectile projectile = rocket.AddComponent<RocketProjectile>();
        projectile.Initialize(weapon.Damage, 5.2f, 4f, player, this);
        if (ArenaBootstrap.Instance != null && ArenaBootstrap.Instance.ProjectileRoot != null)
            rocket.transform.SetParent(ArenaBootstrap.Instance.ProjectileRoot);
        PlayShotSound(3);
        ShowMuzzleFlash();
    }

    private void ThrowGrenade()
    {
        if (grenades <= 0 || isReloading)
            return;

        grenades--;
        Vector3 spawnPosition = playerCamera.transform.position
            + playerCamera.transform.forward * 0.58f
            + playerCamera.transform.right * 0.18f
            - playerCamera.transform.up * 0.14f;

        GameObject grenade = new GameObject("Player Grenade - visible trajectory");
        grenade.transform.position = spawnPosition;
        grenade.transform.rotation = Quaternion.LookRotation(playerCamera.transform.forward, Vector3.up);

        // Prefer the downloaded CC0 grenade model; retain a detailed local fallback
        // so the thrown object is still visible when first-run downloads are offline.
        GameObject grenadeModel = ModelLibrary.Spawn("Models/Props/Grenade", grenade.transform,
            Vector3.zero, Quaternion.identity, Vector3.one * 0.20f);
        SphereCollider grenadeCollider = grenade.AddComponent<SphereCollider>();
        grenadeCollider.radius = grenadeModel != null ? 0.15f : 0.12f;
        if (grenadeModel == null)
        {
            GameObject shell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shell.name = "Grenade Fallback Shell";
            shell.transform.SetParent(grenade.transform, false);
            shell.transform.localScale = Vector3.one * 0.23f;
            Renderer shellRenderer = shell.GetComponent<Renderer>();
            Material shellMaterial = CreateRuntimeMaterial(new Color(0.16f, 0.29f, 0.12f), 0.18f);
            if (shellRenderer != null && shellMaterial != null) shellRenderer.sharedMaterial = shellMaterial;
            Collider shellCollider = shell.GetComponent<Collider>();
            if (shellCollider != null) Destroy(shellCollider);
            CreateGrenadeDetails(grenade.transform);
        }

        CharacterController playerCollider = GetComponent<CharacterController>();
        if (grenadeCollider != null && playerCollider != null)
            Physics.IgnoreCollision(grenadeCollider, playerCollider, true);

        Rigidbody body = grenade.AddComponent<Rigidbody>();
        body.mass = 0.7f;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.linearVelocity = playerCamera.transform.forward * 12.5f + Vector3.up * 4.8f;
        body.angularVelocity = new Vector3(5.5f, 8.5f, 3.5f);

        TrailRenderer trail = grenade.AddComponent<TrailRenderer>();
        trail.time = 0.75f;
        trail.minVertexDistance = 0.025f;
        trail.startWidth = 0.065f;
        trail.endWidth = 0.008f;
        Shader trailShader = Shader.Find("Sprites/Default");
        if (trailShader != null) trail.material = new Material(trailShader);
        trail.startColor = new Color(0.58f, 1f, 0.25f, 0.9f);
        trail.endColor = new Color(0.3f, 0.75f, 0.18f, 0f);

        RocketProjectile projectile = grenade.AddComponent<RocketProjectile>();
        projectile.Initialize(100f, 5f, 2.6f, player, this);
        projectile.SetGrenadeMode();
        if (ArenaBootstrap.Instance != null && ArenaBootstrap.Instance.ProjectileRoot != null)
            grenade.transform.SetParent(ArenaBootstrap.Instance.ProjectileRoot);
    }

    private void CreateGrenadeDetails(Transform root)
    {
        Color darkMetal = new Color(0.075f, 0.09f, 0.075f);
        Color metal = new Color(0.48f, 0.52f, 0.43f);
        CreateChildPrimitive(root, "Grenade Top Cap", PrimitiveType.Cylinder,
            new Vector3(0f, 0.36f, 0f), new Vector3(0.34f, 0.18f, 0.34f), metal, Quaternion.identity);
        CreateChildPrimitive(root, "Grenade Bottom Cap", PrimitiveType.Cylinder,
            new Vector3(0f, -0.34f, 0f), new Vector3(0.30f, 0.12f, 0.30f), darkMetal, Quaternion.identity);
        CreateChildPrimitive(root, "Safety Lever", PrimitiveType.Cube,
            new Vector3(0f, 0.39f, -0.12f), new Vector3(0.12f, 0.08f, 0.5f), metal, Quaternion.Euler(0f, 0f, -12f));
        CreateChildPrimitive(root, "Safety Pin", PrimitiveType.Cylinder,
            new Vector3(0.19f, 0.37f, -0.12f), new Vector3(0.035f, 0.14f, 0.035f), metal, Quaternion.Euler(0f, 0f, 90f));
        CreateGrenadeSafetyRing(root, new Vector3(0.22f, 0.40f, -0.12f), 0.07f, metal);
    }

    private void CreateGrenadeSafetyRing(Transform root, Vector3 center, float radius, Color color)
    {
        // Build a lightweight octagonal pull ring from Unity primitives (there is
        // no built-in PrimitiveType.Torus in Unity).
        const int segments = 8;
        for (int i = 0; i < segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            Vector3 offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;
            Quaternion rotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg + 90f);
            CreateChildPrimitive(root, "Safety Ring Segment " + i, PrimitiveType.Cube,
                center + offset, new Vector3(radius * 0.72f, 0.018f, 0.018f), color, rotation);
        }
    }

    private GameObject CreateChildPrimitive(Transform parent, string objectName, PrimitiveType type,
        Vector3 localPosition, Vector3 localScale, Color color, Quaternion localRotation)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = objectName;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;
        part.transform.localRotation = localRotation;
        part.GetComponent<Renderer>().material = CreateRuntimeMaterial(color, 0.22f);
        Collider collider = part.GetComponent<Collider>();
        if (collider != null) Destroy(collider);
        return part;
    }

    private Material CreateRuntimeMaterial(Color color, float metallic)
    {
        Shader shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) return null;
        Material material = new Material(shader);
        if (material.HasProperty("_Color")) material.color = color;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.32f);
        return material;
    }

    private void Reload()
    {
        if (isReloading || weapons.Count == 0)
            return;

        WeaponData weapon = weapons[currentWeaponIndex];
        int needed = weapon.ClipSize - weapon.Clip;
        int amount = Mathf.Min(needed, weapon.Reserve);
        bool portalAnimationOnly = currentWeaponIndex == 5;
        if (amount <= 0 && !portalAnimationOnly)
            return;

        reloadWeaponIndex = currentWeaponIndex;
        reloadAmmoAmount = amount;
        reloadDuration = currentWeaponIndex == 1 ? 1.95f :
            (currentWeaponIndex == 2 ? 1.05f :
            (currentWeaponIndex == 3 ? 1.75f :
            (currentWeaponIndex == 4 ? 1.85f : (currentWeaponIndex == 5 ? 0.75f : 1.45f))));
        reloadStartedAt = Time.time;
        isReloading = true;
        burstShotsRemaining = 0;
        reloadCoroutine = StartCoroutine(ReloadRoutine());
    }

    private IEnumerator ReloadRoutine()
    {
        float elapsed = 0f;
        while (elapsed < reloadDuration)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        if (reloadWeaponIndex >= 0 && reloadWeaponIndex < weapons.Count && reloadAmmoAmount > 0)
        {
            WeaponData weapon = weapons[reloadWeaponIndex];
            int transfer = Mathf.Min(reloadAmmoAmount, weapon.Reserve);
            weapon.Clip = Mathf.Min(weapon.ClipSize, weapon.Clip + transfer);
            weapon.Reserve -= transfer;
        }

        isReloading = false;
        reloadWeaponIndex = -1;
        reloadAmmoAmount = 0;
        reloadCoroutine = null;
    }

    public void AddAmmoPercent(float percent)
    {
        for (int i = 0; i < weapons.Count; i++)
        {
            WeaponData weapon = weapons[i];
            int amount = Mathf.CeilToInt(weapon.MaxReserve * percent);
            weapon.Reserve = Mathf.Min(weapon.MaxReserve, weapon.Reserve + amount);
        }
    }

    public void AddGrenadesPercent(float percent)
    {
        int amount = Mathf.CeilToInt(MaxGrenades * percent);
        grenades = Mathf.Min(MaxGrenades, grenades + amount);
    }

    public void ResetWeapons()
    {
        if (reloadCoroutine != null) StopCoroutine(reloadCoroutine);
        reloadCoroutine = null;
        isReloading = false;
        reloadWeaponIndex = -1;
        reloadAmmoAmount = 0;
        for (int i = 0; i < weapons.Count; i++)
        {
            weapons[i].Clip = weapons[i].ClipSize;
            weapons[i].Reserve = weapons[i].MaxReserve;
            weapons[i].NextShotTime = 0f;
        }
        grenades = 3;
        currentWeaponIndex = 0;
        CancelAltModes();
        recoilOffset = Vector3.zero;
        recoilRotation = Vector3.zero;
        CreateViewModel();
    }

    private void CreateViewModel()
    {
        if (viewModelRoot != null)
            Destroy(viewModelRoot.gameObject);

        WeaponData weapon = weapons[currentWeaponIndex];
        GameObject root = new GameObject("First Person Weapon Model - " + weapon.Name);
        root.transform.SetParent(playerCamera.transform, false);
        root.transform.localPosition = viewModelHome;
        root.transform.localRotation = Quaternion.identity;
        viewModelRoot = root.transform;
        SetLayerRecursively(viewModelRoot, 8);
        hasSightPoint = false;
        sightLocalPoint = new Vector3(0f, 0.13f, 0.37f);
        leftHandRoot = null;
        rightHandRoot = null;
        reloadAmmoVisual = null;

        string[] modelPaths = new string[]
        {
            "Models/Weapons/AssaultRifle", "Models/Weapons/DoubleBarrel",
            "Models/Weapons/Pistol", "Models/Weapons/RocketLauncher",
            "Models/Weapons/Sniper", "Models/Weapons/PortalDevice"
        };
        GameObject importedPrefab = Resources.Load<GameObject>(modelPaths[currentWeaponIndex]);
        float barrelLength = 0.72f;
        importedMuzzlePosition = Vector3.zero;
        hasImportedMuzzlePosition = false;
        if (importedPrefab != null)
        {
            GameObject model = Instantiate(importedPrefab, viewModelRoot, false);
            model.name = weapon.Name + " (CC0 model)";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            Collider[] modelColliders = model.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < modelColliders.Length; i++) Destroy(modelColliders[i]);

            float desiredLength = currentWeaponIndex == 4 ? 0.86f :
                (currentWeaponIndex == 2 ? 0.48f : (currentWeaponIndex == 5 ? 0.52f :
                (currentWeaponIndex == 1 ? 0.66f : (currentWeaponIndex == 3 ? 0.64f : 0.67f))));
            hasImportedMuzzlePosition = TryOrientAndFitImportedWeapon(model, desiredLength, out importedMuzzlePosition, out sightLocalPoint);
            hasSightPoint = currentWeaponIndex == 0 && hasImportedMuzzlePosition;
            if (!hasImportedMuzzlePosition)
            {
                // Quaternius/Kenney weapon models normally point along their local -Z axis.
                // Keep a deterministic fallback for a model whose mesh has no readable vertices.
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                model.transform.localScale = Vector3.one * 0.34f;
                model.transform.localPosition = new Vector3(0.02f, -0.12f, 0.28f);
                barrelLength = 0.78f;
                if (currentWeaponIndex == 0)
                {
                    sightLocalPoint = new Vector3(0f, 0.16f, 0.38f);
                    hasSightPoint = true;
                }
            }
        }
        else
        {
        Color metal = new Color(0.12f, 0.15f, 0.19f);
        Color dark = new Color(0.035f, 0.045f, 0.055f);
        Color grip = new Color(0.16f, 0.11f, 0.075f);

        if (currentWeaponIndex == 0) // Assault rifle
        {
            CreatePart("Receiver", PrimitiveType.Cube, new Vector3(0f, 0f, 0f), new Vector3(0.21f, 0.16f, 0.43f), weapon.ViewColor);
            CreatePart("Rifle Barrel", PrimitiveType.Cube, new Vector3(0f, 0.015f, 0.42f), new Vector3(0.065f, 0.065f, 0.48f), metal);
            CreatePart("Stock", PrimitiveType.Cube, new Vector3(0f, -0.01f, -0.36f), new Vector3(0.16f, 0.13f, 0.35f), grip);
            CreatePart("Magazine", PrimitiveType.Cube, new Vector3(0f, -0.17f, 0.04f), new Vector3(0.12f, 0.28f, 0.16f), dark);
            CreatePart("Foregrip", PrimitiveType.Cube, new Vector3(0f, -0.14f, 0.31f), new Vector3(0.1f, 0.16f, 0.13f), dark);
            CreatePart("Low Profile Front Sight", PrimitiveType.Cube, new Vector3(0f, 0.105f, 0.37f), new Vector3(0.018f, 0.028f, 0.025f), metal);
            barrelLength = 0.68f;
            sightLocalPoint = new Vector3(0f, 0.13f, 0.37f);
            hasSightPoint = true;
        }
        else if (currentWeaponIndex == 1) // Double-barrel shotgun
        {
            CreatePart("Shotgun Receiver", PrimitiveType.Cube, new Vector3(0f, 0f, -0.04f), new Vector3(0.25f, 0.19f, 0.35f), weapon.ViewColor);
            CreatePart("Left Barrel", PrimitiveType.Cube, new Vector3(-0.075f, 0.035f, 0.39f), new Vector3(0.065f, 0.065f, 0.73f), metal);
            CreatePart("Right Barrel", PrimitiveType.Cube, new Vector3(0.075f, 0.035f, 0.39f), new Vector3(0.065f, 0.065f, 0.73f), metal);
            CreatePart("Wood Stock", PrimitiveType.Cube, new Vector3(0f, -0.015f, -0.34f), new Vector3(0.2f, 0.15f, 0.38f), grip);
            CreatePart("Fore-end", PrimitiveType.Cube, new Vector3(0f, -0.09f, 0.25f), new Vector3(0.23f, 0.12f, 0.24f), grip);
            CreatePart("Barrel Sight", PrimitiveType.Sphere, new Vector3(0f, 0.09f, 0.73f), new Vector3(0.045f, 0.045f, 0.045f), new Color(1f, 0.75f, 0.2f));
            barrelLength = 0.78f;
        }
        else if (currentWeaponIndex == 2) // Pistol
        {
            CreatePart("Pistol Slide", PrimitiveType.Cube, new Vector3(0f, 0.055f, 0.09f), new Vector3(0.16f, 0.13f, 0.38f), weapon.ViewColor);
            CreatePart("Pistol Barrel", PrimitiveType.Cube, new Vector3(0f, 0.035f, 0.31f), new Vector3(0.055f, 0.055f, 0.24f), metal);
            CreatePart("Pistol Frame", PrimitiveType.Cube, new Vector3(0f, -0.04f, 0.02f), new Vector3(0.17f, 0.1f, 0.28f), dark);
            CreatePart("Pistol Grip", PrimitiveType.Cube, new Vector3(0f, -0.18f, -0.055f), new Vector3(0.13f, 0.26f, 0.14f), grip);
            CreatePart("Pistol Sight", PrimitiveType.Cube, new Vector3(0f, 0.14f, 0.2f), new Vector3(0.035f, 0.04f, 0.04f), metal);
            barrelLength = 0.44f;
        }
        else if (currentWeaponIndex == 3) // Rocket launcher
        {
            CreatePart("Launcher Tube", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.2f), new Vector3(0.17f, 0.39f, 0.17f), weapon.ViewColor, Quaternion.Euler(90f, 0f, 0f));
            CreatePart("Rear Tube", PrimitiveType.Cylinder, new Vector3(0f, 0f, -0.27f), new Vector3(0.14f, 0.18f, 0.14f), metal, Quaternion.Euler(90f, 0f, 0f));
            CreatePart("Launcher Sight", PrimitiveType.Cube, new Vector3(0f, 0.2f, 0.05f), new Vector3(0.12f, 0.13f, 0.18f), dark);
            CreatePart("Launcher Handle", PrimitiveType.Cube, new Vector3(0f, -0.2f, -0.02f), new Vector3(0.13f, 0.2f, 0.14f), grip);
            CreatePart("Muzzle Ring", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.61f), new Vector3(0.19f, 0.045f, 0.19f), metal, Quaternion.Euler(90f, 0f, 0f));
            barrelLength = 0.68f;
        }
        else if (currentWeaponIndex == 4) // Sniper rifle
        {
            CreatePart("Sniper Receiver", PrimitiveType.Cube, new Vector3(0f, 0f, 0f), new Vector3(0.18f, 0.14f, 0.42f), weapon.ViewColor);
            CreatePart("Sniper Barrel", PrimitiveType.Cube, new Vector3(0f, 0.025f, 0.53f), new Vector3(0.055f, 0.055f, 0.82f), metal);
            CreatePart("Sniper Stock", PrimitiveType.Cube, new Vector3(0f, -0.015f, -0.34f), new Vector3(0.16f, 0.13f, 0.4f), grip);
            CreatePart("Scope Tube", PrimitiveType.Cylinder, new Vector3(0f, 0.16f, 0.02f), new Vector3(0.065f, 0.22f, 0.065f), dark, Quaternion.Euler(90f, 0f, 0f));
            CreatePart("Scope Front", PrimitiveType.Cylinder, new Vector3(0f, 0.16f, 0.2f), new Vector3(0.085f, 0.04f, 0.085f), weapon.ViewColor, Quaternion.Euler(90f, 0f, 0f));
            CreatePart("Bipod Left", PrimitiveType.Cube, new Vector3(-0.09f, -0.18f, 0.48f), new Vector3(0.025f, 0.2f, 0.035f), dark, Quaternion.Euler(0f, 0f, -15f));
            CreatePart("Bipod Right", PrimitiveType.Cube, new Vector3(0.09f, -0.18f, 0.48f), new Vector3(0.025f, 0.2f, 0.035f), dark, Quaternion.Euler(0f, 0f, 15f));
            barrelLength = 0.94f;
        }
        else // Portal device fallback
        {
            CreatePart("Portal Core", PrimitiveType.Sphere, new Vector3(0f, 0f, 0.1f), new Vector3(0.24f, 0.22f, 0.42f), weapon.ViewColor);
            CreatePart("Portal Barrel", PrimitiveType.Cylinder, new Vector3(0f, 0.02f, 0.42f), new Vector3(0.12f, 0.26f, 0.12f), new Color(0.1f, 0.16f, 0.22f), Quaternion.Euler(90f, 0f, 0f));
            CreatePart("Portal Ring", PrimitiveType.Sphere, new Vector3(0f, 0.02f, 0.55f), new Vector3(0.2f, 0.2f, 0.045f), weapon.ViewColor);
        }
        }

        CreateFirstPersonHands();
        CreateReloadAmmoVisual();

        muzzleFlash = new GameObject("Muzzle Flash Particle FX");
        muzzleFlash.transform.SetParent(viewModelRoot, false);
        muzzleFlash.transform.localPosition = hasImportedMuzzlePosition
            ? importedMuzzlePosition
            : new Vector3(0f, 0.035f, barrelLength + 0.06f);
        ParticleSystem flashParticles = muzzleFlash.AddComponent<ParticleSystem>();
        flashParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var flashMain = flashParticles.main;
        flashMain.playOnAwake = false;
        flashMain.loop = false;
        flashMain.startLifetime = 0.07f;
        flashMain.startSpeed = 2.4f;
        flashMain.startSize = 0.12f;
        flashMain.startColor = new Color(1f, 0.62f, 0.12f, 1f);
        flashMain.maxParticles = 12;
        var flashShape = flashParticles.shape;
        flashShape.shapeType = ParticleSystemShapeType.Cone;
        flashShape.angle = 12f;
        flashShape.radius = 0.035f;
        var flashRenderer = muzzleFlash.GetComponent<ParticleSystemRenderer>();
        Shader particleShader = Shader.Find("Particles/Standard Unlit");
        if (particleShader == null) particleShader = Shader.Find("Sprites/Default");
        if (particleShader != null)
        {
            flashRenderer.material = new Material(particleShader);
            flashRenderer.material.color = new Color(1f, 0.58f, 0.12f);
        }
        muzzleLight = muzzleFlash.AddComponent<Light>();
        muzzleLight.type = LightType.Point;
        muzzleLight.range = 4.5f;
        muzzleLight.intensity = 2.2f;
        muzzleLight.color = new Color(1f, 0.5f, 0.18f);
        muzzleLight.enabled = false;
        muzzleFlash.SetActive(false);
        SetLayerRecursively(viewModelRoot, 8);
    }

    private void CreateReloadAmmoVisual()
    {
        if (leftHandRoot == null)
            return;

        PrimitiveType shape = currentWeaponIndex == 1 || currentWeaponIndex == 3
            ? PrimitiveType.Cylinder
            : (currentWeaponIndex == 5 ? PrimitiveType.Sphere : PrimitiveType.Cube);
        reloadAmmoVisual = GameObject.CreatePrimitive(shape);
        reloadAmmoVisual.name = currentWeaponIndex == 1 ? "Reload Shell In Hand" :
            (currentWeaponIndex == 3 ? "Reload Rocket In Hand" :
            (currentWeaponIndex == 5 ? "Portal Energy Cell" : "Reload Magazine In Hand"));
        reloadAmmoVisual.transform.SetParent(leftHandRoot, false);
        reloadAmmoVisual.transform.localPosition = new Vector3(0f, 0.02f, 0.18f);
        reloadAmmoVisual.transform.localRotation = Quaternion.identity;
        reloadAmmoVisual.transform.localScale = currentWeaponIndex == 1
            ? new Vector3(0.055f, 0.11f, 0.055f)
            : (currentWeaponIndex == 3 ? new Vector3(0.09f, 0.18f, 0.09f)
            : (currentWeaponIndex == 5 ? Vector3.one * 0.09f : new Vector3(0.075f, 0.16f, 0.045f)));
        Color ammoColor = currentWeaponIndex == 1 ? new Color(0.75f, 0.18f, 0.08f) :
            (currentWeaponIndex == 3 ? new Color(0.92f, 0.38f, 0.08f) :
            (currentWeaponIndex == 5 ? new Color(0.12f, 0.68f, 1f) : new Color(0.18f, 0.24f, 0.30f)));
        Material ammoMaterial = CreateRuntimeMaterial(ammoColor, 0.22f);
        Renderer renderer = reloadAmmoVisual.GetComponent<Renderer>();
        if (renderer != null && ammoMaterial != null)
            renderer.sharedMaterial = ammoMaterial;
        Collider collider = reloadAmmoVisual.GetComponent<Collider>();
        if (collider != null) Destroy(collider);
        reloadAmmoVisual.SetActive(false);
    }

    private bool TryOrientAndFitImportedWeapon(GameObject model, float desiredLength, out Vector3 muzzlePosition, out Vector3 sightPosition)
    {
        muzzlePosition = Vector3.zero;
        sightPosition = new Vector3(0f, 0.13f, 0.37f);
        List<Vector3> vertices = new List<Vector3>(4096);
        if (!CollectModelVertices(model, vertices) || vertices.Count < 20)
            return false;

        Vector3 min = vertices[0];
        Vector3 max = vertices[0];
        for (int i = 1; i < vertices.Count; i++)
        {
            min = Vector3.Min(min, vertices[i]);
            max = Vector3.Max(max, vertices[i]);
        }

        Vector3 size = max - min;
        int axis = size.x >= size.y && size.x >= size.z ? 0 : (size.y >= size.z ? 1 : 2);
        float length = GetAxis(size, axis);
        if (length < 0.025f)
            return false;

        int otherA = axis == 0 ? 1 : 0;
        int otherB = axis == 2 ? 1 : 2;
        if (axis == 1) otherB = 2;

        float minCut = GetAxis(min, axis) + length * 0.12f;
        float maxCut = GetAxis(max, axis) - length * 0.12f;
        float minA = float.PositiveInfinity, minB = float.PositiveInfinity;
        float maxA = float.NegativeInfinity, maxB = float.NegativeInfinity;
        float farMinA = float.PositiveInfinity, farMinB = float.PositiveInfinity;
        float farMaxA = float.NegativeInfinity, farMaxB = float.NegativeInfinity;
        for (int i = 0; i < vertices.Count; i++)
        {
            Vector3 v = vertices[i];
            float coordinate = GetAxis(v, axis);
            float a = GetAxis(v, otherA);
            float b = GetAxis(v, otherB);
            if (coordinate <= minCut)
            {
                minA = Mathf.Min(minA, a); minB = Mathf.Min(minB, b);
                maxA = Mathf.Max(maxA, a); maxB = Mathf.Max(maxB, b);
            }
            if (coordinate >= maxCut)
            {
                farMinA = Mathf.Min(farMinA, a); farMinB = Mathf.Min(farMinB, b);
                farMaxA = Mathf.Max(farMaxA, a); farMaxB = Mathf.Max(farMaxB, b);
            }
        }

        float minArea = (maxA - minA) * (maxB - minB);
        float maxArea = (farMaxA - farMinA) * (farMaxB - farMinB);
        if (float.IsInfinity(minArea) || float.IsInfinity(maxArea) || minArea <= 0f || maxArea <= 0f)
            return false;

        // The narrow end is treated as the muzzle and must point away from the camera.
        Vector3 axisDirection = axis == 0 ? Vector3.right : (axis == 1 ? Vector3.up : Vector3.forward);
        Vector3 muzzleDirection = minArea < maxArea ? -axisDirection : axisDirection;
        model.transform.localRotation = Quaternion.FromToRotation(muzzleDirection, Vector3.forward);

        float scaleFactor = Mathf.Clamp(desiredLength / length, 0.02f, 8f);
        model.transform.localScale = Vector3.one * scaleFactor;
        if (!CollectModelVertices(model, vertices))
            return false;

        min = vertices[0]; max = vertices[0];
        for (int i = 1; i < vertices.Count; i++)
        {
            min = Vector3.Min(min, vertices[i]);
            max = Vector3.Max(max, vertices[i]);
        }
        Vector3 boundsCenter = (min + max) * 0.5f;
        Vector3 desiredCenter = new Vector3(0.015f, -0.13f, 0.27f);
        model.transform.localPosition += desiredCenter - boundsCenter;

        if (!CollectModelVertices(model, vertices))
            return false;
        min = vertices[0]; max = vertices[0];
        for (int i = 1; i < vertices.Count; i++)
        {
            min = Vector3.Min(min, vertices[i]);
            max = Vector3.Max(max, vertices[i]);
        }
        boundsCenter = (min + max) * 0.5f;
        muzzlePosition = new Vector3(boundsCenter.x, boundsCenter.y, max.z + 0.035f);

        // Find the highest central part of the top rail in the front section of
        // the rifle. The previous whole-bounds 72% height estimate could land on
        // the handguard and put the front post visibly below the screen centre.
        float sightFrontMin = Mathf.Lerp(min.z, max.z, 0.66f);
        float sightFrontMax = Mathf.Lerp(min.z, max.z, 0.92f);
        float centralHalfWidth = Mathf.Max(0.025f, (max.x - min.x) * 0.22f);
        float sightTop = float.NegativeInfinity;
        float sightX = boundsCenter.x;
        float sightZ = Mathf.Lerp(min.z, max.z, 0.82f);
        for (int i = 0; i < vertices.Count; i++)
        {
            Vector3 v = vertices[i];
            if (v.z < sightFrontMin || v.z > sightFrontMax || Mathf.Abs(v.x - boundsCenter.x) > centralHalfWidth)
                continue;
            if (v.y > sightTop)
            {
                sightTop = v.y;
                sightX = v.x;
                sightZ = v.z;
            }
        }
        if (float.IsNegativeInfinity(sightTop))
        {
            sightTop = Mathf.Lerp(min.y, max.y, 0.86f);
            sightZ = Mathf.Lerp(min.z, max.z, 0.82f);
        }
        sightPosition = new Vector3(sightX, sightTop - (max.y - min.y) * 0.018f, sightZ);
        return true;
    }

    private bool CollectModelVertices(GameObject model, List<Vector3> vertices)
    {
        vertices.Clear();
        MeshFilter[] filters = model.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < filters.Length; i++)
        {
            Mesh mesh = filters[i].sharedMesh;
            if (mesh == null) continue;
            Vector3[] source = mesh.vertices;
            for (int v = 0; v < source.Length; v++)
                vertices.Add(viewModelRoot.InverseTransformPoint(filters[i].transform.TransformPoint(source[v])));
        }

        SkinnedMeshRenderer[] skinned = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < skinned.Length; i++)
        {
            Mesh mesh = skinned[i].sharedMesh;
            if (mesh == null) continue;
            Vector3[] source = mesh.vertices;
            for (int v = 0; v < source.Length; v++)
                vertices.Add(viewModelRoot.InverseTransformPoint(skinned[i].transform.TransformPoint(source[v])));
        }
        return vertices.Count > 0;
    }

    private float GetAxis(Vector3 value, int axis)
    {
        return axis == 0 ? value.x : (axis == 1 ? value.y : value.z);
    }

    private void SetLayerRecursively(Transform root, int layer)
    {
        if (root == null) return;
        root.gameObject.layer = layer;
        for (int i = 0; i < root.childCount; i++)
            SetLayerRecursively(root.GetChild(i), layer);
    }

    private void CreatePart(string partName, PrimitiveType type, Vector3 localPosition, Vector3 localScale, Color color, Quaternion? localRotation = null)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = partName;
        part.transform.SetParent(viewModelRoot, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;
        if (localRotation.HasValue)
            part.transform.localRotation = localRotation.Value;
        part.GetComponent<Renderer>().material.color = color;
        Collider collider = part.GetComponent<Collider>();
        if (collider != null)
            Destroy(collider);
    }

    private void ShowMuzzleFlash()
    {
        if (muzzleFlash == null || viewModelRoot == null)
            return;
        muzzleFlash.SetActive(true);
        muzzleFlash.transform.localRotation = Quaternion.Euler(Random.Range(-12f, 12f), Random.Range(-12f, 12f), Random.Range(0f, 360f));
        ParticleSystem particles = muzzleFlash.GetComponent<ParticleSystem>();
        if (particles != null)
        {
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            particles.Play(false);
            particles.Emit(Random.Range(5, 10));
        }
        if (muzzleLight != null)
        {
            muzzleLight.enabled = true;
            muzzleLight.intensity = Random.Range(1.5f, 2.8f);
        }
        muzzleFlashEndTime = Time.time + 0.055f;
    }

    private void PlayShotSound(int index)
    {
        if (audioSource == null || shotClips == null || index < 0 || index >= shotClips.Length)
            return;
        float volume = GameSettings.EffectsVolume;
        audioSource.PlayOneShot(shotClips[index], volume);
    }

    private AudioClip CreateShotClip(string clipName, float frequency, float duration, float loudness)
    {
        int sampleRate = 22050;
        int sampleCount = Mathf.CeilToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float envelope = Mathf.Pow(1f - (i / (float)sampleCount), 2.3f);
            float noise = Random.Range(-1f, 1f) * 0.42f;
            float tone = Mathf.Sin(2f * Mathf.PI * frequency * t) * 0.58f;
            samples[i] = (noise + tone) * envelope * loudness;
        }
        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void CreateReticleTextures()
    {
        whiteTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        whiteTexture.SetPixel(0, 0, Color.white);
        whiteTexture.Apply();

        int size = 512;
        scopeMaskTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        scopeMaskTexture.wrapMode = TextureWrapMode.Clamp;
        scopeMaskTexture.filterMode = FilterMode.Bilinear;
        float radius = 0.39f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size - 0.5f;
                float ny = (y + 0.5f) / size - 0.5f;
                float minScreenSide = Mathf.Max(1f, Mathf.Min(Screen.width, Screen.height));
                float screenX = nx * Screen.width / minScreenSide;
                float screenY = ny * Screen.height / minScreenSide;
                float distance = Mathf.Sqrt(screenX * screenX + screenY * screenY);
                float alpha = distance < radius ? 0f : 0.95f;
                if (distance > radius - 0.006f && distance < radius + 0.006f)
                    alpha = 1f;
                scopeMaskTexture.SetPixel(x, y, new Color(0f, 0f, 0f, alpha));
            }
        }
        scopeMaskTexture.Apply();
    }

    private void OnGUI()
    {
        ArenaGameManager manager = ArenaGameManager.Instance;
        if (manager == null || !manager.GameplayActive || Cursor.lockState != CursorLockMode.Locked)
            return;

        if (isScoped)
            DrawScope();
        else if (isAiming)
            DrawIronSightGuide();
        else
            DrawHipCrosshair();

        DrawHitMarker();
    }

    private void DrawHitMarker()
    {
        if (!hitMarkerVisible) return;
        float now = Time.unscaledTime;
        float duration = Mathf.Max(0.01f, hitMarkerEndTime - hitMarkerStartTime);
        float remaining = hitMarkerEndTime - now;
        if (remaining <= 0f)
        {
            hitMarkerVisible = false;
            return;
        }

        float fade = Mathf.Clamp01(remaining / duration);
        float grow = Mathf.Lerp(1.35f, 1f, 1f - fade);
        float cx = Screen.width * 0.5f;
        float cy = Screen.height * 0.5f;
        float gap = 7f * grow;
        float length = 7f * grow;
        Color shadow = new Color(0f, 0f, 0f, 0.85f * fade);
        Color color = hitMarkerColor;
        color.a = fade;
        // Four diagonal strokes in a compact COD-style hit marker.
        DrawLine(cx - gap - length, cy - gap - length, 2f, 8f, shadow);
        DrawLine(cx - gap - length, cy - gap - length, 8f, 2f, shadow);
        DrawLine(cx + gap + length - 2f, cy - gap - length, 8f, 2f, shadow);
        DrawLine(cx + gap + length, cy - gap - length, 2f, 8f, shadow);
        DrawLine(cx - gap - length, cy + gap + length - 2f, 8f, 2f, shadow);
        DrawLine(cx - gap - length, cy + gap + length - 6f, 2f, 8f, shadow);
        DrawLine(cx + gap + length - 2f, cy + gap + length - 2f, 8f, 2f, shadow);
        DrawLine(cx + gap + length, cy + gap + length - 6f, 2f, 8f, shadow);

        DrawLine(cx - gap - length, cy - gap - length, 1f, 6f, color);
        DrawLine(cx - gap - length, cy - gap - length, 6f, 1f, color);
        DrawLine(cx + gap + length - 1f, cy - gap - length, 6f, 1f, color);
        DrawLine(cx + gap + length, cy - gap - length, 1f, 6f, color);
        DrawLine(cx - gap - length, cy + gap + length - 1f, 6f, 1f, color);
        DrawLine(cx - gap - length, cy + gap + length - 5f, 1f, 6f, color);
        DrawLine(cx + gap + length - 1f, cy + gap + length - 1f, 6f, 1f, color);
        DrawLine(cx + gap + length, cy + gap + length - 5f, 1f, 6f, color);
    }

    private void DrawIronSightGuide()
    {
        // Compact screen-space point of aim. The physical rifle stays low-right;
        // no 3D front post or rear aperture is pushed over the target.
        float cx = Screen.width * 0.5f;
        float cy = Screen.height * 0.5f;
        Color outline = new Color(0.005f, 0.015f, 0.02f, 0.72f);
        Color reticle = new Color(0.30f, 0.95f, 1f, 0.95f);
        DrawLine(cx - 5f, cy - 1f, 3f, 2f, outline);
        DrawLine(cx + 2f, cy - 1f, 3f, 2f, outline);
        DrawLine(cx - 1f, cy - 5f, 2f, 3f, outline);
        DrawLine(cx - 1f, cy + 2f, 2f, 3f, outline);
        DrawLine(cx - 3f, cy - 0.5f, 2f, 1f, reticle);
        DrawLine(cx + 1f, cy - 0.5f, 2f, 1f, reticle);
        DrawLine(cx - 0.5f, cy - 3f, 1f, 2f, reticle);
        DrawLine(cx - 0.5f, cy + 1f, 1f, 2f, reticle);
        DrawLine(cx - 1f, cy - 1f, 2f, 2f, reticle);
    }

    private void CreateFirstPersonHands()
    {
        Material sleeve = CreateRuntimeMaterial(new Color(0.045f, 0.065f, 0.09f), 0.12f);
        Material glove = CreateRuntimeMaterial(new Color(0.16f, 0.20f, 0.24f), 0.10f);
        Material knuckle = CreateRuntimeMaterial(new Color(0.34f, 0.40f, 0.44f), 0.16f);

        Vector3 leftGrip;
        Vector3 rightGrip;
        GetGripAnchors(out leftGrip, out rightGrip);
        leftHandRoot = CreateHandRig("Left Support Hand", true, leftGrip, sleeve, glove, knuckle);
        rightHandRoot = CreateHandRig("Right Grip Hand", false, rightGrip, sleeve, glove, knuckle);
        leftHandHome = leftHandRoot.localPosition;
        rightHandHome = rightHandRoot.localPosition;

        // One-handed tools (pistol/portal device) do not need a second floating
        // arm. The left arm remains present only for long two-handed weapons.
        hideLeftHandOutsideReload = currentWeaponIndex == 2 || currentWeaponIndex == 5;
        if (hideLeftHandOutsideReload)
            leftHandRoot.gameObject.SetActive(false);
    }

    private void GetGripAnchors(out Vector3 left, out Vector3 right)
    {
        // Coordinates are in the normalized view-model root. The hand palms
        // finish directly under the fore-end and around the pistol grip.
        switch (currentWeaponIndex)
        {
            case 1: // Double-barrel
                left = new Vector3(-0.025f, -0.13f, 0.25f);
                right = new Vector3(0.025f, -0.16f, -0.12f);
                break;
            case 2: // Pistol
                left = new Vector3(-0.055f, -0.13f, 0.08f);
                right = new Vector3(0.022f, -0.15f, -0.085f);
                break;
            case 3: // Rocket launcher
                left = new Vector3(-0.035f, -0.12f, 0.23f);
                right = new Vector3(0.03f, -0.16f, -0.11f);
                break;
            case 4: // Sniper
                left = new Vector3(-0.025f, -0.13f, 0.33f);
                right = new Vector3(0.025f, -0.16f, -0.12f);
                break;
            case 5: // Portal device
                left = new Vector3(-0.11f, -0.16f, 0.08f);
                right = new Vector3(0.025f, -0.17f, -0.12f);
                break;
            default: // Assault rifle
                left = new Vector3(-0.025f, -0.13f, 0.28f);
                right = new Vector3(0.025f, -0.16f, -0.11f);
                break;
        }
    }

    private Transform CreateHandRig(string handName, bool left, Vector3 gripPosition,
        Material sleeve, Material glove, Material knuckle)
    {
        GameObject handRoot = new GameObject(handName);
        handRoot.transform.SetParent(viewModelRoot, false);
        handRoot.transform.localPosition = gripPosition;
        handRoot.transform.localRotation = Quaternion.identity;
        handRoot.transform.localScale = Vector3.one * 0.72f;

        // The wrist ends at the weapon grip. The forearm begins lower and closer
        // to the camera, so the arm visibly enters the frame instead of floating
        // beside the gun. Palm and fingers are placed around the grip itself.
        Vector3 elbowOffset = left
            ? new Vector3(-0.045f, -0.20f, -0.18f)
            : new Vector3(0.045f, -0.20f, -0.18f);
        CreateHandSegment(handRoot.transform, "Armoured Sleeve", elbowOffset, Vector3.zero, 0.040f, sleeve);
        CreateHandSegment(handRoot.transform, "Wrist Cuff", new Vector3(0f, -0.05f, 0f),
            new Vector3(0f, 0.035f, 0f), 0.032f, knuckle);

        GameObject palm = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        palm.name = "Armoured Glove Palm";
        palm.transform.SetParent(handRoot.transform, false);
        palm.transform.localPosition = new Vector3(0f, 0f, 0.012f);
        palm.transform.localRotation = Quaternion.identity;
        palm.transform.localScale = new Vector3(0.060f, 0.055f, 0.048f);
        palm.GetComponent<Renderer>().sharedMaterial = glove;
        Collider palmCollider = palm.GetComponent<Collider>();
        if (palmCollider != null) Destroy(palmCollider);

        // Four curled fingers cross the front face of the grip. The thumb closes
        // from the opposite side; the support hand uses the mirrored arrangement.
        for (int i = 0; i < 4; i++)
        {
            float y = 0.025f - i * 0.018f;
            CreateHandSegment(handRoot.transform, "Grip Finger " + (i + 1),
                new Vector3(-0.025f, y, 0.035f),
                new Vector3(0.018f, y - 0.006f, 0.012f), 0.0095f, knuckle);
        }
        float thumbSide = left ? 1f : -1f;
        CreateHandSegment(handRoot.transform, "Grip Thumb",
            new Vector3(thumbSide * 0.030f, 0.020f, -0.012f),
            new Vector3(thumbSide * 0.044f, -0.008f, 0.025f), 0.012f, glove);

        return handRoot.transform;
    }

    private void CreateHandSegment(Transform parent, string segmentName, Vector3 start, Vector3 end,
        float radius, Material material)
    {
        GameObject segment = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        segment.name = segmentName;
        segment.transform.SetParent(parent, false);
        Vector3 delta = end - start;
        segment.transform.localPosition = (start + end) * 0.5f;
        segment.transform.localRotation = delta.sqrMagnitude > 0.0001f
            ? Quaternion.FromToRotation(Vector3.up, delta.normalized) : Quaternion.identity;
        segment.transform.localScale = new Vector3(radius * 2f, delta.magnitude * 0.5f + radius, radius * 2f);
        segment.GetComponent<Renderer>().sharedMaterial = material;
        Collider collider = segment.GetComponent<Collider>();
        if (collider != null) Destroy(collider);
    }

    private void DrawHipCrosshair()
    {
        float x = Screen.width * 0.5f;
        float y = Screen.height * 0.5f;
        float spread = currentWeaponIndex == 1 ? 1f : (currentWeaponIndex == 0 ? 1.4f : 1f);
        if (currentWeaponIndex == 0)
        {
            Color color = new Color(0.25f, 0.95f, 1f);
            DrawLine(x - 15f, y - 1f, 8f, 2f, color);
            DrawLine(x + 7f, y - 1f, 8f, 2f, color);
            DrawLine(x - 1f, y - 15f, 2f, 8f, color);
            DrawLine(x - 1f, y + 7f, 2f, 8f, color);
            DrawLine(x - 2f, y - 2f, 4f, 4f, color);
        }
        else if (currentWeaponIndex == 1)
        {
            Color color = new Color(1f, 0.72f, 0.22f);
            float radius = 11f * spread;
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI * 2f / 12f;
                DrawLine(x + Mathf.Cos(angle) * radius - 1.5f, y + Mathf.Sin(angle) * radius - 1.5f, 3f, 3f, color);
            }
            DrawLine(x - 2f, y - 2f, 4f, 4f, color);
        }
        else if (currentWeaponIndex == 2)
        {
            Color color = new Color(0.95f, 0.95f, 1f);
            DrawLine(x - 1f, y - 12f, 2f, 7f, color);
            DrawLine(x - 1f, y + 5f, 2f, 7f, color);
            DrawLine(x - 12f, y - 1f, 7f, 2f, color);
            DrawLine(x + 5f, y - 1f, 7f, 2f, color);
            DrawLine(x - 4f, y - 1f, 8f, 2f, color);
            DrawLine(x - 1f, y - 4f, 2f, 8f, color);
        }
        else if (currentWeaponIndex == 3)
        {
            Color color = new Color(1f, 0.42f, 0.16f);
            DrawLine(x - 14f, y - 14f, 5f, 2f, color);
            DrawLine(x - 14f, y - 14f, 2f, 5f, color);
            DrawLine(x + 9f, y - 14f, 5f, 2f, color);
            DrawLine(x + 12f, y - 14f, 2f, 5f, color);
            DrawLine(x - 14f, y + 12f, 5f, 2f, color);
            DrawLine(x - 14f, y + 9f, 2f, 5f, color);
            DrawLine(x + 9f, y + 12f, 5f, 2f, color);
            DrawLine(x + 12f, y + 9f, 2f, 5f, color);
            DrawLine(x - 2f, y - 2f, 4f, 4f, color);
        }
        else if (currentWeaponIndex == 5)
        {
            Color blue = new Color(0.12f, 0.72f, 1f);
            Color orange = new Color(1f, 0.47f, 0.1f);
            DrawLine(x - 13f, y - 1f, 8f, 2f, blue);
            DrawLine(x + 5f, y - 1f, 8f, 2f, orange);
            DrawLine(x - 1f, y - 13f, 2f, 8f, blue);
            DrawLine(x - 1f, y + 5f, 2f, 8f, orange);
            DrawLine(x - 2f, y - 2f, 4f, 4f, Color.white);
        }
        else
        {
            Color color = new Color(0.45f, 1f, 0.58f);
            DrawLine(x - 1f, y - 9f, 2f, 18f, color);
            DrawLine(x - 9f, y - 1f, 18f, 2f, color);
            DrawLine(x - 3f, y - 3f, 6f, 6f, color);
            DrawLine(x - 1f, y - 17f, 2f, 4f, color);
            DrawLine(x - 1f, y + 13f, 2f, 4f, color);
        }
    }

    private void DrawScope()
    {
        if (scopeMaskTexture == null)
            return;
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), scopeMaskTexture);

        float size = Mathf.Min(Screen.width, Screen.height) * 0.78f;
        float radius = size * 0.5f;
        float centerX = Screen.width * 0.5f;
        float centerY = Screen.height * 0.5f;
        Color reticle = new Color(0.25f, 1f, 0.52f, 0.9f);
        DrawLine(centerX - radius, centerY - 1f, radius * 2f, 2f, new Color(0.2f, 0.8f, 0.4f, 0.55f));
        DrawLine(centerX - 1f, centerY - radius, 2f, radius * 2f, new Color(0.2f, 0.8f, 0.4f, 0.55f));
        DrawLine(centerX - 2f, centerY - 2f, 4f, 4f, reticle);
        for (int i = 0; i < 64; i++)
        {
            float a1 = i * Mathf.PI * 2f / 64f;
            float a2 = (i + 1) * Mathf.PI * 2f / 64f;
            float x1 = centerX + Mathf.Cos(a1) * radius;
            float y1 = centerY + Mathf.Sin(a1) * radius;
            float x2 = centerX + Mathf.Cos(a2) * radius;
            float y2 = centerY + Mathf.Sin(a2) * radius;
            DrawLine((x1 + x2) * 0.5f, (y1 + y2) * 0.5f, 2f, 2f, new Color(0.12f, 0.22f, 0.16f, 0.9f));
        }
        for (int tick = 1; tick <= 5; tick++)
        {
            float offset = tick * 20f;
            DrawLine(centerX - 3f, centerY - offset, 6f, 2f, reticle);
            DrawLine(centerX - 3f, centerY + offset, 6f, 2f, reticle);
            DrawLine(centerX - offset, centerY - 3f, 2f, 6f, reticle);
            DrawLine(centerX + offset, centerY - 3f, 2f, 6f, reticle);
        }
    }

    private void DrawLine(float x, float y, float width, float height, Color color)
    {
        if (whiteTexture == null)
            return;
        Color old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(new Rect(x, y, width, height), whiteTexture);
        GUI.color = old;
    }
}
