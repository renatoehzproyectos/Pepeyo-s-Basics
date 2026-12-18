using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// Full mobile / touch control scheme for Baldi's Basics style gameplay.
/// - Left virtual joystick: movement
/// - Right-side touch drag: look around
/// - On-screen buttons: Run, Interact, Use Item, Look Behind, Pause, Item slots
/// All actions are fed into InputManager via SimulateKey so the rest of the game stays unchanged.
/// </summary>
public class MobileControls : MonoBehaviour
{
    [Header("UI Roots")]
    public GameObject mobileRoot;
    public GameObject pcRoot;

    [Header("Joystick")]
    public VirtualJoystick moveJoystick;

    [Header("Look")]
    public float lookSensitivity = 3.5f;
    public RectTransform lookArea;

    [Header("Buttons")]
    public Button runButton;
    public Button interactButton;
    public Button useItemButton;
    public Button lookBehindButton;
    public Button pauseButton;
    public Button[] slotButtons = new Button[3];

    [Header("Visual feedback")]
    public Image runButtonImage;
    public Color runActiveColor = new Color(1f, 0.6f, 0.2f, 0.9f);
    public Color runNormalColor = Color.white;

    private bool runHeld;
    private bool lookBehindHeld;
    private int lookFingerId = -1;
    private Vector2 lastLookPos;
    private InputManager inputMgr;
    private PlayerScript player;

    private static readonly KeyCode KeyMoveForward  = KeyCode.W;
    private static readonly KeyCode KeyMoveBackward = KeyCode.S;
    private static readonly KeyCode KeyMoveLeft     = KeyCode.A;
    private static readonly KeyCode KeyMoveRight    = KeyCode.D;
    private static readonly KeyCode KeyRun          = KeyCode.LeftShift;
    private static readonly KeyCode KeyInteract     = KeyCode.Mouse0;
    private static readonly KeyCode KeyUseItem      = KeyCode.Mouse1;
    private static readonly KeyCode KeyLookBehind   = KeyCode.Space;
    private static readonly KeyCode KeyPause        = KeyCode.Escape;
    private static readonly KeyCode[] KeySlots      = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3 };

    private void Awake()
    {
        if (mobileRoot == null) mobileRoot = gameObject;
    }

    private void Start()
    {
        bool mobile = MobileDetector.IsMobile;

        if (mobileRoot != null) mobileRoot.SetActive(mobile);
        if (pcRoot != null) pcRoot.SetActive(!mobile);

        if (!mobile)
        {
            enabled = false;
            return;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        inputMgr = Singleton<InputManager>.Instance;
        player = FindObjectOfType<PlayerScript>();

        WireButtons();
        ApplySafeArea();
    }

    private void WireButtons()
    {
        if (runButton != null)
        {
            var runTrig = runButton.gameObject.GetComponent<EventTrigger>() ?? runButton.gameObject.AddComponent<EventTrigger>();
            AddTrigger(runTrig, EventTriggerType.PointerDown,  _ => { runHeld = true; });
            AddTrigger(runTrig, EventTriggerType.PointerUp,    _ => { runHeld = false; });
            AddTrigger(runTrig, EventTriggerType.PointerExit,  _ => { runHeld = false; });
        }

        if (lookBehindButton != null)
        {
            var lbTrig = lookBehindButton.gameObject.GetComponent<EventTrigger>() ?? lookBehindButton.gameObject.AddComponent<EventTrigger>();
            AddTrigger(lbTrig, EventTriggerType.PointerDown, _ => { lookBehindHeld = true; });
            AddTrigger(lbTrig, EventTriggerType.PointerUp,   _ => { lookBehindHeld = false; });
            AddTrigger(lbTrig, EventTriggerType.PointerExit, _ => { lookBehindHeld = false; });
        }

        if (interactButton != null)
            interactButton.onClick.AddListener(() => SimulateDown(KeyInteract));

        if (useItemButton != null)
            useItemButton.onClick.AddListener(() => SimulateDown(KeyUseItem));

        if (pauseButton != null)
            pauseButton.onClick.AddListener(() => SimulateDown(KeyPause));

        for (int i = 0; i < slotButtons.Length && i < KeySlots.Length; i++)
        {
            int idx = i;
            if (slotButtons[i] != null)
                slotButtons[i].onClick.AddListener(() => SimulateDown(KeySlots[idx]));
        }
    }

    private static void AddTrigger(EventTrigger trigger, EventTriggerType type, System.Action<BaseEventData> action)
    {
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(data => action(data));
        trigger.triggers.Add(entry);
    }

    private void Update()
    {
        if (!MobileDetector.IsMobile || inputMgr == null)
            return;

        if (moveJoystick != null)
        {
            Vector2 dir = moveJoystick.Direction;
            if (dir.y >  0.2f) inputMgr.SimulateKey(KeyMoveForward);
            if (dir.y < -0.2f) inputMgr.SimulateKey(KeyMoveBackward);
            if (dir.x < -0.2f) inputMgr.SimulateKey(KeyMoveLeft);
            if (dir.x >  0.2f) inputMgr.SimulateKey(KeyMoveRight);
        }

        if (runHeld)
        {
            inputMgr.SimulateKey(KeyRun);
            if (runButtonImage != null) runButtonImage.color = runActiveColor;
        }
        else if (runButtonImage != null)
        {
            runButtonImage.color = runNormalColor;
        }

        if (lookBehindHeld)
            inputMgr.SimulateKey(KeyLookBehind);

        HandleTouchLook();
    }

    private void HandleTouchLook()
    {
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch t = Input.GetTouch(i);

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(t.fingerId))
            {
                if (t.fingerId != lookFingerId)
                    continue;
            }

            if (lookArea != null && t.fingerId != lookFingerId)
            {
                if (!RectTransformUtility.RectangleContainsScreenPoint(lookArea, t.position, null))
                    continue;
            }
            else if (lookArea == null && t.fingerId != lookFingerId)
            {
                if (t.position.x < Screen.width * 0.4f)
                    continue;
            }

            if (t.phase == TouchPhase.Began)
            {
                lookFingerId = t.fingerId;
                lastLookPos = t.position;
            }
            else if (t.fingerId == lookFingerId)
            {
                if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
                {
                    Vector2 delta = t.position - lastLookPos;
                    lastLookPos = t.position;

                    if (player != null)
                    {
                        var rot = player.transform.rotation.eulerAngles;
                        rot.y += delta.x * lookSensitivity * 0.1f * Time.timeScale;
                        player.transform.rotation = Quaternion.Euler(rot);
                    }
                }
                else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                {
                    lookFingerId = -1;
                }
            }
        }

