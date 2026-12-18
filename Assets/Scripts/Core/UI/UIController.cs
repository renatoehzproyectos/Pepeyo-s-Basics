using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class UIController : MonoBehaviour
{
    private void Start()
    {
        if (unlockOnStart && !usingJoystick)
        {
            cc.UnlockCursor();
        }
    }

    private void OnEnable()
    {
        if (dummyButtonPC != null)
            dummyButtonPC.Select();
        UpdateControllerType();
    }

    private void Update()
    {
        UpdateControllerType();
    }

    public void SwitchMenu()
    {
        SelectDummy();
        UpdateControllerType();
    }

    private void UpdateControllerType()
    {
        bool joystick = usingJoystick;

        if (!joystickEnabled && joystick)
        {
            joystickEnabled = true;
            if (controlMouse)
                cc.LockCursor();
        }
        else if (joystickEnabled && !joystick)
        {
            joystickEnabled = false;
            if (controlMouse)
                cc.UnlockCursor();
        }
        UIUpdate();
    }

    private void UIUpdate()
    {
        if (!uiControlEnabled) return;

        if (joystickEnabled)
        {
            if (EventSystem.current != null
                && EventSystem.current.currentSelectedGameObject != null
                && EventSystem.current.currentSelectedGameObject.tag != buttonTag
                && firstButton != null)
            {
                firstButton.Select();
                firstButton.OnSelect(null);
            }
        }
        else
        {
            SelectDummy();
        }
    }

    public void EnableControl()  { uiControlEnabled = true; }
    public void DisableControl() { uiControlEnabled = false; }

    private void SelectDummy()
    {
        if (dummyButtonPC != null)
            dummyButtonPC.Select();
    }

    public CursorControllerScript cc;
    private bool joystickEnabled;
    public bool controlMouse;
    public bool unlockOnStart;
    public bool uiControlEnabled;
    public Selectable firstButton;
    public Selectable dummyButtonPC;
    public Selectable dummyButtonElse;
    public string buttonTag;

    public bool usingJoystick
    {
        get
        {
            return MobileDetector.IsMobile;
        }
    }
}
