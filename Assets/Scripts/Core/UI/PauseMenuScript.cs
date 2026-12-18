using UnityEngine;
using UnityEngine.EventSystems;

public class PauseMenuScript : MonoBehaviour
{
    private void Update()
    {
        if (usingJoystick && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
        {
            if (!gc.mouseLocked)
                gc.LockMouse();
        }
        else if (!usingJoystick && gc.mouseLocked)
        {
            gc.UnlockMouse();
        }
    }

    public GameControllerScript gc;

    private bool usingJoystick
    {
        get { return MobileDetector.IsMobile; }
    }
}
