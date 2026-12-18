using UnityEngine;

/// <summary>
/// Shows either the PC or Mobile menu / HUD root depending on the platform.
/// </summary>
public class PlatformSpecificMenu : MonoBehaviour
{
    public GameObject pC;
    public GameObject mobile;

    private void Start()
    {
        bool isMobile = MobileDetector.IsMobile;

        if (pC != null)
            pC.SetActive(!isMobile);

        if (mobile != null)
            mobile.SetActive(isMobile);
    }
}
