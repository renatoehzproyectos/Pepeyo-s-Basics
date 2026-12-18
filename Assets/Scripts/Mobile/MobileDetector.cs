using UnityEngine;

/// <summary>
/// Central place to detect whether we should use mobile/touch controls.
/// Works for WebGL, Android, iOS and Unity Editor (with touch simulation).
/// </summary>
public static class MobileDetector
{
    private static bool? _isMobile;

    public static bool IsMobile
    {
        get
        {
            if (_isMobile.HasValue)
                return _isMobile.Value;

#if UNITY_ANDROID || UNITY_IOS
            _isMobile = true;
#elif UNITY_WEBGL && !UNITY_EDITOR
            _isMobile = Application.isMobilePlatform
                     || SystemInfo.deviceType == DeviceType.Handheld
                     || (Input.touchSupported && Input.multiTouchEnabled);
#else
            if (PlayerPrefs.GetInt("ForceMobileControls", 0) == 1)
                _isMobile = true;
            else
                _isMobile = Application.isMobilePlatform
                         || SystemInfo.deviceType == DeviceType.Handheld
                         || (Input.touchSupported && Input.touchCount > 0);
#endif
            return _isMobile.Value;
        }
    }

    public static void Force(bool mobile)
    {
        _isMobile = mobile;
        PlayerPrefs.SetInt("ForceMobileControls", mobile ? 1 : 0);
        PlayerPrefs.Save();
    }

    public static void ResetCache()
    {
        _isMobile = null;
    }
}
