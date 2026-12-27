using UnityEngine;

public class ArenaGameManager : MonoBehaviour
{
    public static ArenaGameManager Instance { get; private set; }

    private enum ScreenMode
    {
        MainMenu,
        Playing,
        Paused,
        SettingsFromMain,
        SettingsFromPause,
        Dead,
        LevelComplete
    }

    private ArenaBootstrap arena;
    private PlayerController player;
    private ScreenMode screenMode = ScreenMode.MainMenu;
    private bool slowMotionActive;
    private bool settingsFromPause;
    private string statusMessage = "БЕЗОПАСНАЯ ЗОНА";
    private float statusMessageUntil;

    public bool GameplayActive { get { return screenMode == ScreenMode.Playing && player != null && !player.IsDead; } }

    public void Initialize(ArenaBootstrap bootstrap)
    {
        Instance = this;
        arena = bootstrap;
        GameSettings.Load();
        screenMode = ScreenMode.MainMenu;
        Time.timeScale = 0f;
        Time.fixedDeltaTime = 0.02f;
        ShowCursor();
    }

    public void SetPlayer(PlayerController playerController)
    {
        player = playerController;
    }

    private void Update()
    {
        if (screenMode == ScreenMode.Playing)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
                PauseGame();
            else if (Input.GetKeyDown(KeyCode.T))
                SetSlowMotion(!slowMotionActive);
        }
        else if (screenMode == ScreenMode.Paused && Input.GetKeyDown(KeyCode.Escape))
        {
            ResumeGame();
        }
        else if ((screenMode == ScreenMode.SettingsFromMain || screenMode == ScreenMode.SettingsFromPause) && Input.GetKeyDown(KeyCode.Escape))
        {
            CloseSettings();
        }
        else if (screenMode == ScreenMode.Dead && Input.GetKeyDown(KeyCode.R))
        {
            RespawnPlayer();
        }
        else if (screenMode == ScreenMode.LevelComplete && Input.GetKeyDown(KeyCode.Escape))
        {
            ReturnToMainMenu();
        }
    }

    private void SetSlowMotion(bool active)
    {
        slowMotionActive = active;
        Time.timeScale = active ? 0.32f : 1f;
        Time.fixedDeltaTime = 0.02f * Time.timeScale;
    }

    private void ResumeGame()
    {
        screenMode = ScreenMode.Playing;
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        LockCursor();
    }

    private void PauseGame()
    {
        slowMotionActive = false;
        Time.timeScale = 0f;
        Time.fixedDeltaTime = 0.02f;
        screenMode = ScreenMode.Paused;
        CancelWeaponAim();
        ShowCursor();
    }

    private void CancelWeaponAim()
    {
        if (player == null)
            return;
        WeaponSystem weapons = player.GetComponent<WeaponSystem>();
        if (weapons != null)
            weapons.CancelAltModes();
    }

    public void OnArenaEntered()
    {
        statusMessage = "АРЕНА АКТИВИРОВАНА — ВРАГИ ОБНАРУЖИЛИ ВАС";
        statusMessageUntil = Time.unscaledTime + 5f;
    }

    public void OnArenaCleared()
    {
        if (arena != null && arena.CurrentLevelNumber == 1)
            statusMessage = "ВСЕ СОЛДАТЫ УНИЧТОЖЕНЫ — ПОРТАЛ ВО ВТОРОЙ УРОВЕНЬ ОТКРЫТ";
        else
            statusMessage = "ВСЕ ДЖЕТПАК-БОЙЦЫ УНИЧТОЖЕНЫ — ВЫХОД ОТКРЫТ";
        statusMessageUntil = Time.unscaledTime + 8f;
    }

    public void OnSecondLevelEntered()
    {
        statusMessage = "УРОВЕНЬ 2: РЕАКТОРНЫЙ ЦЕХ — УСТРАНИТЕ ТРЁХ ДЖЕТПАК-БОЙЦОВ";
        statusMessageUntil = Time.unscaledTime + 7f;
    }

    public void OnLevelCompleted()
    {
        slowMotionActive = false;
        Time.timeScale = 0f;
        Time.fixedDeltaTime = 0.02f;
        screenMode = ScreenMode.LevelComplete;
        ShowCursor();
    }

    public void OnPlayerDeath()
    {
        slowMotionActive = false;
        Time.timeScale = 0f;
        Time.fixedDeltaTime = 0.02f;
        screenMode = ScreenMode.Dead;
        ShowCursor();
    }

    public void RespawnPlayer()
    {
        if (player == null || arena == null)
            return;
        slowMotionActive = false;
        arena.RestartArena();
        player.Respawn();
        screenMode = ScreenMode.Playing;
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        LockCursor();
    }

    private void StartGame()
    {
        if (arena == null || player == null)
            return;
        slowMotionActive = false;
        arena.RestartArena();
        player.Respawn();
        screenMode = ScreenMode.Playing;
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        LockCursor();
    }

    private void ReturnToMainMenu()
    {
        slowMotionActive = false;
        Time.timeScale = 0f;
        Time.fixedDeltaTime = 0.02f;
        screenMode = ScreenMode.MainMenu;
        CancelWeaponAim();
        ShowCursor();
    }

    private void OpenSettings(bool fromPause)
    {
        settingsFromPause = fromPause;
        screenMode = fromPause ? ScreenMode.SettingsFromPause : ScreenMode.SettingsFromMain;
        Time.timeScale = 0f;
        ShowCursor();
    }

    private void CloseSettings()
    {
        GameSettings.Save();
        if (settingsFromPause)
        {
            screenMode = ScreenMode.Paused;
            Time.timeScale = 0f;
            ShowCursor();
        }
        else
        {
            screenMode = ScreenMode.MainMenu;
            Time.timeScale = 0f;
            ShowCursor();
        }
    }

    private void ExitGame()
    {
        GameSettings.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
        Debug.Log("Neon Arena: запрос на выход из игры.");
    }

    private void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void ShowCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void OnGUI()
    {
        GUI.skin.label.fontSize = 17;
        GUI.skin.box.fontSize = 17;
        GUI.skin.button.fontSize = 20;

        if (screenMode == ScreenMode.MainMenu)
            DrawMainMenu();
        else if (screenMode == ScreenMode.Paused)
            DrawPauseMenu();
        else if (screenMode == ScreenMode.SettingsFromMain || screenMode == ScreenMode.SettingsFromPause)
            DrawSettingsMenu();
        else if (screenMode == ScreenMode.Dead)
            DrawDeathScreen();
        else if (screenMode == ScreenMode.LevelComplete)
            DrawLevelCompleteScreen();
        else if (screenMode == ScreenMode.Playing)
            DrawHud();
    }

    private void DrawMainMenu()
    {
        DrawBackdrop();
        DrawTitle("NEON ARENA", "FPS-ПРОТОТИП  |  ПРОЙДИТЕ АРЕНУ");
        float x = Screen.width * 0.5f - 155f;
        float y = Screen.height * 0.5f - 10f;
        if (GUI.Button(new Rect(x, y, 310f, 56f), "НАЧАТЬ ИГРУ"))
            StartGame();
        if (GUI.Button(new Rect(x, y + 70f, 310f, 52f), "НАСТРОЙКИ"))
            OpenSettings(false);
        if (GUI.Button(new Rect(x, y + 136f, 310f, 52f), "ВЫЙТИ"))
            ExitGame();
        DrawFooter("WASD — движение   |   SPACE — прыжок   |   C — присесть   |   ЛКМ — огонь   |   ESC — пауза");
    }

    private void DrawPauseMenu()
    {
        DrawBackdrop();
        DrawTitle("ПАУЗА", "АРЕНА ЖДЁТ ВОЗВРАЩЕНИЯ");
        float x = Screen.width * 0.5f - 155f;
        float y = Screen.height * 0.5f - 55f;
        if (GUI.Button(new Rect(x, y, 310f, 54f), "ПРОДОЛЖИТЬ"))
            ResumeGame();
        if (GUI.Button(new Rect(x, y + 65f, 310f, 52f), "НАСТРОЙКИ"))
            OpenSettings(true);
        if (GUI.Button(new Rect(x, y + 128f, 310f, 52f), "В ГЛАВНОЕ МЕНЮ"))
            ReturnToMainMenu();
        if (GUI.Button(new Rect(x, y + 191f, 310f, 52f), "ВЫЙТИ"))
            ExitGame();
    }

    private void DrawSettingsMenu()
    {
        DrawBackdrop();
        float width = Mathf.Min(620f, Screen.width - 40f);
        float height = Mathf.Min(620f, Screen.height - 40f);
        float x = (Screen.width - width) * 0.5f;
        float y = (Screen.height - height) * 0.5f;
        GUI.Box(new Rect(x, y, width, height), "");

        GUIStyle title = new GUIStyle(GUI.skin.label);
        title.fontSize = 30;
        title.fontStyle = FontStyle.Bold;
        title.alignment = TextAnchor.MiddleCenter;
        title.normal.textColor = new Color(0.25f, 0.9f, 1f);
        GUI.Label(new Rect(x + 20f, y + 16f, width - 40f, 45f), "НАСТРОЙКИ", title);

        float left = x + 55f;
        float right = x + width - 55f;
        float lineY = y + 90f;
        GUI.Label(new Rect(left, lineY, 240f, 28f), "ЗВУК");
        lineY += 34f;
        GUI.Label(new Rect(left, lineY, 190f, 25f), "Общая громкость");
        GameSettings.MasterVolume = GUI.HorizontalSlider(new Rect(left + 205f, lineY + 5f, right - left - 255f, 18f), GameSettings.MasterVolume, 0f, 1f);
        GUI.Label(new Rect(right - 45f, lineY, 45f, 25f), Mathf.RoundToInt(GameSettings.MasterVolume * 100f) + "%");
        lineY += 36f;
        GUI.Label(new Rect(left, lineY, 190f, 25f), "Громкость эффектов");
        GameSettings.EffectsVolume = GUI.HorizontalSlider(new Rect(left + 205f, lineY + 5f, right - left - 255f, 18f), GameSettings.EffectsVolume, 0f, 1f);
        GUI.Label(new Rect(right - 45f, lineY, 45f, 25f), Mathf.RoundToInt(GameSettings.EffectsVolume * 100f) + "%");

        lineY += 56f;
        GUI.Label(new Rect(left, lineY, 240f, 28f), "УПРАВЛЕНИЕ");
        lineY += 34f;
        GUI.Label(new Rect(left, lineY, 190f, 25f), "Чувствительность мыши");
        GameSettings.MouseSensitivity = GUI.HorizontalSlider(new Rect(left + 205f, lineY + 5f, right - left - 300f, 18f), GameSettings.MouseSensitivity, 0.5f, 5f);
        GUI.Label(new Rect(right - 85f, lineY, 85f, 25f), GameSettings.MouseSensitivity.ToString("0.0"));
        lineY += 34f;
        GameSettings.InvertMouseY = GUI.Toggle(new Rect(left, lineY, 260f, 26f), GameSettings.InvertMouseY, "Инвертировать ось Y");

        lineY += 42f;
        GUI.Label(new Rect(left, lineY, right - left, 24f), "Клавиши управления:");
        lineY += 25f;
        GUI.Label(new Rect(left, lineY, right - left, 82f), "WASD — движение     SPACE — двойной прыжок\nSHIFT — бег / wall-run     Мышь — обзор\nЛКМ — огонь     ПКМ — альтернативный режим     R — перезарядка");
        lineY += 88f;
        GUI.Label(new Rect(left, lineY, right - left, 32f), "1–6 — смена оружия     C — присесть     6: портальная пушка (ЛКМ/ПКМ)     G — граната     T — время     ESC — пауза");

        if (GUI.Button(new Rect(x + width * 0.5f - 135f, y + height - 66f, 270f, 46f), "НАЗАД"))
            CloseSettings();
        if (GUI.changed)
        {
            AudioListener.volume = GameSettings.MasterVolume;
        }
    }

    private void DrawDeathScreen()
    {
        DrawBackdrop();
        GUIStyle title = new GUIStyle(GUI.skin.label);
        title.alignment = TextAnchor.MiddleCenter;
        title.fontSize = 42;
        title.fontStyle = FontStyle.Bold;
        title.normal.textColor = new Color(1f, 0.22f, 0.2f);
        GUI.Label(new Rect(0f, Screen.height * 0.28f, Screen.width, 70f), "ВЫ ПОГИБЛИ", title);

        GUIStyle subtitle = new GUIStyle(GUI.skin.label);
        subtitle.alignment = TextAnchor.MiddleCenter;
        subtitle.fontSize = 19;
        GUI.Label(new Rect(0f, Screen.height * 0.4f, Screen.width, 44f), "Враги будут восстановлены вместе с вашим возрождением.", subtitle);
        if (GUI.Button(new Rect(Screen.width * 0.5f - 155f, Screen.height * 0.52f, 310f, 56f), "ВОЗРОДИТЬСЯ  [R]"))
            RespawnPlayer();
        if (GUI.Button(new Rect(Screen.width * 0.5f - 155f, Screen.height * 0.52f + 68f, 310f, 50f), "В ГЛАВНОЕ МЕНЮ"))
            ReturnToMainMenu();
    }

    private void DrawLevelCompleteScreen()
    {
        DrawBackdrop();
        GUIStyle title = new GUIStyle(GUI.skin.label);
        title.alignment = TextAnchor.MiddleCenter;
        title.fontSize = 46;
        title.fontStyle = FontStyle.Bold;
        title.normal.textColor = new Color(0.25f, 1f, 0.55f);
        GUI.Label(new Rect(0f, Screen.height * 0.28f, Screen.width, 76f), "УРОВЕНЬ ПРОЙДЕН", title);

        GUIStyle subtitle = new GUIStyle(GUI.skin.label);
        subtitle.alignment = TextAnchor.MiddleCenter;
        subtitle.fontSize = 20;
        subtitle.normal.textColor = new Color(0.82f, 0.92f, 0.9f);
        GUI.Label(new Rect(0f, Screen.height * 0.4f, Screen.width, 42f),
            "Все противники уничтожены. Вы добрались до следующей области.", subtitle);

        float x = Screen.width * 0.5f - 155f;
        float y = Screen.height * 0.55f;
        if (GUI.Button(new Rect(x, y, 310f, 56f), "В ГЛАВНОЕ МЕНЮ"))
            ReturnToMainMenu();
        if (GUI.Button(new Rect(x, y + 68f, 310f, 50f), "ВЫЙТИ"))
            ExitGame();
    }

    private void DrawHud()
    {
        float healthPercent = player.CurrentHealth / player.MaxHealth;
        GUI.Box(new Rect(18f, Screen.height - 92f, 270f, 70f), "");
        GUI.Label(new Rect(32f, Screen.height - 86f, 235f, 25f), "ЗДОРОВЬЕ  " + Mathf.CeilToInt(player.CurrentHealth) + " / " + Mathf.CeilToInt(player.MaxHealth));
        GUI.color = new Color(0.15f, 0.95f, 0.35f);
        GUI.Box(new Rect(32f, Screen.height - 54f, 230f * healthPercent, 15f), "");
        GUI.color = Color.white;

        WeaponSystem weapons = player.GetComponent<WeaponSystem>();
        if (weapons != null)
        {
            GUI.Box(new Rect(Screen.width - 320f, Screen.height - 116f, 300f, 94f), "");
            GUI.Label(new Rect(Screen.width - 304f, Screen.height - 109f, 280f, 25f), weapons.CurrentWeaponName);
            GUI.Label(new Rect(Screen.width - 304f, Screen.height - 80f, 280f, 25f), "Патроны: " + weapons.CurrentAmmoText + "   Гранаты: " + weapons.Grenades);
            GUI.Label(new Rect(Screen.width - 304f, Screen.height - 55f, 280f, 22f), weapons.AlternateFireHint);
        }

        GUI.Label(new Rect(18f, 18f, 430f, 28f), slowMotionActive ? "ЗАМЕДЛЕНИЕ ВРЕМЕНИ: ВКЛ. [T]" : "ЗАМЕДЛЕНИЕ ВРЕМЕНИ: ВЫКЛ. [T]");
        bool insideSafeRoom = player.transform.position.z < -51f;
        string areaState = arena != null && arena.CombatActive
            ? "АРЕНА: БОЙ"
            : (insideSafeRoom ? "БЕЗОПАСНАЯ ЗОНА" : "ВХОД В АРЕНУ — БОЙ ЕЩЁ НЕ АКТИВИРОВАН");
        string levelLabel = arena != null ? ("УРОВЕНЬ " + arena.CurrentLevelNumber + "   |   ") : "";
        GUI.Label(new Rect(18f, 48f, 900f, 25f), levelLabel + areaState + "   |   Враги: " + (arena != null ? arena.AliveEnemyCount : 0) + "   |   [1–6] Оружие   [G] Граната");
        if (!string.IsNullOrEmpty(statusMessage) && Time.unscaledTime < statusMessageUntil)
        {
            GUIStyle messageStyle = new GUIStyle(GUI.skin.label);
            messageStyle.fontSize = 22;
            messageStyle.fontStyle = FontStyle.Bold;
            messageStyle.alignment = TextAnchor.MiddleCenter;
            messageStyle.normal.textColor = new Color(0.35f, 1f, 0.65f);
            GUI.Label(new Rect(0f, 92f, Screen.width, 36f), statusMessage, messageStyle);
        }
        GUI.Label(new Rect(Screen.width - 330f, 18f, 320f, 130f), "WASD — движение\nМышь — обзор / ЛКМ — огонь\nSPACE — двойной прыжок\nC — присесть\nSHIFT в воздухе у стены — wall-run\nR — перезарядка   ПКМ — альт. огонь");
    }

    private void DrawBackdrop()
    {
        GUI.color = new Color(0.015f, 0.025f, 0.045f, 0.94f);
        GUI.Box(new Rect(0f, 0f, Screen.width, Screen.height), "");
        GUI.color = Color.white;
        GUI.color = new Color(0.02f, 0.16f, 0.22f, 0.5f);
        GUI.Box(new Rect(0f, Screen.height * 0.16f, Screen.width, 3f), "");
        GUI.color = Color.white;
    }

    private void DrawTitle(string heading, string subtitle)
    {
        GUIStyle title = new GUIStyle(GUI.skin.label);
        title.fontSize = Mathf.Clamp(Screen.width / 22, 38, 64);
        title.fontStyle = FontStyle.Bold;
        title.alignment = TextAnchor.MiddleCenter;
        title.normal.textColor = new Color(0.2f, 0.91f, 1f);
        GUI.Label(new Rect(0f, Screen.height * 0.19f, Screen.width, 80f), heading, title);

        GUIStyle small = new GUIStyle(GUI.skin.label);
        small.fontSize = 16;
        small.alignment = TextAnchor.MiddleCenter;
        small.normal.textColor = new Color(0.72f, 0.86f, 0.92f);
        GUI.Label(new Rect(0f, Screen.height * 0.19f + 78f, Screen.width, 34f), subtitle, small);
    }

    private void DrawFooter(string text)
    {
        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.alignment = TextAnchor.MiddleCenter;
        style.fontSize = 14;
        style.normal.textColor = new Color(0.6f, 0.72f, 0.78f);
        GUI.Label(new Rect(0f, Screen.height - 42f, Screen.width, 28f), text, style);
    }
}
