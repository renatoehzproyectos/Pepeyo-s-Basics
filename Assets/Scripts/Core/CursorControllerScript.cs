using UnityEngine;

public class CursorControllerScript : MonoBehaviour
{
    public void LockCursor()
    {
        // Never lock cursor on mobile / touch devices
        if (MobileDetector.IsMobile)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return;
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void UnlockCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}
