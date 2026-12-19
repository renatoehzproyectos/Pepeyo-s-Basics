using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Runtime touch HUD drawn ONLY with the game's own UI art and font (see MobileUISkin):
///   * movement joystick  (OutlineCircleSolid01_Pixely ring + Stick.png ball)
///   * drag anywhere else to look, tap an object to interact
///   * ACT (hand), ITEM, RUN (toggle), MIRROR (hold to look back), PAUSE buttons
///   * the game's own HUD item slots become tap targets (tap = select, tap selected = use)
/// Settings come from the existing Options menus (Turn Sensitivity, UI Size).
/// </summary>
[DefaultExecutionOrder(-200)]
public class MobileControls : MonoBehaviour
{
    private static MobileControls instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        GameObject go = new GameObject("PepeyoMobileControls");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<MobileControls>();
    }

    // ------------------------------------------------------------------------------------------
    private enum Role { None, Stick, Look, Button }

    private enum Btn { Interact, Use, Run, Back, Jump, Pause, Slot0, Slot1, Slot2, Count }

    private class Pointer
    {
        public int id;
        public Role role;
        public Btn button;
        public Vector2 start;
        public Vector2 last;
        public float startTime;
        public float moved;
        public bool seen;
        public float lastSeen;
    }

    private class TouchButton
    {
        public Btn id;
        public RectTransform rect;
        public RawImage ring;
        public RawImage icon;
        public Text label;
        public bool visible = true;
        public bool pressed;
    }

    private const float Margin = 18f;
    private const float StickRadius = 52f;
    private const float StickDeadzone = 0.12f;
    private const float LookDegreesPerScreenHeight = 140f;
    private const float TapMaxSeconds = 0.30f;
    private const float TapMaxMoveUnits = 12f;
    private const int OverlaySortOrder = 1000;

    private GameControllerScript gc;
    private PlayerScript player;
    private PlayerMovement simplePlayer;
    private bool sceneRefsDirty = true;

    private bool built;
    private MobileUISkin skin;
    private Canvas canvas;
    private CanvasScaler scaler;
    private RectTransform safeRoot;
    private GameObject hudRoot;
    private RectTransform stickBase;
    private RectTransform stickKnob;
    private RawImage stickBaseImage;
    private RawImage stickKnobImage;
    private readonly TouchButton[] buttons = new TouchButton[(int)Btn.Count];
    private GameObject rotatePanel;
    private Rect lastSafeArea;
    private Vector2Int lastScreenSize;
    private float lastUiScale;
    private readonly Vector3[] corners = new Vector3[4];

    private readonly Dictionary<int, Pointer> pointers = new Dictionary<int, Pointer>();
    private readonly List<int> staleIds = new List<int>();
    private bool touchEverSeen;
    private int stickFinger = int.MinValue;
    private int lookFinger = int.MinValue;
    private Vector2 stickCenterScreen;
    private bool runLatched;
    private float jumpHoldUntil;
    private bool hudShown;
    private bool pausedByGuard;

    // ==========================================================================================
    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (instance == this) instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        sceneRefsDirty = true;
        pausedByGuard = false;
        ReleaseAll();
        if (MobileInput.Enabled) AdaptMenus();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) AutoPause();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) AutoPause();
    }

    private void AutoPause()
    {
        if (Pepeyo.Modding.MapEditorSession.Active) return;
        if (!MobileInput.Enabled) return;
        ReleaseAll();
        RefreshSceneRefs();
        if (gc != null && player != null && !gc.IsPaused && !gc.LearningActive && !player.gameOver)
        {
            gc.PauseGame();
        }
    }

    // ==========================================================================================
    private void Update()
    {
        if (Pepeyo.Modding.MapEditorSession.Active) //the Map Editor draws its own touch UI
        {
            if (built && canvas.gameObject.activeSelf) canvas.gameObject.SetActive(false);
            return;
        }
        if (!MobileInput.Enabled)
        {
            if (Input.touchCount > 0)
            {
                MobileInput.NotifyTouchSeen();
                if (MobileInput.Enabled) AdaptMenus();
            }
            if (!MobileInput.Enabled)
            {
                if (built && canvas.gameObject.activeSelf) canvas.gameObject.SetActive(false);
                return;
            }
        }

        if (!built) Build();
        if (skin == null) return;
        if (!canvas.gameObject.activeSelf) canvas.gameObject.SetActive(true);

        RefreshSceneRefs();
        ApplySafeAreaAndLayoutIfNeeded();

        bool portrait = Screen.height > Screen.width;
        bool inGameplay = gc != null || simplePlayer != null;
        bool learning = gc != null && gc.LearningActive;
        bool paused = gc != null && gc.IsPaused;
        bool over = player != null && player.gameOver;

        bool needRotate = portrait && inGameplay && !over;
        rotatePanel.SetActive(needRotate);
        if (needRotate && !pausedByGuard && gc != null && player != null && !paused && !learning)
        {
            pausedByGuard = true;
            gc.PauseGame();
        }
        if (!portrait) pausedByGuard = false;

        bool hud = inGameplay && !needRotate && !over && !learning && !paused;
        if (hud != hudShown)
        {
            hudShown = hud;
            hudRoot.SetActive(hud);
            if (!hud) ReleaseAll();
        }

        if (hud)
        {
            PollPointers();
            UpdateButtonStates();
        }
        else
        {
            MobileInput.Move = Vector2.zero;
        }
    }

    // ==========================================================================================
    private void RefreshSceneRefs()
    {
        if (!sceneRefsDirty && (gc != null || simplePlayer != null || Time.frameCount % 60 != 0)) return;
        gc = FindFirstObjectByType<GameControllerScript>();
        player = gc != null ? FindFirstObjectByType<PlayerScript>() : null;
        simplePlayer = gc == null ? FindFirstObjectByType<PlayerMovement>() : null;
        sceneRefsDirty = false;
    }

    /// <summary>Use the game's own mobile menu entries instead of the keyboard-binding screen.</summary>
    private void AdaptMenus()
    {
        GameObject[] all = Resources.FindObjectsOfTypeAll<GameObject>();
        for (int i = 0; i < all.Length; i++)
        {
            GameObject go = all[i];
            if (go == null || !go.scene.IsValid()) continue;
            if (go.name == "ControlsButtonPC") go.SetActive(false);
            else if (go.name == "ControlsButtonMobile") go.SetActive(true);
        }
    }

    // ==========================================================================================
    // Pointer handling
    // ==========================================================================================
    private void PollPointers()
    {
        foreach (KeyValuePair<int, Pointer> kv in pointers) kv.Value.seen = false;

        if (Input.touchCount > 0)
        {
            touchEverSeen = true;
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                HandlePointer(t.fingerId, t.position, t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled);
            }
        }
        else if (!Input.touchSupported || !touchEverSeen)
        {
            // Mouse acts as a single finger (desktop testing / browsers that only emulate the mouse).
            if (Input.GetMouseButtonDown(0)) HandlePointer(-1, Input.mousePosition, false);
            else if (Input.GetMouseButton(0)) HandlePointer(-1, Input.mousePosition, false);
            else if (Input.GetMouseButtonUp(0)) HandlePointer(-1, Input.mousePosition, true);
        }

        // Safety net for lost "ended" events: nothing down -> release now; otherwise grace period.
        bool anyDown = Input.touchCount > 0 || (Input.GetMouseButton(0) && (!Input.touchSupported || !touchEverSeen));
        float now = Time.unscaledTime;
        staleIds.Clear();
        foreach (KeyValuePair<int, Pointer> kv in pointers)
        {
            if (kv.Value.seen) continue;
            if (!anyDown || now - kv.Value.lastSeen > 1.0f) staleIds.Add(kv.Key);
        }
        for (int i = 0; i < staleIds.Count; i++) EndPointer(staleIds[i]);
        staleIds.Clear();
    }

    private void HandlePointer(int id, Vector2 pos, bool ended)
    {
        Pointer p;
        if (!pointers.TryGetValue(id, out p))
        {
            if (ended) return;
            p = BeginPointer(id, pos);
            if (p == null) return;
        }
        p.seen = true;
        p.lastSeen = Time.unscaledTime;

        if (ended)
        {
            p.last = pos;
            EndPointer(id);
            return;
        }

        Vector2 delta = pos - p.last;
        p.last = pos;

        switch (p.role)
        {
            case Role.Stick:
                UpdateStick(pos);
                break;
            case Role.Look:
                p.moved += delta.magnitude;
                if (delta.sqrMagnitude > 0f)
                {
                    float yaw = delta.x / Mathf.Max(1f, Screen.height) * LookDegreesPerScreenHeight * MobileInput.LookSensitivity;
                    MobileInput.AddLookYaw(yaw);
                }
                break;
        }
    }

    private Pointer BeginPointer(int id, Vector2 pos)
    {
        Pointer p = new Pointer();
        p.id = id;
        p.start = pos;
        p.last = pos;
        p.startTime = Time.unscaledTime;
        p.seen = true;
        p.lastSeen = Time.unscaledTime;

        // 1) on-screen buttons
        for (int i = 0; i < buttons.Length; i++)
        {
            TouchButton b = buttons[i];
            if (b == null || !b.visible || b.pressed) continue;
            if (HitButton(b, pos))
            {
                p.role = Role.Button;
                p.button = b.id;
                pointers[id] = p;
                PressButton(b);
                return p;
            }
        }

        // 2) the game's own HUD item slots
        int slot = HitSlot(pos);
        if (slot >= 0)
        {
            p.role = Role.Button;
            p.button = (Btn)((int)Btn.Slot0 + slot);
            pointers[id] = p;
            MobileInput.Vibrate(10);
            OnSlotTapped(slot);
            return p;
        }

        // 3) movement side / look side
        bool inStickZone = pos.x < Screen.width * 0.42f;
        if (inStickZone && stickFinger == int.MinValue)
        {
            p.role = Role.Stick;
            stickFinger = id;
            stickCenterScreen = pos;
            pointers[id] = p;
            UpdateStick(pos);
            return p;
        }

        if (lookFinger == int.MinValue)
        {
            p.role = Role.Look;
            lookFinger = id;
            pointers[id] = p;
            return p;
        }

        return null;
    }

    private void EndPointer(int id)
    {
        Pointer p;
        if (!pointers.TryGetValue(id, out p)) return;
        pointers.Remove(id);

        switch (p.role)
        {
            case Role.Stick:
                stickFinger = int.MinValue;
                MobileInput.Move = Vector2.zero;
                break;
            case Role.Look:
                lookFinger = int.MinValue;
                OnLookReleased(p);
                break;
            case Role.Button:
                ReleaseButton(buttons[(int)p.button]);
                break;
        }
    }

    private void OnLookReleased(Pointer p)
    {
        float scale = canvas != null ? canvas.scaleFactor : 1f;
        bool isTap = p.moved <= TapMaxMoveUnits * scale && Time.unscaledTime - p.startTime <= TapMaxSeconds;
        if (!isTap) return;

        if (player != null && player.jumpRope)
        {
            jumpHoldUntil = Time.unscaledTime + 0.18f; // tap anywhere to skip the rope
            return;
        }

        if (MobileInput.TapToInteract)
        {
            MobileInput.SetAimTap(p.last);
            InputManager.Instance.PressVirtual(InputAction.Interact);
            MobileInput.Vibrate(8);
        }
    }

    private void UpdateStick(Vector2 pos)
    {
        float radiusPx = StickRadius * canvas.scaleFactor * MobileInput.UiScale;
        Vector2 offset = pos - stickCenterScreen;
        float len = offset.magnitude;
        if (len > radiusPx)
        {
            // Floating stick: the base follows the finger so the thumb never runs out of travel.
            Vector2 dir = offset / len;
            stickCenterScreen += dir * (len - radiusPx);
            offset = dir * radiusPx;
            len = radiusPx;
        }

        float mag = radiusPx > 0f ? len / radiusPx : 0f;
        if (mag < StickDeadzone)
        {
            MobileInput.Move = Vector2.zero;
            return;
        }
        float scaled = (mag - StickDeadzone) / (1f - StickDeadzone);
        Vector2 dirN = offset / Mathf.Max(len, 0.0001f);
        MobileInput.Move = dirN * Mathf.Clamp01(scaled);
    }

    // ---- Buttons / slots -----------------------------------------------------------------------
    private bool HitButton(TouchButton b, Vector2 screenPos)
    {
        Vector2 center = b.rect.TransformPoint(b.rect.rect.center);
        float radius = b.rect.rect.width * 0.5f * b.rect.lossyScale.x + 10f * canvas.scaleFactor;
        return (screenPos - center).sqrMagnitude <= radius * radius;
    }

    /// <summary>
    /// The game's own HUD item slots (top-right, tiny) become generous tap targets: each zone is
    /// as wide as the slot pitch and taller than the slot, so thumbs can hit them.
    /// </summary>
    private int HitSlot(Vector2 pos)
    {
        if (gc == null || gc.itemSlot == null) return -1;
        float minHalf = 22f * canvas.scaleFactor;
        float pitch = 0f;
        if (gc.itemSlot.Length > 1 && gc.itemSlot[0] != null && gc.itemSlot[1] != null)
        {
            pitch = Mathf.Abs(gc.itemSlot[0].rectTransform.position.x - gc.itemSlot[1].rectTransform.position.x);
        }
        for (int i = 0; i < gc.itemSlot.Length && i < 3; i++)
        {
            RawImage img = gc.itemSlot[i];
            if (img == null || !img.gameObject.activeInHierarchy) continue;
            img.rectTransform.GetWorldCorners(corners);
            Vector2 c = (corners[0] + corners[2]) * 0.5f;
            float halfW = Mathf.Max(minHalf, Mathf.Max(pitch * 0.5f, (corners[2].x - corners[0].x) * 0.5f));
            float halfH = Mathf.Max(minHalf, (corners[2].y - corners[0].y) * 1.1f);
            if (Mathf.Abs(pos.x - c.x) <= halfW && Mathf.Abs(pos.y - c.y) <= halfH) return i;
        }
        return -1;
    }

    private void PressButton(TouchButton b)
    {
        b.pressed = true;
        InputManager im = InputManager.Instance;
        MobileInput.Vibrate(10);
        switch (b.id)
        {
            case Btn.Interact:
                MobileInput.SetAimCenter();
                im.SetVirtualHeld(InputAction.Interact, true);
                break;
            case Btn.Use:
                MobileInput.SetAimCenter();
                im.PressVirtual(InputAction.UseItem);
                break;
            case Btn.Run:
                runLatched = !runLatched;
                im.SetVirtualHeld(InputAction.Run, runLatched);
                break;
            case Btn.Back:
                im.SetVirtualHeld(InputAction.LookBehind, true);
                break;
            case Btn.Jump:
                im.SetVirtualHeld(InputAction.Jump, true);
                break;
            case Btn.Pause:
                im.PressVirtual(InputAction.PauseOrCancel);
                break;
        }
    }

    private void ReleaseButton(TouchButton b)
    {
        if (b == null) return;
        b.pressed = false;
        InputManager im = InputManager.Instance;
        switch (b.id)
        {
            case Btn.Interact: im.SetVirtualHeld(InputAction.Interact, false); break;
            case Btn.Back: im.SetVirtualHeld(InputAction.LookBehind, false); break;
            case Btn.Jump: im.SetVirtualHeld(InputAction.Jump, false); break;
        }
    }

    private void OnSlotTapped(int slot)
    {
        if (gc == null) return;
        InputManager im = InputManager.Instance;
        if (gc.itemSelected == slot)
        {
            MobileInput.SetAimCenter();
            im.PressVirtual(InputAction.UseItem);
        }
        else
        {
            switch (slot)
            {
                case 0: im.PressVirtual(InputAction.Slot0); break;
                case 1: im.PressVirtual(InputAction.Slot1); break;
                default: im.PressVirtual(InputAction.Slot2); break;
            }
        }
    }

    private void ReleaseAll()
    {
        pointers.Clear();
        stickFinger = int.MinValue;
        lookFinger = int.MinValue;
        MobileInput.Move = Vector2.zero;
        MobileInput.ConsumeLookYaw();
        runLatched = false;
        InputManager im = InputManager.Exist ? InputManager.Instance : null;
        if (im != null) im.ReleaseAllVirtual();
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] != null) buttons[i].pressed = false;
        }
    }

    // ==========================================================================================
    // Per-frame visual / state sync
    // ==========================================================================================
    private void UpdateButtonStates()
    {
        bool rope = player != null && player.jumpRope;

        SetVisible(Btn.Interact, !rope);
        SetVisible(Btn.Use, !rope);
        SetVisible(Btn.Jump, rope);
        SetVisible(Btn.Back, !rope);

        if (Time.unscaledTime < jumpHoldUntil)
        {
            InputManager.Instance.SetVirtualHeld(InputAction.Jump, true);
        }
        else if (!buttons[(int)Btn.Jump].pressed)
        {
            InputManager.Instance.SetVirtualHeld(InputAction.Jump, false);
        }

        if (runLatched && player != null && player.stamina <= 0f)
        {
            runLatched = false;
            InputManager.Instance.SetVirtualHeld(InputAction.Run, false);
        }

        for (int i = 0; i < buttons.Length; i++)
        {
            TouchButton b = buttons[i];
            if (b == null) continue;
            if (b.rect.gameObject.activeSelf != b.visible) b.rect.gameObject.SetActive(b.visible);
            if (!b.visible) continue;

            float a = b.pressed ? 1f : 0.8f;
            Color tint = new Color(1f, 1f, 1f, a);
            if (b.id == Btn.Run && runLatched) tint = new Color(0.6f, 1f, 0.6f, 1f);
            b.rect.localScale = (b.pressed ? 0.92f : 1f) * Vector3.one;
            if (b.ring != null) b.ring.color = new Color(1f, 1f, 1f, a);
            if (b.icon != null) b.icon.color = tint;
            if (b.label != null) b.label.color = tint;
        }

        bool stickOn = stickFinger != int.MinValue;
        Vector2 baseScreen = stickOn ? stickCenterScreen : IdleStickScreenPosition();
        SetScreenPosition(stickBase, baseScreen);
        stickBaseImage.color = new Color(1f, 1f, 1f, stickOn ? 0.9f : 0.45f);
        float radiusPx = StickRadius * canvas.scaleFactor * MobileInput.UiScale;
        Vector2 knobScreen = baseScreen + (stickOn ? MobileInput.Move * radiusPx : Vector2.zero);
        SetScreenPosition(stickKnob, knobScreen);
        stickKnobImage.color = new Color(1f, 1f, 1f, stickOn ? 1f : 0.55f);
    }

    private void SetVisible(Btn id, bool v)
    {
        TouchButton b = buttons[(int)id];
        if (b == null || b.visible == v) return;
        b.visible = v;
        if (!v && b.pressed)
        {
            staleIds.Clear();
            foreach (KeyValuePair<int, Pointer> kv in pointers)
            {
                if (kv.Value.role == Role.Button && kv.Value.button == id) staleIds.Add(kv.Key);
            }
            for (int i = 0; i < staleIds.Count; i++) EndPointer(staleIds[i]);
            staleIds.Clear();
        }
    }

    private Vector2 IdleStickScreenPosition()
    {
        float s = MobileInput.UiScale;
        Rect safe = Screen.safeArea;
        float off = (Margin + 62f * s) * canvas.scaleFactor;
        return new Vector2(safe.xMin + off, safe.yMin + off);
    }

    private void SetScreenPosition(RectTransform rt, Vector2 screenPos)
    {
        Vector2 local;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(safeRoot, screenPos, null, out local))
        {
            rt.anchoredPosition = local;
        }
    }

    // ==========================================================================================
    // Build
    // ==========================================================================================
    private void Build()
    {
        built = true;
        skin = Resources.Load<MobileUISkin>("MobileUISkin");
        if (skin == null)
        {
            Debug.LogError("[Pepeyo] Resources/MobileUISkin.asset is missing - touch controls disabled.");
            return;
        }

        GameObject cgo = new GameObject("TouchCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        cgo.transform.SetParent(transform, false);
        canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = OverlaySortOrder;
        scaler = cgo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(640f, 360f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        // No GraphicRaycaster on purpose: this overlay never intercepts the game's own UI.
        safeRoot = NewRect("SafeArea", cgo.transform);
        safeRoot.pivot = new Vector2(0.5f, 0.5f);

        hudRoot = new GameObject("Hud", typeof(RectTransform));
        hudRoot.transform.SetParent(safeRoot, false);
        Stretch(hudRoot.GetComponent<RectTransform>());

        stickBase = MakeRaw("StickBase", hudRoot.transform, skin.ring, 124f, out stickBaseImage);
        stickKnob = MakeRaw("StickKnob", hudRoot.transform, skin.knob, 52f, out stickKnobImage);

        MakeButton(Btn.Interact, hudRoot.transform, skin.ring, skin.iconInteract, 0.62f, null);
        MakeButton(Btn.Use, hudRoot.transform, skin.ring, skin.iconItem, 0.78f, null);
        MakeButton(Btn.Run, hudRoot.transform, skin.ring, skin.iconRun, 0.72f, null);
        MakeButton(Btn.Back, hudRoot.transform, skin.ring, skin.iconLookBack, 0.74f, null);
        MakeButton(Btn.Jump, hudRoot.transform, skin.ring, null, 0f, "JUMP");
        MakeButton(Btn.Pause, hudRoot.transform, null, skin.iconPause, 1f, null);

        BuildRotatePanel();
        Layout();
        hudRoot.SetActive(false);
        hudShown = false;
        AdaptMenus();
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        Stretch(rt);
        return rt;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private RectTransform MakeRaw(string name, Transform parent, Texture tex, float size, out RawImage image)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);
        image = go.GetComponent<RawImage>();
        image.texture = tex;
        image.raycastTarget = false;
        return rt;
    }

    private Text MakeLabel(Transform parent, string text, int fontSize, TextAnchor anchor, Color color)
    {
        GameObject go = new GameObject("Label", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        Stretch(go.GetComponent<RectTransform>());
        Text t = go.GetComponent<Text>();
        t.font = skin.font;                 // the game's own COMIC font
        t.text = text;
        t.fontSize = fontSize;
        t.alignment = anchor;
        t.color = color;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    private void MakeButton(Btn id, Transform parent, Texture ringTex, Texture iconTex, float iconFill, string label)
    {
        TouchButton b = new TouchButton();
        b.id = id;
        RawImage first;
        b.rect = MakeRaw(id.ToString(), parent, ringTex, 60f, out first);
        if (ringTex != null) b.ring = first;
        else first.color = new Color(1f, 1f, 1f, 0f);

        if (iconTex != null)
        {
            RawImage icon;
            RectTransform irt = MakeRaw("Icon", b.rect, iconTex, 10f, out icon);
            irt.anchorMin = new Vector2(0.5f - iconFill * 0.5f, 0.5f - iconFill * 0.5f);
            irt.anchorMax = new Vector2(0.5f + iconFill * 0.5f, 0.5f + iconFill * 0.5f);
            irt.offsetMin = irt.offsetMax = Vector2.zero;
            b.icon = icon;
        }
        if (label != null)
        {
            b.label = MakeLabel(b.rect, label, 22, TextAnchor.MiddleCenter, Color.white);
        }
        buttons[(int)id] = b;
    }

    private void PlaceCorner(RectTransform rt, float size, float fromSide, float fromBottom)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);
        rt.anchoredPosition = new Vector2(-fromSide, fromBottom);
    }

    private void Layout()
    {
        float s = MobileInput.UiScale;
        float m = Margin;

        stickBase.sizeDelta = new Vector2(124f * s, 124f * s);
        stickKnob.sizeDelta = new Vector2(52f * s, 52f * s);

        float act = 80f * s, use = 64f * s, run = 56f * s, back = 56f * s, jump = 104f * s, pause = 36f * s;

        PlaceCorner(buttons[(int)Btn.Interact].rect, act, m + act * 0.5f, m + act * 0.5f);
        PlaceCorner(buttons[(int)Btn.Use].rect, use, m + act + 10f * s + use * 0.5f, m + use * 0.5f + 4f);
        PlaceCorner(buttons[(int)Btn.Run].rect, run, m + run * 0.5f, m + act + 10f * s + run * 0.5f);
        PlaceCorner(buttons[(int)Btn.Back].rect, back, m + run + 12f * s + back * 0.5f, m + act + 14f * s + back * 0.5f);
        PlaceCorner(buttons[(int)Btn.Jump].rect, jump, m + jump * 0.5f, m + jump * 0.5f + 10f);

        // Pause: top-left, under the notebook counter.
        RectTransform pr = buttons[(int)Btn.Pause].rect;
        pr.anchorMin = pr.anchorMax = new Vector2(0f, 1f);
        pr.pivot = new Vector2(0.5f, 0.5f);
        pr.sizeDelta = new Vector2(pause, pause);
        pr.anchoredPosition = new Vector2(m + pause * 0.5f, -(46f + pause * 0.5f));

        lastUiScale = MobileInput.UiScale;
    }

    private void ApplySafeAreaAndLayoutIfNeeded()
    {
        Rect sa = Screen.safeArea;
        Vector2Int size = new Vector2Int(Screen.width, Screen.height);
        if (sa != lastSafeArea || size != lastScreenSize)
        {
            lastSafeArea = sa;
            lastScreenSize = size;
            if (Screen.width > 0 && Screen.height > 0)
            {
                safeRoot.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
                safeRoot.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
                safeRoot.offsetMin = Vector2.zero;
                safeRoot.offsetMax = Vector2.zero;
            }
        }
        if (!Mathf.Approximately(lastUiScale, MobileInput.UiScale)) Layout();
    }

    private void BuildRotatePanel()
    {
        GameObject go = new GameObject("RotatePrompt", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(canvas.transform, false);
        Stretch(go.GetComponent<RectTransform>());
        Image img = go.GetComponent<Image>();
        img.color = Color.black;
        img.raycastTarget = true;
        Text t = MakeLabel(go.transform, "PLEASE ROTATE YOUR DEVICE", 28, TextAnchor.MiddleCenter, Color.white);
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        rotatePanel = go;
        rotatePanel.SetActive(false);
    }
}
