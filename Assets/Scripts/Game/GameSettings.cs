using UnityEngine;

public static class GameSettings
{
    public const string Music = "Settings.Music";
    public const string Sound = "Settings.Sound";
    public const string Vibrate = "Settings.Vibrate";

    public static bool Enabled(string key) => PlayerPrefs.GetInt(key, 1) != 0;

    internal static void Set(string key, bool enabled)
    {
        PlayerPrefs.SetInt(key, enabled ? 1 : 0);
        PlayerPrefs.Save();
    }
}
