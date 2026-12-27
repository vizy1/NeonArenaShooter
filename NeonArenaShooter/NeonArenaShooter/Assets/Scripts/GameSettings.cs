using UnityEngine;

// A deliberately small settings holder. PlayerPrefs keeps the choices between launches.
public static class GameSettings
{
    public static float MasterVolume = 0.85f;
    public static float EffectsVolume = 0.85f;
    public static float MouseSensitivity = 2.2f;
    public static bool InvertMouseY = false;

    private static bool loaded;

    public static void Load()
    {
        if (loaded)
            return;

        MasterVolume = PlayerPrefs.GetFloat("NA_MasterVolume", 0.85f);
        EffectsVolume = PlayerPrefs.GetFloat("NA_EffectsVolume", 0.85f);
        MouseSensitivity = PlayerPrefs.GetFloat("NA_MouseSensitivity", 2.2f);
        InvertMouseY = PlayerPrefs.GetInt("NA_InvertMouseY", 0) == 1;
        loaded = true;
        AudioListener.volume = MasterVolume;
    }

    public static void Save()
    {
        PlayerPrefs.SetFloat("NA_MasterVolume", MasterVolume);
        PlayerPrefs.SetFloat("NA_EffectsVolume", EffectsVolume);
        PlayerPrefs.SetFloat("NA_MouseSensitivity", MouseSensitivity);
        PlayerPrefs.SetInt("NA_InvertMouseY", InvertMouseY ? 1 : 0);
        PlayerPrefs.Save();
        AudioListener.volume = MasterVolume;
    }
}
