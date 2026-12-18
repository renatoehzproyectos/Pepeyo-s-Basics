using UnityEngine;

public class CursorControllerScript : MonoBehaviour
{
	public void LockCursor()
	{
		if (!MobileInput.Enabled) Cursor.lockState = CursorLockMode.Locked; // skipped on touch devices
		Cursor.visible = false;
	}
	public void UnlockCursor()
	{
		if (!MobileInput.Enabled) Cursor.lockState = CursorLockMode.None;
		Cursor.visible = true;
	}
}
