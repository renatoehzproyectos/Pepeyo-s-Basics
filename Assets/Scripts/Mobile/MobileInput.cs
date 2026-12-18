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

    // ---- Settings: taken from the game's OWN options menus (no extra UI) -------------------
    /// <summary>Touch look speed, driven by the existing "Turn Sensitivity" slider (0.1 - 10).</summary>
    public static float LookSensitivity
    {
        get
        {
            float m = PlayerPrefs.GetFloat("MouseSensitivity", 5f);
            return Mathf.Lerp(0.3f, 1.5f, Mathf.InverseLerp(0.1f, 10f, m));
        }
    }

    /// <summary>Button size, driven by the existing "UI Size" menu (UiSize pref 0-4).</summary>
    public static float UiScale
    {
        get
        {
            switch (PlayerPrefs.GetInt("UiSize", 0))
            {
                case 1: return 1.3f;   // XLarge
                case 2: return 1.15f;  // Large
                case 4: return 0.85f;  // Small
                default: return 1f;    // Auto / Medium
            }
        }
    }

    public static bool LeftHanded { get { return false; } }
    public static bool TapToInteract { get { return true; } }
    public static bool Vibration { get { return true; } }
}
