using UnityEngine;

/// <summary>
/// Device vibration. Stateless apart from the player's setting, so it needs no scene object and works
/// the same in the menu and in a run. Light pulses are short so coin pickups do not buzz the phone.
/// </summary>
public static class Haptics
{
    public const long LightMs = 25;
    public const long MediumMs = 60;
    public const long HeavyMs = 160;

    private static bool settingLoaded;
    private static bool enabled = true;

#if UNITY_ANDROID && !UNITY_EDITOR
    private static AndroidJavaObject vibrator;
    private static int sdkInt;
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        settingLoaded = false;
        enabled = true;
    }

    public static bool Enabled
    {
        get
        {
            if (!settingLoaded)
            {
                enabled = SettingsManager.IsVibrationEnabled();
                settingLoaded = true;
            }
            return enabled;
        }
    }

    /// <summary>Called by the settings screen when the player toggles vibration.</summary>
    public static void SetEnabled(bool value)
    {
        enabled = value;
        settingLoaded = true;
    }

    public static void Light() => Vibrate(LightMs);
    public static void Medium() => Vibrate(MediumMs);
    public static void Heavy() => Vibrate(HeavyMs);

    /// <summary>Two quick pulses for special events.</summary>
    public static void Double() => Pattern(new long[] { 0, LightMs, 90, LightMs });

    private static void Vibrate(long milliseconds)
    {
        if (!Enabled)
            return;

#if UNITY_ANDROID && !UNITY_EDITOR
        if (!EnsureVibrator())
            return;
        if (sdkInt >= 26)
        {
            using (var effectClass = new AndroidJavaClass("android.os.VibrationEffect"))
            using (AndroidJavaObject effect = effectClass.CallStatic<AndroidJavaObject>("createOneShot", milliseconds, -1))
                vibrator.Call("vibrate", effect);
        }
        else
        {
            vibrator.Call("vibrate", milliseconds);
        }
#elif UNITY_IOS && !UNITY_EDITOR
        Handheld.Vibrate();
#endif
    }

    private static void Pattern(long[] timings)
    {
        if (!Enabled)
            return;

#if UNITY_ANDROID && !UNITY_EDITOR
        if (!EnsureVibrator())
            return;
        if (sdkInt >= 26)
        {
            using (var effectClass = new AndroidJavaClass("android.os.VibrationEffect"))
            using (AndroidJavaObject effect = effectClass.CallStatic<AndroidJavaObject>("createWaveform", timings, -1))
                vibrator.Call("vibrate", effect);
        }
        else
        {
            vibrator.Call("vibrate", timings, -1);
        }
#elif UNITY_IOS && !UNITY_EDITOR
        Handheld.Vibrate();
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static bool EnsureVibrator()
    {
        if (vibrator != null)
            return true;

        using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
        using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");

        using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
            sdkInt = version.GetStatic<int>("SDK_INT");

        return vibrator != null;
    }
#endif
}
