using System.Collections.Generic;
using UnityEngine;

public class ArenaBootstrap : MonoBehaviour
{
    public static ArenaBootstrap Instance { get; private set; }

    // Camera kept alive from the very beginning of Awake. This guarantees that
    // Unity never enters the "No cameras rendering" state if the editor scene
    // was opened without the usual startup object.
    private Camera bootstrapCamera;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureBootstrapExistsAfterSceneLoad()
    {
        if (FindObjectOfType<ArenaBootstrap>() != null)
            return;

        GameObject recoveryObject = new GameObject("Arena Bootstrap (Runtime Recovery)");
        recoveryObject.AddComponent<ArenaBootstrap>();
        Debug.LogWarning("Neon Arena: стартовая сцена не содержала ArenaBootstrap. Компонент был создан автоматически.");
    }

    // A property (not a serialized public field) prevents an older Main.unity
    // Inspector value from silently spawning the player inside the arena.
    public Vector3 PlayerSpawnPoint
    {
        get { return new Vector3(0f, 0f, -76f); }
    }
    public Quaternion PlayerSpawnRotation
    {
        // Unity forward is +Z. Face the closed entrance door so the safe room
        // is clearly readable and the player can walk to the E interaction.
        get { return Quaternion.identity; }
    }
    public Transform ProjectileRoot { get; private set; }
    public int AliveEnemyCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] != null)
                    count++;
            }
            return count;
        }
    }

    private ArenaGameManager gameManager;
    private PlayerController player;
    private Transform enemyRoot;
    private readonly List<EnemyAI> enemies = new List<EnemyAI>();
    private ArenaDoorController entryDoor;
    private ArenaDoorController exitDoor;
    private ArenaProgressTrigger entryTrigger;
    private ArenaProgressTrigger exitTrigger;
    private SafeZoneDoorTrigger safeZoneDoorTrigger;
    private bool combatActive;
    private bool exitUnlocked;
    private int currentLevel = 1;
    private Transform levelTwoRoot;
    private ArenaDoorController levelTwoExitDoor;
    private GameObject levelOnePortalRoot;
    private LevelTwoPortalTrigger levelTwoPortalTrigger;
    private LevelTwoExitTrigger levelTwoExitTrigger;

    private const float LevelTwoOffsetX = 220f;
    public int CurrentLevelNumber { get { return currentLevel; } }
    public bool CombatActive { get { return combatActive; } }
    public bool EntryDoorOpen { get { return entryDoor != null && entryDoor.IsOpen; } }
    public bool ExitUnlocked { get { return exitUnlocked; } }

    private Material floorMaterial;
    private Material wallMaterial;
    private Material darkMaterial;
    private Material trimMaterial;
    private Material redMaterial;
    private Material greenMaterial;
    private Material yellowMaterial;
    private static Font cachedPickupLabelFont;
    private static bool pickupFontWarningLogged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        Debug.Log("Neon Arena: запуск Bootstrap — подготовка камеры и окружения.");
        EnsureBootstrapCamera();
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        Physics.gravity = new Vector3(0f, -22f, 0f);
        // Player (8) and enemies (9) must collide with world geometry (Default / 0).
        // Enemy-vs-enemy collision is disabled so the squad does not form a solid pile.
        Physics.IgnoreLayerCollision(8, 0, false);
        Physics.IgnoreLayerCollision(9, 0, false);
        Physics.IgnoreLayerCollision(8, 10, false); // Ground layer
        Physics.IgnoreLayerCollision(9, 10, false); // Ground layer
        Physics.IgnoreLayerCollision(8, 9, false);
        Physics.IgnoreLayerCollision(9, 9, true);
        Physics.defaultSolverIterations = 10;
        Physics.defaultSolverVelocityIterations = 4;

        CreateMaterials();
        CreateEnvironment();
        CreateLevelOnePortalRoom();
        CreateLevelTwoEnvironment();
        Physics.SyncTransforms();
        Debug.Log("Neon Arena: окружение создано. Создаю игровой менеджер и игрока.");

        gameManager = gameObject.AddComponent<ArenaGameManager>();
        gameManager.Initialize(this);

        CreatePlayer();
        gameManager.SetPlayer(player);

        CreatePickups();
        CreateLevelTwoPickups();
        SpawnEnemies();
        Debug.Log("Neon Arena: Bootstrap завершён. Игрок, меню, предметы и противники созданы.");
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
    }

    private void EnsureBootstrapCamera()
    {
        if (bootstrapCamera != null)
        {
            if (!bootstrapCamera.gameObject.activeSelf)
                bootstrapCamera.gameObject.SetActive(true);
            bootstrapCamera.enabled = true;
            return;
        }

        Camera candidate = Camera.main;
        if (candidate == null)
        {
            Camera[] sceneCameras = FindObjectsOfType<Camera>();
            for (int i = 0; i < sceneCameras.Length; i++)
            {
                Camera possible = sceneCameras[i];
                if (possible != null && possible.gameObject.scene.IsValid() && possible.gameObject.scene.isLoaded)
                {
                    candidate = possible;
                    break;
                }
            }
        }

        if (candidate == null)
        {
            GameObject cameraObject = new GameObject("Main Camera (Runtime Recovery)");
            cameraObject.tag = "MainCamera";
            candidate = cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<AudioListener>();
            candidate.clearFlags = CameraClearFlags.Skybox;
            candidate.fieldOfView = 92f;
            candidate.nearClipPlane = 0.05f;
            candidate.farClipPlane = 180f;
            Debug.LogWarning("Neon Arena: в сцене не было камеры. Main Camera создана автоматически.");
        }

        bootstrapCamera = candidate;
        bootstrapCamera.gameObject.tag = "MainCamera";
        bootstrapCamera.gameObject.SetActive(true);
        bootstrapCamera.enabled = true;
        bootstrapCamera.targetTexture = null;
        bootstrapCamera.rect = new Rect(0f, 0f, 1f, 1f);
        bootstrapCamera.targetDisplay = 0;
        bootstrapCamera.transform.position = PlayerSpawnPoint + Vector3.up * 1.57f;
        bootstrapCamera.transform.rotation = PlayerSpawnRotation;
    }

    private void CreateMaterials()
    {
        floorMaterial = MakeMaterial(new Color(0.075f, 0.09f, 0.13f));
        wallMaterial = MakeMaterial(new Color(0.12f, 0.16f, 0.22f));
        darkMaterial = MakeMaterial(new Color(0.035f, 0.045f, 0.065f));
        trimMaterial = MakeMaterial(new Color(0.05f, 0.8f, 0.95f), true);
        redMaterial = MakeMaterial(new Color(0.95f, 0.08f, 0.09f), true);
        greenMaterial = MakeMaterial(new Color(0.1f, 1f, 0.3f), true);
        yellowMaterial = MakeMaterial(new Color(1f, 0.68f, 0.08f), true);
    }

    private Material MakeMaterial(Color color, bool emission = false)
    {
        Shader shader = Shader.Find("Standard");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Lit");

        Material material = new Material(shader);
        material.color = color;
        if (emission && material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * 1.4f);
        }
        return material;
    }

    private void CreateEnvironment()
    {
        RenderSettings.ambientLight = new Color(0.48f, 0.52f, 0.62f);
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(0.055f, 0.07f, 0.11f);
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.0035f;

        GameObject sun = new GameObject("Arena Sun");
        Light light = sun.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.15f;
        sun.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

        // A single continuous floor is shared by the safe lobby, combat arena and exit zone.
        GameObject mainFloor = CreateBox("Main Floor", new Vector3(0f, -0.5f, 0f), new Vector3(100f, 1f, 190f), floorMaterial);
        mainFloor.layer = 10; // Dedicated Ground layer used for a fail-safe floor recovery check.

        // Combat arena perimeter. The north and south walls have door-sized openings.
        CreateBox("West Arena Wall", new Vector3(-50f, 4f, 0f), new Vector3(1f, 8f, 100f), wallMaterial);
        CreateBox("East Arena Wall", new Vector3(50f, 4f, 0f), new Vector3(1f, 8f, 100f), wallMaterial);
        CreateBox("South Arena Wall Left", new Vector3(-27f, 4f, -50f), new Vector3(46f, 8f, 1f), wallMaterial);
        CreateBox("South Arena Wall Right", new Vector3(27f, 4f, -50f), new Vector3(46f, 8f, 1f), wallMaterial);
        CreateBox("North Arena Wall Left", new Vector3(-27f, 4f, 50f), new Vector3(46f, 8f, 1f), wallMaterial);
        CreateBox("North Arena Wall Right", new Vector3(27f, 4f, 50f), new Vector3(46f, 8f, 1f), wallMaterial);

        // Peaceful staging room behind the entry door.
        CreateBox("Safe Zone Left Wall", new Vector3(-9f, 4f, -70f), new Vector3(1f, 8f, 40f), wallMaterial);
        CreateBox("Safe Zone Right Wall", new Vector3(9f, 4f, -70f), new Vector3(1f, 8f, 40f), wallMaterial);
        CreateBox("Safe Zone Rear Wall", new Vector3(0f, 4f, -90f), new Vector3(19f, 8f, 1f), wallMaterial);
        CreateBox("Safe Zone Ceiling", new Vector3(0f, 8.2f, -70f), new Vector3(19f, 0.5f, 40f), darkMaterial);
        CreateBox("Safe Zone Bench A", new Vector3(-5.3f, 0.55f, -80f), new Vector3(3.2f, 1.1f, 1.1f), darkMaterial);
        CreateBox("Safe Zone Bench B", new Vector3(5.3f, 0.55f, -80f), new Vector3(3.2f, 1.1f, 1.1f), darkMaterial);
        CreateBox("Safe Zone Console", new Vector3(0f, 0.85f, -86f), new Vector3(4.5f, 1.7f, 1.2f), wallMaterial);
        CreateBox("Safe Zone Console Light", new Vector3(0f, 1.75f, -85.35f), new Vector3(3.6f, 0.08f, 0.08f), greenMaterial);
        CreateBox("Safe Zone Welcome Panel", new Vector3(0f, 4.7f, -89.25f), new Vector3(5.2f, 1.0f, 0.12f), darkMaterial);
        CreateBox("Safe Zone Welcome Light", new Vector3(0f, 4.7f, -89.15f), new Vector3(4.5f, 0.08f, 0.06f), greenMaterial);
        CreateBox("Entry Door Status Light", new Vector3(4.3f, 5.2f, -53.5f), new Vector3(0.12f, 0.12f, 3.2f), yellowMaterial);

        // Exit corridor beyond the arena. It is inaccessible until the squad is eliminated.
        CreateBox("Exit Corridor Left Wall", new Vector3(-9f, 4f, 70f), new Vector3(1f, 8f, 40f), wallMaterial);
        CreateBox("Exit Corridor Right Wall", new Vector3(9f, 4f, 70f), new Vector3(1f, 8f, 40f), wallMaterial);
        CreateBox("Exit Corridor Rear Wall", new Vector3(0f, 4f, 90f), new Vector3(19f, 8f, 1f), wallMaterial);
        CreateBox("Exit Corridor Neon Left", new Vector3(-8.42f, 3.8f, 70f), new Vector3(0.08f, 0.12f, 38f), trimMaterial);
        CreateBox("Exit Corridor Neon Right", new Vector3(8.42f, 3.8f, 70f), new Vector3(0.08f, 0.12f, 38f), trimMaterial);

        entryDoor = CreateDoor("Entry Blast Door", new Vector3(0f, 3f, -50f), new Vector3(8f, 6f, 0.9f), yellowMaterial, false);
        exitDoor = CreateDoor("Exit Blast Door", new Vector3(0f, 3f, 50f), new Vector3(8f, 6f, 0.9f), greenMaterial, false);
        safeZoneDoorTrigger = CreateSafeZoneDoorTrigger(new Vector3(0f, 1.4f, -56.0f), new Vector3(10f, 3.2f, 6f));
        // Wide, deep crossing zones make the doors activate even when the player
        // exits at an angle or strafes through the doorway instead of walking straight.
        entryTrigger = CreateProgressTrigger("Arena Entry Trigger", new Vector3(0f, 2.25f, -40.5f), new Vector3(14f, 5f, 18f), false);
        // The first level no longer ends in this corridor. After the five riflemen
        // are defeated, a gateway appears in the newly opened room and transfers
        // the player to level two.
        exitTrigger = null;

        // Wall-running lanes, platforms and cover.
        CreateBox("Wallrun Wall Left", new Vector3(-14f, 4f, 10f), new Vector3(1f, 8f, 38f), wallMaterial);
        CreateBox("Wallrun Wall Right", new Vector3(14f, 4f, 10f), new Vector3(1f, 8f, 38f), wallMaterial);
        CreateBox("Wallrun Neon Left", new Vector3(-13.42f, 3.8f, 10f), new Vector3(0.08f, 0.12f, 36f), trimMaterial);
        CreateBox("Wallrun Neon Right", new Vector3(13.42f, 3.8f, 10f), new Vector3(0.08f, 0.12f, 36f), trimMaterial);

        CreateBox("Low Platform A", new Vector3(-7f, 1.05f, 1f), new Vector3(7f, 2.1f, 8f), wallMaterial);
        CreateBox("Low Platform B", new Vector3(7f, 1.35f, 13f), new Vector3(7f, 2.7f, 8f), wallMaterial);
        CreateBox("Center Tower", new Vector3(0f, 3f, 27f), new Vector3(9f, 6f, 5f), wallMaterial);
        CreateBox("West High Perch", new Vector3(-29f, 1.2f, 17f), new Vector3(10f, 2.4f, 8f), wallMaterial);
        CreateBox("East High Perch", new Vector3(29f, 1.2f, -1f), new Vector3(10f, 2.4f, 8f), wallMaterial);
        CreateBox("West Step 1", new Vector3(-23f, 0.55f, -7f), new Vector3(5f, 1.1f, 4f), wallMaterial);
        CreateBox("West Step 2", new Vector3(-27f, 1.1f, -2f), new Vector3(5f, 2.2f, 4f), wallMaterial);
        CreateBox("West Step 3", new Vector3(-31f, 1.7f, 3f), new Vector3(5f, 3.4f, 4f), wallMaterial);

        CreateBox("Cover 01", new Vector3(-6f, 1f, -14f), new Vector3(4f, 2f, 3f), darkMaterial);
        CreateBox("Cover 02", new Vector3(6f, 1f, -5f), new Vector3(3f, 2f, 4f), darkMaterial);
        CreateBox("Cover 03", new Vector3(-24f, 1.2f, -24f), new Vector3(5f, 2.4f, 4f), darkMaterial);
        CreateBox("Cover 04", new Vector3(24f, 1.2f, -20f), new Vector3(5f, 2.4f, 4f), darkMaterial);
        CreateBox("Cover 05", new Vector3(-30f, 1f, 35f), new Vector3(4f, 2f, 5f), darkMaterial);
        CreateBox("Cover 06", new Vector3(30f, 1f, 32f), new Vector3(4f, 2f, 5f), darkMaterial);
        CreateBox("Cover 07", new Vector3(0f, 1f, 5f), new Vector3(4f, 2f, 3f), darkMaterial);

        for (int i = -4; i <= 4; i++)
            CreateBox("Floor Lane Mark " + i, new Vector3(i * 8f, 0.015f, -34f), new Vector3(0.12f, 0.03f, 22f), trimMaterial);

        CreateBox("Central Neon Bar", new Vector3(0f, 0.03f, 27f), new Vector3(22f, 0.04f, 0.15f), trimMaterial);
        CreateBox("North Neon Bar", new Vector3(0f, 0.03f, 43f), new Vector3(70f, 0.04f, 0.15f), trimMaterial);

        for (int i = -2; i <= 2; i++)
        {
            float x = i * 18f;
            if (i != 0)
            {
                CreateBox("North Support " + i, new Vector3(x, 4f, 46f), new Vector3(1.1f, 8f, 1.1f), darkMaterial);
                CreateBox("North Support Light " + i, new Vector3(x, 6.7f, 45.35f), new Vector3(0.18f, 0.3f, 0.12f), trimMaterial);
            }
        }
        CreateBox("West Service Pipe", new Vector3(-43f, 3.1f, 7f), new Vector3(0.35f, 0.35f, 60f), darkMaterial);
        CreateBox("East Service Pipe", new Vector3(43f, 3.1f, -7f), new Vector3(0.35f, 0.35f, 60f), darkMaterial);
        CreateBox("Central Machinery", new Vector3(0f, 1.25f, -23f), new Vector3(8f, 2.5f, 3f), wallMaterial);
        CreateBox("Machinery Neon Strip", new Vector3(0f, 2.3f, -21.45f), new Vector3(6f, 0.12f, 0.12f), trimMaterial);
        // Keep only small, collectable supply props. Decorative non-interactive
        // ammunition crates caused confusion because they looked like pickups.
        SpawnEnvironmentModel("Models/Environment/SciFiBarrel", new Vector3(-40f, 0f, 6f), Quaternion.identity, new Vector3(1.1f, 1.5f, 1.1f));
        SpawnEnvironmentModel("Models/Environment/SciFiBarrel", new Vector3(40f, 0f, -5f), Quaternion.Euler(0f, 35f, 0f), new Vector3(1.1f, 1.5f, 1.1f));

        AddArenaLight("Safe Zone Light", new Vector3(0f, 6.5f, -70f), new Color(0.15f, 1f, 0.55f), 3f, 18f);
        AddArenaLight("Entry Warning Light", new Vector3(0f, 6f, -49f), new Color(1f, 0.65f, 0.1f), 3f, 10f);
        AddArenaLight("Arena Blue Light", new Vector3(-25f, 7f, 0f), new Color(0.1f, 0.55f, 1f), 5f, 18f);
        AddArenaLight("Arena Red Light", new Vector3(25f, 7f, 28f), new Color(1f, 0.12f, 0.08f), 5f, 18f);
        AddArenaLight("Arena Center Light", new Vector3(0f, 8f, 0f), new Color(0.25f, 0.8f, 1f), 4f, 22f);
        AddArenaLight("Exit Green Light", new Vector3(0f, 6f, 64f), new Color(0.1f, 1f, 0.4f), 4f, 22f);
    }

    private void CreateLevelOnePortalRoom()
    {
        levelOnePortalRoot = new GameObject("Level 1 Exit Portal Room Gateway");
        levelOnePortalRoot.transform.SetParent(transform, false);

        Material portalCore = MakeMaterial(new Color(0.025f, 0.22f, 0.72f), true);
        Material portalRing = MakeMaterial(new Color(0.08f, 0.72f, 1f), true);

        GameObject surface = GameObject.CreatePrimitive(PrimitiveType.Quad);
        surface.name = "Portal to Level 2 - Surface";
        surface.transform.SetParent(levelOnePortalRoot.transform, false);
        surface.transform.position = new Vector3(0f, 3.0f, 88.75f);
        surface.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        surface.transform.localScale = new Vector3(3.2f, 4.65f, 1f);
        Renderer surfaceRenderer = surface.GetComponent<Renderer>();
        if (surfaceRenderer != null) surfaceRenderer.sharedMaterial = portalCore;
        Collider surfaceCollider = surface.GetComponent<Collider>();
        if (surfaceCollider != null) Destroy(surfaceCollider);

        CreateOvalPortalRing("Level 1 Gateway Ring", new Vector3(0f, 3.0f, 88.55f),
            3.7f, 5.1f, 0.16f, portalRing, levelOnePortalRoot.transform);

        GameObject triggerObject = new GameObject("Portal to Level 2 Trigger");
        triggerObject.transform.SetParent(levelOnePortalRoot.transform, false);
        triggerObject.transform.position = new Vector3(0f, 2.25f, 83.3f);
        BoxCollider triggerCollider = triggerObject.AddComponent<BoxCollider>();
        triggerCollider.isTrigger = true;
        triggerCollider.size = new Vector3(6.2f, 4.6f, 7.5f);
        Rigidbody body = triggerObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        levelTwoPortalTrigger = triggerObject.AddComponent<LevelTwoPortalTrigger>();
        levelTwoPortalTrigger.Initialize(this);

        // The portal is only visible after the first arena has been cleared.
        levelOnePortalRoot.SetActive(false);
    }

    private void CreateLevelTwoEnvironment()
    {
        levelTwoRoot = new GameObject("LEVEL 2 - REACTOR FOUNDRY").transform;
        levelTwoRoot.SetParent(transform, false);
        levelTwoRoot.position = Vector3.zero;

        Material foundryFloor = MakeMaterial(new Color(0.095f, 0.115f, 0.14f));
        Material foundryWall = MakeMaterial(new Color(0.12f, 0.17f, 0.2f));
        Material foundryDark = MakeMaterial(new Color(0.025f, 0.04f, 0.055f));
        Material foundryOrange = MakeMaterial(new Color(1f, 0.27f, 0.055f), true);
        Material foundryCyan = MakeMaterial(new Color(0.05f, 0.72f, 1f), true);
        Material hazard = MakeMaterial(new Color(1f, 0.57f, 0.06f), true);

        float x = LevelTwoOffsetX;
        // Unlike the broad flat first arena, level two is a vertical reactor foundry:
        // split-height floor, a deep service pit, high walkways, wall-run lanes and
        // portalable bulkheads. The lower pit remains recoverable rather than lethal.
        CreateLevelTwoBox("L2 Arrival Platform", new Vector3(x, -0.5f, -31f), new Vector3(68f, 1f, 30f), foundryFloor, false);
        CreateLevelTwoBox("L2 Far Platform", new Vector3(x, -0.5f, 66f), new Vector3(68f, 1f, 48f), foundryFloor, false);
        CreateLevelTwoBox("L2 Reactor Pit Floor", new Vector3(x, -9.5f, 13f), new Vector3(54f, 1f, 60f), foundryDark, false);

        // Outer containment walls and a wide exit opening at the far end.
        CreateLevelTwoBox("L2 West Containment Wall", new Vector3(x - 35f, 5f, 21f), new Vector3(1.5f, 10f, 116f), foundryWall, true);
        CreateLevelTwoBox("L2 East Containment Wall", new Vector3(x + 35f, 5f, 21f), new Vector3(1.5f, 10f, 116f), foundryWall, true);
        CreateLevelTwoBox("L2 North Wall Left", new Vector3(x - 23f, 5f, 79f), new Vector3(25f, 10f, 1.5f), foundryWall, true);
        CreateLevelTwoBox("L2 North Wall Right", new Vector3(x + 23f, 5f, 79f), new Vector3(25f, 10f, 1.5f), foundryWall, true);
        CreateLevelTwoBox("L2 South Wall", new Vector3(x, 5f, -37f), new Vector3(70f, 10f, 1.5f), foundryWall, true);

        // Vertical traversal lanes for wall-running, with portal-friendly panels.
        CreateLevelTwoBox("L2 West Wall Run Lane", new Vector3(x - 13f, 3.9f, 18f), new Vector3(1.2f, 7.8f, 46f), foundryWall, true);
        CreateLevelTwoBox("L2 East Wall Run Lane", new Vector3(x + 13f, 3.9f, 18f), new Vector3(1.2f, 7.8f, 46f), foundryWall, true);
        CreateLevelTwoBox("L2 West Portal Bulkhead", new Vector3(x - 29f, 4.2f, 5f), new Vector3(1.1f, 8.4f, 10f), foundryDark, true);
        CreateLevelTwoBox("L2 East Portal Bulkhead", new Vector3(x + 29f, 4.2f, 35f), new Vector3(1.1f, 8.4f, 10f), foundryDark, true);

        // Optional low service duct: its 1.5 m clearance deliberately requires Crouch.
        CreateLevelTwoBox("L2 Low Service Duct Overhang", new Vector3(x + 18f, 1.95f, -23f), new Vector3(9f, 0.9f, 10f), foundryDark, false);
        CreateLevelTwoBox("L2 Low Duct Left Guide", new Vector3(x + 13.8f, 0.75f, -23f), new Vector3(0.35f, 1.5f, 10f), foundryOrange, false);
        CreateLevelTwoBox("L2 Low Duct Right Guide", new Vector3(x + 22.2f, 0.75f, -23f), new Vector3(0.35f, 1.5f, 10f), foundryOrange, false);

        // Elevated routes and stepping platforms: double-jump and rocket-jump are useful here.
        CreateLevelTwoBox("L2 West Jump Deck", new Vector3(x - 21f, 2.2f, -5f), new Vector3(12f, 0.8f, 10f), foundryWall, true);
        CreateLevelTwoBox("L2 East Jump Deck", new Vector3(x + 21f, 3.4f, 28f), new Vector3(12f, 0.8f, 11f), foundryWall, true);
        CreateLevelTwoBox("L2 Reactor Bridge A", new Vector3(x, 1.6f, 10f), new Vector3(15f, 0.65f, 3.2f), foundryWall, true);
        CreateLevelTwoBox("L2 Reactor Bridge B", new Vector3(x - 7f, 3.1f, 26f), new Vector3(3.1f, 0.65f, 13f), foundryWall, true);
        CreateLevelTwoBox("L2 High Crosswalk", new Vector3(x + 8f, 5.4f, 50f), new Vector3(20f, 0.7f, 3.2f), foundryWall, true);
        CreateLevelTwoBox("L2 Final Stair 1", new Vector3(x - 17f, 0.8f, 51f), new Vector3(6f, 1.6f, 5f), foundryWall, false);
        CreateLevelTwoBox("L2 Final Stair 2", new Vector3(x - 17f, 1.9f, 57f), new Vector3(6f, 3.8f, 5f), foundryWall, false);

        // Two recovery stairways let the player climb out of the lower service pit
        // without relying on a rocket jump or a lucky portal placement.
        for (int step = 0; step < 7; step++)
        {
            float stepTop = -7.5f + step * 1.25f;
            float stepY = stepTop - 0.75f;
            float westStepZ = 12f + step * 5f;
            float eastStepZ = 15f + step * 5f;
            CreateLevelTwoBox("L2 West Pit Recovery Step " + step,
                new Vector3(x - 23f, stepY, westStepZ), new Vector3(4.8f, 1.5f, 5f), foundryWall, false);
            CreateLevelTwoBox("L2 East Pit Recovery Step " + step,
                new Vector3(x + 23f, stepY, eastStepZ), new Vector3(4.8f, 1.5f, 5f), foundryWall, false);
        }

        // Reactor core and warning strips establish a different visual identity from level one.
        GameObject reactor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        reactor.name = "L2 Reactor Core";
        reactor.transform.SetParent(levelTwoRoot, true);
        reactor.transform.position = new Vector3(x, -2.0f, 20f);
        reactor.transform.localScale = new Vector3(7f, 5f, 7f);
        reactor.GetComponent<Renderer>().sharedMaterial = foundryCyan;
        reactor.GetComponent<Collider>().enabled = false;

        CreateLevelTwoBox("L2 Reactor Safety Ring A", new Vector3(x, -4.8f, 20f), new Vector3(25f, 0.22f, 0.22f), foundryOrange, false);
        CreateLevelTwoBox("L2 Reactor Safety Ring B", new Vector3(x, -4.8f, 20f), new Vector3(0.22f, 0.22f, 25f), foundryOrange, false);
        for (int i = -3; i <= 3; i++)
        {
            CreateLevelTwoBox("L2 Hazard Mark " + i, new Vector3(x + i * 8f, 0.03f, -27f), new Vector3(0.22f, 0.05f, 7f), hazard, false);
            CreateLevelTwoBox("L2 Overhead Beam " + i, new Vector3(x + i * 8f, 9.2f, 19f), new Vector3(0.35f, 0.35f, 110f), foundryDark, false);
        }

        AddLevelTwoLight("L2 Foundry Cyan Light", new Vector3(x, 8f, 18f), new Color(0.05f, 0.65f, 1f), 5f, 38f);
        AddLevelTwoLight("L2 Foundry Amber Light", new Vector3(x - 25f, 6f, 55f), new Color(1f, 0.28f, 0.05f), 4f, 25f);
        AddLevelTwoLight("L2 Foundry Side Light", new Vector3(x + 25f, 6f, -4f), new Color(0.08f, 0.35f, 1f), 4f, 25f);

        levelTwoExitDoor = CreateLevelTwoDoor("L2 Reactor Exit Door", new Vector3(x, 3f, 78.2f), new Vector3(10f, 6f, 1f), foundryOrange);
        GameObject exitTriggerObject = new GameObject("L2 Final Exit Trigger");
        exitTriggerObject.transform.SetParent(levelTwoRoot, false);
        exitTriggerObject.transform.position = new Vector3(x, 2.4f, 86.5f);
        BoxCollider exitBox = exitTriggerObject.AddComponent<BoxCollider>();
        exitBox.isTrigger = true;
        exitBox.size = new Vector3(16f, 5f, 12f);
        Rigidbody exitBody = exitTriggerObject.AddComponent<Rigidbody>();
        exitBody.isKinematic = true;
        exitBody.useGravity = false;
        levelTwoExitTrigger = exitTriggerObject.AddComponent<LevelTwoExitTrigger>();
        levelTwoExitTrigger.Initialize(this);

        levelTwoRoot.gameObject.SetActive(false);
    }

    private GameObject CreateLevelTwoBox(string objectName, Vector3 position, Vector3 size, Material material, bool portalable)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = objectName;
        box.transform.SetParent(levelTwoRoot, true);
        box.transform.position = position;
        box.transform.localScale = size;
        box.layer = 0;
        Renderer renderer = box.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial = material;
        BoxCollider collider = box.GetComponent<BoxCollider>();
        if (collider != null) collider.isTrigger = false;
        if (portalable && box.GetComponent<PortalableSurface>() == null)
            box.AddComponent<PortalableSurface>();
        return box;
    }

    private ArenaDoorController CreateLevelTwoDoor(string doorName, Vector3 position, Vector3 size, Material material)
    {
        GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        panel.name = doorName;
        panel.transform.SetParent(levelTwoRoot, true);
        panel.transform.position = position;
        panel.transform.localScale = size;
        panel.GetComponent<Renderer>().sharedMaterial = material;
        ArenaDoorController door = panel.AddComponent<ArenaDoorController>();
        door.Initialize(false, size.y + 0.8f);
        return door;
    }

    private void AddLevelTwoLight(string lightName, Vector3 position, Color color, float intensity, float range)
    {
        GameObject lightObject = new GameObject(lightName);
        lightObject.transform.SetParent(levelTwoRoot, true);
        lightObject.transform.position = position;
        Light lamp = lightObject.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = color;
        lamp.intensity = intensity;
        lamp.range = range;
    }

    private void CreateLevelTwoPickups()
    {
        AddLevelTwoPickup("L2 Health Pack 01", Pickup.PickupType.Health, new Vector3(LevelTwoOffsetX - 20f, -8.85f, 16f), greenMaterial);
        AddLevelTwoPickup("L2 Health Pack 02", Pickup.PickupType.Health, new Vector3(LevelTwoOffsetX + 22f, 0.65f, 55f), greenMaterial);
        AddLevelTwoPickup("L2 Ammo Bag 01", Pickup.PickupType.Ammo, new Vector3(LevelTwoOffsetX - 8f, -8.8f, 2f), yellowMaterial);
        AddLevelTwoPickup("L2 Ammo Bag 02", Pickup.PickupType.Ammo, new Vector3(LevelTwoOffsetX + 19f, 0.55f, -22f), yellowMaterial);
        AddLevelTwoPickup("L2 Grenade Bag 01", Pickup.PickupType.Grenades, new Vector3(LevelTwoOffsetX + 3f, -8.8f, 30f), redMaterial);
    }

    private void AddLevelTwoPickup(string objectName, Pickup.PickupType type, Vector3 position, Material material)
    {
        AddPickup(objectName, type, position, material);
        Transform pickup = transform.Find(objectName);
        if (pickup != null)
            pickup.SetParent(levelTwoRoot, true);
    }

    private void CreateOvalPortalRing(string ringName, Vector3 position, float width, float height, float thickness, Material material, Transform parent)
    {
        const int segments = 64;
        Mesh mesh = new Mesh();
        mesh.name = ringName + " Mesh";
        Vector3[] vertices = new Vector3[segments * 2];
        int[] triangles = new int[segments * 12];
        float innerX = width * 0.5f - thickness;
        float innerY = height * 0.5f - thickness;
        float outerX = width * 0.5f;
        float outerY = height * 0.5f;
        for (int i = 0; i < segments; i++)
        {
            float angle = (float)i / segments * Mathf.PI * 2f;
            float c = Mathf.Cos(angle);
            float sn = Mathf.Sin(angle);
            vertices[i * 2] = new Vector3(c * outerX, sn * outerY, 0f);
            vertices[i * 2 + 1] = new Vector3(c * innerX, sn * innerY, 0f);
        }
        int t = 0;
        for (int i = 0; i < segments; i++)
        {
            int next = (i + 1) % segments;
            int o0 = i * 2, i0 = i * 2 + 1, o1 = next * 2, i1 = next * 2 + 1;
            // Double-sided triangles keep the portal frame visible from either side.
            triangles[t++] = o0; triangles[t++] = i0; triangles[t++] = i1;
            triangles[t++] = o0; triangles[t++] = i1; triangles[t++] = o1;
            triangles[t++] = i1; triangles[t++] = i0; triangles[t++] = o0;
            triangles[t++] = o1; triangles[t++] = i1; triangles[t++] = o0;
        }
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        GameObject ring = new GameObject(ringName);
        ring.transform.SetParent(parent, true);
        ring.transform.position = position;
        ring.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        ring.AddComponent<MeshFilter>().sharedMesh = mesh;
        ring.AddComponent<MeshRenderer>().sharedMaterial = material;
    }

    private ArenaDoorController CreateDoor(string doorName, Vector3 position, Vector3 size, Material material, bool initiallyOpen)
    {
        GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        panel.name = doorName;
        panel.transform.SetParent(transform, true);
        panel.transform.position = position;
        panel.transform.localScale = size;
        panel.layer = 0;
        Renderer renderer = panel.GetComponent<Renderer>();
        renderer.sharedMaterial = material;

        BoxCollider box = panel.GetComponent<BoxCollider>();
        box.isTrigger = false;
        box.enabled = !initiallyOpen;

        ArenaDoorController door = panel.AddComponent<ArenaDoorController>();
        door.Initialize(initiallyOpen, size.y + 0.8f);
        return door;
    }

    private SafeZoneDoorTrigger CreateSafeZoneDoorTrigger(Vector3 position, Vector3 size)
    {
        GameObject triggerObject = new GameObject("Safe Zone Door Interaction");
        triggerObject.transform.position = position;
        triggerObject.transform.SetParent(transform, true);
        BoxCollider box = triggerObject.AddComponent<BoxCollider>();
        box.size = size;
        box.isTrigger = true;
        Rigidbody triggerBody = triggerObject.AddComponent<Rigidbody>();
        triggerBody.isKinematic = true;
        triggerBody.useGravity = false;
        SafeZoneDoorTrigger trigger = triggerObject.AddComponent<SafeZoneDoorTrigger>();
        trigger.Initialize(this);
        return trigger;
    }

    public void OpenSafeZoneDoor()
    {
        if (!combatActive && entryDoor != null)
            entryDoor.OpenDoor();
    }

    private ArenaProgressTrigger CreateProgressTrigger(string triggerName, Vector3 position, Vector3 size, bool isExit)
    {
        GameObject triggerObject = new GameObject(triggerName);
        triggerObject.transform.position = position;
        triggerObject.transform.SetParent(transform, true);
        BoxCollider box = triggerObject.AddComponent<BoxCollider>();
        box.size = size;
        box.isTrigger = true;
        Rigidbody triggerBody = triggerObject.AddComponent<Rigidbody>();
        triggerBody.isKinematic = true;
        triggerBody.useGravity = false;

        ArenaProgressTrigger trigger = triggerObject.AddComponent<ArenaProgressTrigger>();
        trigger.Initialize(this, isExit);
        return trigger;
    }

    private void AddArenaLight(string lightName, Vector3 position, Color color, float intensity, float range)
    {
        GameObject lightObject = new GameObject(lightName);
        lightObject.transform.position = position;
        Light lamp = lightObject.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = color;
        lamp.intensity = intensity;
        lamp.range = range;
    }

    private GameObject CreateBox(string objectName, Vector3 position, Vector3 scale, Material material)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = objectName;
        box.transform.SetParent(transform, true);
        box.transform.position = position;
        box.transform.localScale = scale;
        box.layer = 0;

        Renderer renderer = box.GetComponent<Renderer>();
        if (renderer != null)
            renderer.sharedMaterial = material;

        // Always keep a solid primitive BoxCollider for gameplay geometry.
        // Imported GLB decorations are separate and never replace the collision shell.
        BoxCollider collider = box.GetComponent<BoxCollider>();
        if (collider == null)
            collider = box.AddComponent<BoxCollider>();
        collider.isTrigger = false;
        collider.enabled = true;

        if (box.GetComponent<PortalableSurface>() == null && scale.y >= 1f)
            box.AddComponent<PortalableSurface>();

        return box;
    }

    private GameObject SpawnEnvironmentModel(string resourcePath, Vector3 position, Quaternion rotation, Vector3 targetSize)
    {
        GameObject model = ModelLibrary.Spawn(resourcePath, transform, position, rotation, Vector3.one);
        if (model == null)
            return null;

        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            Destroy(model);
            return null;
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);
        if (bounds.size.x < 0.001f || bounds.size.y < 0.001f || bounds.size.z < 0.001f)
        {
            Destroy(model);
            return null;
        }

        float fit = Mathf.Min(targetSize.x / bounds.size.x,
            Mathf.Min(targetSize.y / bounds.size.y, targetSize.z / bounds.size.z));
        fit = Mathf.Clamp(fit, 0.001f, 20f);
        model.transform.localScale *= fit;

        // Keep the decorative asset sitting on the floor; colliders remain on
        // the separate primitive blockout objects made by CreateBox().
        bounds = GetRendererBounds(model);
        model.transform.position += Vector3.up * (0f - bounds.min.y);
        SetLayerRecursively(model.transform, 0);
        return model;
    }

    private Bounds GetRendererBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    private void CreatePlayer()
    {
        GameObject playerObject = new GameObject("Player");
        playerObject.layer = 8; // User Layer 8 is used by player projectiles and enemy shots.
        playerObject.transform.position = PlayerSpawnPoint;
        playerObject.transform.rotation = PlayerSpawnRotation;

        CharacterController characterController = playerObject.AddComponent<CharacterController>();
        characterController.height = 1.8f;
        characterController.radius = 0.36f;
        characterController.center = new Vector3(0f, 0.9f, 0f);
        characterController.stepOffset = 0.35f;
        characterController.skinWidth = 0.06f;
        characterController.slopeLimit = 50f;

        EnsureBootstrapCamera();
        GameObject cameraObject = bootstrapCamera.gameObject;
        cameraObject.name = "Player Camera";
        cameraObject.tag = "MainCamera";
        cameraObject.SetActive(true);
        cameraObject.transform.SetParent(playerObject.transform, false);
        cameraObject.transform.localPosition = new Vector3(0f, 1.57f, 0f);
        cameraObject.transform.localRotation = Quaternion.identity;

        Camera camera = bootstrapCamera;
        camera.enabled = true;
        camera.targetTexture = null;
        camera.rect = new Rect(0f, 0f, 1f, 1f);
        camera.targetDisplay = 0;
        camera.clearFlags = CameraClearFlags.Skybox;
        camera.fieldOfView = 92f;
        camera.nearClipPlane = 0.05f;
        camera.farClipPlane = 180f;
        if (cameraObject.GetComponent<AudioListener>() == null)
            cameraObject.AddComponent<AudioListener>();

        player = playerObject.AddComponent<PlayerController>();
        player.Initialize(characterController, camera);

        WeaponSystem weapons = playerObject.AddComponent<WeaponSystem>();
        weapons.Initialize(camera);
        player.SetWeaponSystem(weapons);

        PortalGunController portalGun = playerObject.AddComponent<PortalGunController>();
        portalGun.Initialize(camera, player);
        weapons.SetPortalGun(portalGun);
    }

    private void CreatePickups()
    {
        AddPickup("Health Pack 01", Pickup.PickupType.Health, new Vector3(-4f, 0.65f, -27f), greenMaterial);
        AddPickup("Health Pack 02", Pickup.PickupType.Health, new Vector3(18f, 0.65f, -12f), greenMaterial);
        AddPickup("Health Pack 03", Pickup.PickupType.Health, new Vector3(-19f, 0.65f, 7f), greenMaterial);
        AddPickup("Health Pack 04", Pickup.PickupType.Health, new Vector3(2f, 0.65f, 21f), greenMaterial);
        AddPickup("Health Pack 05", Pickup.PickupType.Health, new Vector3(35f, 0.65f, 19f), greenMaterial);

        AddPickup("Ammo Bag 01", Pickup.PickupType.Ammo, new Vector3(10f, 0.55f, -30f), yellowMaterial);
        AddPickup("Ammo Bag 02", Pickup.PickupType.Ammo, new Vector3(-34f, 0.55f, 26f), yellowMaterial);
        AddPickup("Ammo Bag 03", Pickup.PickupType.Ammo, new Vector3(33f, 0.55f, 2f), yellowMaterial);
        AddPickup("Ammo Bag 04", Pickup.PickupType.Ammo, new Vector3(-2f, 0.55f, 39f), yellowMaterial);

        AddPickup("Grenade Bag 01", Pickup.PickupType.Grenades, new Vector3(-12f, 0.55f, -2f), redMaterial);
        AddPickup("Grenade Bag 02", Pickup.PickupType.Grenades, new Vector3(22f, 0.55f, 36f), redMaterial);
        AddPickup("Grenade Bag 03", Pickup.PickupType.Grenades, new Vector3(-36f, 0.55f, -13f), redMaterial);
    }

    private void AddPickup(string objectName, Pickup.PickupType type, Vector3 position, Material material)
    {
        GameObject pickupObject = new GameObject(objectName);
        pickupObject.transform.position = position;
        pickupObject.transform.SetParent(transform);

        if (type == Pickup.PickupType.Ammo)
        {
            CreateSmallAmmoBagVisual(pickupObject.transform, material);
        }
        else
        {
            string modelPath = type == Pickup.PickupType.Health ? "Models/Props/HealthPack" : "Models/Props/Grenade";
            GameObject visual = ModelLibrary.Spawn(modelPath, pickupObject.transform, Vector3.zero, Quaternion.identity, Vector3.one * 0.42f);
            if (visual == null)
            {
                GameObject fallback = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                fallback.name = "Pickup Visual Fallback";
                fallback.transform.SetParent(pickupObject.transform, false);
                fallback.transform.localScale = Vector3.one * 0.48f;
                fallback.GetComponent<Renderer>().sharedMaterial = material;
                Collider fallbackCollider = fallback.GetComponent<Collider>();
                if (fallbackCollider != null) Destroy(fallbackCollider);
            }
        }

        string label = type == Pickup.PickupType.Health ? "МЕДАПТЕЧКА" :
            (type == Pickup.PickupType.Ammo ? "БОЕПРИПАСЫ" : "ГРАНАТЫ");
        Color labelColor = type == Pickup.PickupType.Health ? new Color(0.16f, 0.9f, 0.48f) :
            (type == Pickup.PickupType.Ammo ? new Color(1f, 0.72f, 0.12f) : new Color(1f, 0.2f, 0.18f));
        AddPickupLabel(pickupObject.transform, label, labelColor, new Vector3(0f, 0.58f, 0f));

        Pickup pickup = pickupObject.AddComponent<Pickup>();
        pickup.Initialize(type, player);
    }

    private void CreateSmallAmmoBagVisual(Transform parent, Material fallbackMaterial)
    {
        Material canvas = MakeMaterial(new Color(0.22f, 0.28f, 0.17f));
        Material strap = MakeMaterial(new Color(0.08f, 0.095f, 0.07f));
        Material patch = MakeMaterial(new Color(1f, 0.67f, 0.08f), true);

        CreatePickupPart(parent, "Ammo Bag Body", PrimitiveType.Sphere,
            new Vector3(0f, 0f, 0f), new Vector3(0.48f, 0.25f, 0.34f), canvas != null ? canvas : fallbackMaterial);
        CreatePickupPart(parent, "Ammo Bag Top Flap", PrimitiveType.Cube,
            new Vector3(0f, 0.105f, 0.015f), new Vector3(0.34f, 0.055f, 0.26f), canvas != null ? canvas : fallbackMaterial);
        CreatePickupPart(parent, "Ammo Bag Front Strap", PrimitiveType.Cube,
            new Vector3(0f, 0.012f, 0.175f), new Vector3(0.055f, 0.23f, 0.025f), strap);
        CreatePickupPart(parent, "Ammo Bag Handle", PrimitiveType.Cube,
            new Vector3(0f, 0.17f, -0.02f), new Vector3(0.18f, 0.035f, 0.075f), strap);
        CreatePickupPart(parent, "Ammo Bag ID Patch", PrimitiveType.Cube,
            new Vector3(0.075f, 0.045f, 0.195f), new Vector3(0.09f, 0.065f, 0.018f), patch);
    }

    private void CreatePickupPart(Transform parent, string partName, PrimitiveType type,
        Vector3 localPosition, Vector3 localScale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = partName;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;
        Renderer renderer = part.GetComponent<Renderer>();
        if (renderer != null && material != null) renderer.sharedMaterial = material;
        Collider collider = part.GetComponent<Collider>();
        if (collider != null) Destroy(collider);
    }

    private void AddPickupLabel(Transform parent, string label, Color accent, Vector3 localPosition)
    {
        GameObject labelRoot = new GameObject(label + " Label");
        Vector3 labelWorldPosition = parent.TransformPoint(localPosition);
        // Keep signage at a readable world size even when the imported crate model
        // has a non-unit scale or a rotated parent transform.
        labelRoot.transform.SetParent(parent, false);
        labelRoot.transform.position = labelWorldPosition;
        labelRoot.transform.rotation = Quaternion.identity;
        Vector3 parentScale = parent.lossyScale;
        labelRoot.transform.localScale = new Vector3(
            1f / Mathf.Max(0.001f, Mathf.Abs(parentScale.x)),
            1f / Mathf.Max(0.001f, Mathf.Abs(parentScale.y)),
            1f / Mathf.Max(0.001f, Mathf.Abs(parentScale.z)));

        GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plate.name = "Label Backplate";
        plate.transform.SetParent(labelRoot.transform, false);
        plate.transform.localPosition = Vector3.zero;
        plate.transform.localScale = new Vector3(label.Length > 10 ? 1.35f : 1.05f, 0.19f, 0.035f);
        Renderer plateRenderer = plate.GetComponent<Renderer>();
        plateRenderer.sharedMaterial = MakeMaterial(new Color(0.025f, 0.04f, 0.055f));
        Collider plateCollider = plate.GetComponent<Collider>();
        if (plateCollider != null) Destroy(plateCollider);

        GameObject accentBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        accentBar.name = "Label Accent Bar";
        accentBar.transform.SetParent(labelRoot.transform, false);
        accentBar.transform.localPosition = new Vector3(0f, -0.105f, 0.006f);
        accentBar.transform.localScale = new Vector3(label.Length > 10 ? 1.35f : 1.05f, 0.016f, 0.045f);
        accentBar.GetComponent<Renderer>().sharedMaterial = MakeMaterial(accent, true);
        Collider accentCollider = accentBar.GetComponent<Collider>();
        if (accentCollider != null) Destroy(accentCollider);

        GameObject textObject = new GameObject("Label Text");
        textObject.transform.SetParent(labelRoot.transform, false);
        // TextMesh's readable face is on local -Z; place glyphs on the front side
        // of the backplate so the billboard can face the camera without mirroring.
        textObject.transform.localPosition = new Vector3(0f, 0f, -0.035f);
        TextMesh text = textObject.AddComponent<TextMesh>();
        Font labelFont = GetPickupLabelFont();
        if (labelFont != null)
        {
            text.font = labelFont;
            text.text = label;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.characterSize = 0.060f;
            text.fontSize = 56;
            text.fontStyle = FontStyle.Bold;
            text.color = accent;
            text.richText = false;
            MeshRenderer textRenderer = textObject.GetComponent<MeshRenderer>();
            if (textRenderer != null)
            {
                textRenderer.sharedMaterial = labelFont.material;
                textRenderer.sortingOrder = 20;
            }
        }
        else
        {
            // Signage is optional. A missing system font must never abort scene startup.
            Destroy(textObject);
            if (!pickupFontWarningLogged)
            {
                Debug.LogWarning("Neon Arena: не удалось загрузить шрифт для подписей ящиков. Игровая сцена продолжит запуск без надписей.");
                pickupFontWarningLogged = true;
            }
        }

        labelRoot.AddComponent<WorldPickupLabel>();
    }

    private static Font GetPickupLabelFont()
    {
        if (cachedPickupLabelFont != null)
            return cachedPickupLabelFont;

        // LegacyRuntime.ttf is the supported built-in font resource in this project.
        try
        {
            cachedPickupLabelFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
        catch (System.Exception exception)
        {
            if (!pickupFontWarningLogged)
                Debug.LogWarning("Neon Arena: LegacyRuntime.ttf недоступен: " + exception.Message);
        }

        // Last-resort platform font fallback. Keep this guarded because some
        // headless/build environments may not expose an OS font catalogue.
        if (cachedPickupLabelFont == null)
        {
            try
            {
                cachedPickupLabelFont = Font.CreateDynamicFontFromOSFont("Arial", 64);
            }
            catch (System.Exception exception)
            {
                if (!pickupFontWarningLogged)
                    Debug.LogWarning("Neon Arena: системный шрифт Arial недоступен: " + exception.Message);
            }
        }

        return cachedPickupLabelFont;
    }

    public void SpawnEnemies()
    {
        if (ProjectileRoot != null)
        {
            ProjectileRoot.gameObject.SetActive(false);
            Destroy(ProjectileRoot.gameObject);
        }
        ProjectileRoot = new GameObject("Active Projectiles").transform;
        ProjectileRoot.SetParent(transform, false);

        if (enemyRoot != null)
        {
            enemyRoot.gameObject.SetActive(false);
            Destroy(enemyRoot.gameObject);
        }

        enemies.Clear();
        enemyRoot = new GameObject(currentLevel == 1 ? "Level 1 - Assault Squad" : "Level 2 - Jetpack Snipers").transform;
        enemyRoot.SetParent(transform, false);
        enemyRoot.localPosition = Vector3.zero;
        enemyRoot.localRotation = Quaternion.identity;
        enemyRoot.localScale = Vector3.one;

        if (currentLevel == 1)
        {
            // Level one is a ground-combat introduction: exactly five riflemen.
            Vector3[] soldierPositions =
            {
                new Vector3(-34f, 0f, -13f),
                new Vector3(34f, 0f, -13f),
                new Vector3(-20f, 0f, 18f),
                new Vector3(20f, 0f, 18f),
                new Vector3(0f, 0f, 12f)
            };
            for (int i = 0; i < soldierPositions.Length; i++)
                CreateEnemy("Assault Soldier " + (i + 1), soldierPositions[i], "Models/Enemies/BasicSoldier", false);
        }
        else
        {
            // Level two contains only the three supplied jetpack snipers.
            Vector3[] sniperPositions =
            {
                new Vector3(LevelTwoOffsetX - 23f, 4.2f, 4f),
                new Vector3(LevelTwoOffsetX + 23f, 5.2f, 37f),
                new Vector3(LevelTwoOffsetX, 7.2f, 68f)
            };
            for (int i = 0; i < sniperPositions.Length; i++)
                CreateEnemy("Jetpack Sniper " + (i + 1), sniperPositions[i], "Models/Enemies/JetpackSniper", true);
        }
    }

    private void CreateEnemy(string enemyName, Vector3 position, string modelPath, bool jetpackSniper)
    {
        GameObject enemy = new GameObject(enemyName);
        enemy.transform.SetParent(enemyRoot, true);
        enemy.layer = 9;
        enemy.transform.position = position;

        CharacterController enemyController = enemy.AddComponent<CharacterController>();
        enemyController.height = 1.9f;
        enemyController.radius = jetpackSniper ? 0.45f : 0.53f;
        enemyController.center = new Vector3(0f, 0.95f, 0f);
        enemyController.stepOffset = 0.3f;
        enemyController.slopeLimit = 48f;
        enemyController.skinWidth = 0.025f;
        enemyController.minMoveDistance = 0f;
        enemyController.detectCollisions = true;
        enemyController.enableOverlapRecovery = true;

        GameObject model = ModelLibrary.Spawn(modelPath, enemy.transform,
            Vector3.zero, Quaternion.identity, Vector3.one);

        if (model != null)
        {
            SetLayerRecursively(model.transform, 9);
        }
        else
        {
            GameObject fallback = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            fallback.name = "Enemy fallback mesh";
            fallback.transform.SetParent(enemy.transform, false);
            fallback.transform.localPosition = Vector3.zero;
            fallback.transform.localScale = new Vector3(0.72f, 0.95f, 0.72f);
            Renderer fallbackRenderer = fallback.GetComponent<Renderer>();
            if (fallbackRenderer != null)
                fallbackRenderer.sharedMaterial = redMaterial;

            Collider fallbackCollider = fallback.GetComponent<Collider>();
            if (fallbackCollider != null)
                Destroy(fallbackCollider);
            fallback.layer = 9;
            model = fallback;
        }

        Physics.SyncTransforms();
        EnemyAI enemyAI = enemy.AddComponent<EnemyAI>();
        enemyAI.Initialize(player, enemyController, jetpackSniper);
        enemyAI.SetVisualModel(model);
        enemyAI.SetCombatActive(false);
        enemies.Add(enemyAI);
    }

    private void SetLayerRecursively(Transform root, int layer)
    {
        if (root == null)
            return;

        root.gameObject.layer = layer;
        for (int i = 0; i < root.childCount; i++)
            SetLayerRecursively(root.GetChild(i), layer);
    }

    public void ActivateArena()
    {
        if (combatActive)
            return;

        combatActive = true;
        if (entryDoor != null)
            entryDoor.CloseDoor();

        for (int i = 0; i < enemies.Count; i++)
        {
            if (enemies[i] != null)
                enemies[i].SetCombatActive(true);
        }

        if (gameManager != null)
            gameManager.OnArenaEntered();
    }

    public void OnEnemyDefeated(EnemyAI enemy)
    {
        enemies.Remove(enemy);
        if (!combatActive || enemies.Count > 0 || exitUnlocked)
            return;

        exitUnlocked = true;
        if (currentLevel == 1)
        {
            if (exitDoor != null)
                exitDoor.OpenDoor();
            if (levelOnePortalRoot != null)
                levelOnePortalRoot.SetActive(true);
            if (gameManager != null)
                gameManager.OnArenaCleared();
        }
        else
        {
            if (levelTwoExitDoor != null)
                levelTwoExitDoor.OpenDoor();
            if (gameManager != null)
                gameManager.OnArenaCleared();
        }
    }

    public void EnterSecondLevel()
    {
        if (currentLevel != 1 || !exitUnlocked || player == null || levelTwoRoot == null)
            return;

        currentLevel = 2;
        combatActive = true;
        exitUnlocked = false;

        if (levelOnePortalRoot != null)
            levelOnePortalRoot.SetActive(false);
        if (levelTwoRoot != null)
            levelTwoRoot.gameObject.SetActive(true);

        PortalGunController portalGun = player.GetComponent<PortalGunController>();
        if (portalGun != null)
            portalGun.ClearPortals();

        player.TeleportToLevel(new Vector3(LevelTwoOffsetX, 0.05f, -31f), Quaternion.identity);
        SpawnEnemies();
        for (int i = 0; i < enemies.Count; i++)
        {
            if (enemies[i] != null)
                enemies[i].SetCombatActive(true);
        }

        if (gameManager != null)
            gameManager.OnSecondLevelEntered();
        Physics.SyncTransforms();
        Debug.Log("Neon Arena: переход на уровень 2 — реакторный цех. Активированы 3 джетпак-бойца.");
    }

    public void CompleteLevel()
    {
        if (currentLevel == 2 && exitUnlocked && gameManager != null)
            gameManager.OnLevelCompleted();
    }

    public void RestartArena()
    {
        currentLevel = 1;
        combatActive = false;
        exitUnlocked = false;

        if (levelTwoRoot != null)
            levelTwoRoot.gameObject.SetActive(false);
        if (levelOnePortalRoot != null)
            levelOnePortalRoot.SetActive(false);
        if (levelTwoPortalTrigger != null)
            levelTwoPortalTrigger.ResetTrigger();
        if (levelTwoExitDoor != null)
            levelTwoExitDoor.ResetDoor(false);
        if (entryDoor != null)
            entryDoor.ResetDoor(false);
        if (exitDoor != null)
            exitDoor.ResetDoor(false);
        if (entryTrigger != null)
            entryTrigger.ResetTrigger();
        if (exitTrigger != null)
            exitTrigger.ResetTrigger();
        if (levelTwoExitTrigger != null)
            levelTwoExitTrigger.ResetTrigger();

        SpawnEnemies();
    }

}