#if UNITY_EDITOR
        if (Input.GetMouseButtonDown(0) && EventSystem.current != null && !EventSystem.current.IsPointerOverGameObject())
        {
            lookFingerId = 999;
            lastLookPos = Input.mousePosition;
        }
        else if (lookFingerId == 999 && Input.GetMouseButton(0))
        {
            Vector2 delta = (Vector2)Input.mousePosition - lastLookPos;
            lastLookPos = Input.mousePosition;
            if (player != null)
            {
                var rot = player.transform.rotation.eulerAngles;
                rot.y += delta.x * lookSensitivity * 0.1f * Time.timeScale;
                player.transform.rotation = Quaternion.Euler(rot);
            }
        }
        else if (lookFingerId == 999)
        {
            lookFingerId = -1;
        }
#endif
    }

    private void SimulateDown(KeyCode key)
    {
        if (inputMgr != null)
            inputMgr.SimulateKey(key);
    }

    private void ApplySafeArea()
    {
        if (mobileRoot == null) return;
        var rt = mobileRoot.GetComponent<RectTransform>();
        if (rt == null) return;

        Rect safe = Screen.safeArea;
        Vector2 min = safe.position;
        Vector2 max = safe.position + safe.size;
        min.x /= Screen.width;
        min.y /= Screen.height;
        max.x /= Screen.width;
        max.y /= Screen.height;
        rt.anchorMin = min;
        rt.anchorMax = max;
    }
}
