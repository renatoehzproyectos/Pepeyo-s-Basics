using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

/// <summary>
/// Central place for touch / mobile support:
///  * decides whether the on-screen touch UI should be active,
///  * carries the per-frame virtual stick + look values that gameplay scripts read,
///  * provides the "aim ray" used by interactions (screen centre, or the exact tapped point),
///  * stores the touch-control preferences.
///
/// Detection order:  URL override (?mobile=1 / ?mobile=0)  ->  Editor simulation toggle
///                   ->  browser touch-device check (WebGL) / Application.isMobilePlatform
///                   ->  automatically enabled the first time a real touch is seen.
/// </summary>
public static class MobileInput
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern int PepeyoIsTouchDevice();
    [DllImport("__Internal")] private static extern void PepeyoVibrate(int milliseconds);
#endif

    // ---- Preference keys -----------------------------------------------------------------
    public const string PrefLookSens = "Pepeyo.TouchLookSens";
    public const string PrefUiScale = "Pepeyo.TouchUiScale";
    public const string PrefLeftHanded = "Pepeyo.TouchLeftHanded";
    public const string PrefTapInteract = "Pepeyo.TouchTapInteract";
    public const string PrefVibrate = "Pepeyo.TouchVibrate";
    public const string EditorSimulateKey = "Pepeyo.SimulateMobile";

    // ---- State ---------------------------------------------------------------------------
    /// <summary>True when the on-screen touch controls should be used.</summary>
    public static bool Enabled { get; private set; }

    /// <summary>True when the URL explicitly said ?mobile=0 (never auto-enable).</summary>
    private static bool forcedOff;

    /// <summary>Virtual joystick, x = strafe, y = forward. Zero when not touched.</summary>
    public static Vector2 Move;

    public static bool StickActive
    {
        get { return Move.sqrMagnitude > 0.0001f; }
    }

    private static float lookYaw;
    private static Vector2 aimPoint;
    private static float aimTime = -10f;

    // ---- Init / detection ----------------------------------------------------------------
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        Move = Vector2.zero;
        lookYaw = 0f;
        aimTime = -10f;
        forcedOff = false;
        Enabled = Detect();
    }

    private static bool Detect()
    {
        int flag = ReadUrlFlag(Application.absoluteURL);
        if (flag == 1) return true;
        if (flag == 0)
        {
            forcedOff = true;
            return false;
        }

#if UNITY_EDITOR
        return UnityEditor.EditorPrefs.GetBool(EditorSimulateKey, false);
#elif UNITY_WEBGL
        bool touch = false;
        try { touch = PepeyoIsTouchDevice() == 1; } catch (System.Exception) { }
        return Application.isMobilePlatform || touch;
#else
        return Application.isMobilePlatform;
#endif
    }

    /// <summary>Reads ?mobile=1 / ?mobile=0 (also touch=1/0) from the page URL. -1 = not specified.</summary>
    private static int ReadUrlFlag(string url)
    {
        if (string.IsNullOrEmpty(url)) return -1;
        int hash = url.IndexOf('#');
        if (hash >= 0) url = url.Substring(0, hash);
        int q = url.IndexOf('?');
        if (q < 0 || q == url.Length - 1) return -1;

        string[] pairs = url.Substring(q + 1).Split('&');
        for (int i = 0; i < pairs.Length; i++)
        {
            string[] kv = pairs[i].Split('=');
            if (kv.Length != 2) continue;
            string key = kv[0].ToLowerInvariant();
            if (key != "mobile" && key != "touch") continue;
            string val = kv[1].ToLowerInvariant();
            if (val == "1" || val == "true" || val == "on") return 1;
            if (val == "0" || val == "false" || val == "off") return 0;
        }
        return -1;
    }

    /// <summary>Called by MobileControls the first time a real touch is seen on a "desktop" device.</summary>
    public static void NotifyTouchSeen()
    {
        if (!Enabled && !forcedOff)
        {
            Enabled = true;
        }
    }

    // ---- Look ----------------------------------------------------------------------------
    public static void AddLookYaw(float degrees)
    {
        lookYaw += degrees;
    }

    /// <summary>Degrees of yaw accumulated from touch dragging since the last call.</summary>
    public static float ConsumeLookYaw()
    {
        float v = lookYaw;
        lookYaw = 0f;
        return v;
    }

    // ---- Aiming --------------------------------------------------------------------------
    /// <summary>Aim the next interaction at an exact screen point (tap-to-interact).</summary>
    public static void SetAimTap(Vector2 screenPosition)
    {
        aimPoint = screenPosition;
        aimTime = Time.unscaledTime;
    }

    /// <summary>Aim the next interaction at the screen centre (reticle / buttons).</summary>
    public static void SetAimCenter()
    {
        aimTime = -10f;
    }

    /// <summary>
    /// Ray used by every interaction script. On desktop this is always the screen centre
    /// (unchanged behaviour). On touch devices a tap aims at the tapped point for a few frames.
    /// </summary>
    public static Ray AimRay(Camera cam)
    {
        if (Enabled && Time.unscaledTime - aimTime < 0.25f)
        {
            return cam.ScreenPointToRay(new Vector3(aimPoint.x, aimPoint.y, 0f));
        }
        return cam.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f, 0f));
    }

    // ---- Haptics -------------------------------------------------------------------------
    public static void Vibrate(int milliseconds)
    {
        if (!Enabled || !Vibration) return;
#if UNITY_WEBGL && !UNITY_EDITOR
        try { PepeyoVibrate(milliseconds); } catch (System.Exception) { }
#elif UNITY_ANDROID || UNITY_IOS
        Handheld.Vibrate();
#endif
    }

    // ---- Preferences ---------------------------------------------------------------------
    /// <summary>Multiplier for touch look speed (0.4 - 2.4).</summary>
    public static float LookSensitivity
    {
        get { return Mathf.Clamp(PlayerPrefs.GetFloat(PrefLookSens, 1f), 0.4f, 2.4f); }
        set { PlayerPrefs.SetFloat(PrefLookSens, Mathf.Clamp(value, 0.4f, 2.4f)); }
    }

    /// <summary>Size multiplier for on-screen buttons (0.7 - 1.4).</summary>
    public static float UiScale
    {
        get { return Mathf.Clamp(PlayerPrefs.GetFloat(PrefUiScale, 1f), 0.7f, 1.4f); }
        set { PlayerPrefs.SetFloat(PrefUiScale, Mathf.Clamp(value, 0.7f, 1.4f)); }
    }

    public static bool LeftHanded
    {
        get { return PlayerPrefs.GetInt(PrefLeftHanded, 0) == 1; }
        set { PlayerPrefs.SetInt(PrefLeftHanded, value ? 1 : 0); }
    }

    public static bool TapToInteract
    {
        get { return PlayerPrefs.GetInt(PrefTapInteract, 1) == 1; }
        set { PlayerPrefs.SetInt(PrefTapInteract, value ? 1 : 0); }
    }

    public static bool Vibration
    {
        get { return PlayerPrefs.GetInt(PrefVibrate, 1) == 1; }
        set { PlayerPrefs.SetInt(PrefVibrate, value ? 1 : 0); }
    }
}
