using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Builds and drives the whole on-screen touch interface at runtime (no scene edits needed):
///   * floating virtual joystick (movement)
///   * drag-to-look anywhere on the free side of the screen (+ optional tap-to-interact)
///   * Interact / Use / Run (toggle) / Look-behind (or Jump) / Pause buttons
///   * large 3-slot hotbar (tap = select, tap selected = use)
///   * touch settings panel (look speed, button size, handedness, tap-to-interact, vibration, fullscreen)
///   * "rotate your device" guard (landscape only in-game) and auto-pause when the page loses focus.
///
/// Touches are polled directly from Input.touches (multi-touch safe). On desktop, when mobile mode is
/// forced (?mobile=1 or the editor toggle) the mouse is used as a single emulated finger.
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
        public Image bg;
        public Image ring;
        public Text label;
        public RawImage icon;
        public bool visible = true;
        public bool pressed;
    }

    // ---- Tunables (canvas units; the canvas is ~360 units tall on every device) -----------------
    private const float Margin = 18f;
    private const float StickRadius = 52f;
    private const float StickDeadzone = 0.12f;
    private const float LookDegreesPerScreenHeight = 140f;
    private const float TapMaxSeconds = 0.30f;
    private const float TapMaxMoveUnits = 12f;
    private const int OverlaySortOrder = 1000;

    private static readonly Color BtnColor = new Color(0.05f, 0.05f, 0.05f, 0.45f);
    private static readonly Color BtnPressed = new Color(1f, 0.85f, 0.1f, 0.75f);
    private static readonly Color BtnOn = new Color(0.2f, 0.75f, 0.3f, 0.7f);
    private static readonly Color RingColor = new Color(1f, 1f, 1f, 0.65f);
    private static readonly Color TextColor = new Color(1f, 1f, 1f, 0.95f);

    // ---- Scene references ----------------------------------------------------------------------
    private GameControllerScript gc;
    private PlayerScript player;
    private PlayerMovement simplePlayer;
    private bool sceneRefsDirty = true;

    // ---- UI objects ----------------------------------------------------------------------------
    private bool built;
    private Canvas canvas;
    private CanvasScaler scaler;
    private RectTransform safeRoot;
    private CanvasGroup hudGroup;
    private RectTransform stickBase;
    private RectTransform stickKnob;
    private Image stickBaseImage;
    private Image stickKnobImage;
    private readonly TouchButton[] buttons = new TouchButton[(int)Btn.Count];
    private GameObject gearObject;
    private GameObject settingsPanel;
    private GameObject rotatePanel;
    private readonly Dictionary<string, Text> settingsValues = new Dictionary<string, Text>();
    private Font font;
    private Rect lastSafeArea;
    private Vector2Int lastScreenSize;
    private bool lastLeftHanded;
    private float lastUiScale;

    private static Sprite circleFilled;
    private static Sprite circleRing;
    private static Sprite roundedSquare;

    // ---- Input state ---------------------------------------------------------------------------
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
            hudGroup.gameObject.SetActive(hud);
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

        // Settings gear: only where normal UI is in control (menus, pause) and an EventSystem exists.
        bool showGear = !hud && !learning && !needRotate && EventSystem.current != null && !over;
        if (gearObject.activeSelf != showGear) gearObject.SetActive(showGear);
        if (!showGear && settingsPanel.activeSelf) settingsPanel.SetActive(false);
    }

    // ==========================================================================================
    // Scene helpers
    // ==========================================================================================
    private void RefreshSceneRefs()
    {
        if (!sceneRefsDirty && (gc != null || simplePlayer != null || Time.frameCount % 60 != 0)) return;
        gc = FindFirstObjectByType<GameControllerScript>();
        player = gc != null ? FindFirstObjectByType<PlayerScript>() : null;
        simplePlayer = gc == null ? FindFirstObjectByType<PlayerMovement>() : null;
        sceneRefsDirty = false;
    }

    /// <summary>Swap the keyboard-binding screen for the original mobile controls/UI-size menus.</summary>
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
                HandlePointer(t.fingerId, t.position, t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled, t.phase == TouchPhase.Began);
            }
        }
        else if (!Input.touchSupported || !touchEverSeen)
        {
            // Mouse acts as a single finger (desktop testing / browsers that only emulate the mouse).
            if (Input.GetMouseButtonDown(0)) HandlePointer(-1, Input.mousePosition, false, true);
            else if (Input.GetMouseButton(0)) HandlePointer(-1, Input.mousePosition, false, false);
            else if (Input.GetMouseButtonUp(0)) HandlePointer(-1, Input.mousePosition, true, false);
        }

        // Safety net for lost "ended" events (focus loss, browser gestures): if no finger is down at
        // all, release everything now; if other fingers are down, give a missing one a grace period
        // (some browsers do not report stationary touches every frame).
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

    private void HandlePointer(int id, Vector2 pos, bool ended, bool began)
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

        // 1) buttons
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

        // 2) movement side / look side
        bool inStickZone = MobileInput.LeftHanded ? pos.x > Screen.width * 0.58f : pos.x < Screen.width * 0.42f;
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

        // Extra fingers are ignored.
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
            // Tap anywhere to skip the rope.
            jumpHoldUntil = Time.unscaledTime + 0.18f;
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
            // Floating stick: the base follows the finger so the thumb never "runs out" of travel.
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

    // ---- Buttons -------------------------------------------------------------------------------
    private bool HitButton(TouchButton b, Vector2 screenPos)
    {
        Vector2 center = b.rect.TransformPoint(b.rect.rect.center);
        float radius = b.rect.rect.width * 0.5f * b.rect.lossyScale.x + 10f * canvas.scaleFactor;
        return (screenPos - center).sqrMagnitude <= radius * radius;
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
            case Btn.Slot0:
            case Btn.Slot1:
            case Btn.Slot2:
                OnSlotTapped((int)b.id - (int)Btn.Slot0);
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
        if (im != null)
        {
            im.ReleaseAllVirtual();
        }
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

        // Jump-rope: replace Interact/Use with one big JUMP button; keep the rest.
        SetVisible(Btn.Interact, !rope);
        SetVisible(Btn.Use, !rope);
        SetVisible(Btn.Jump, rope);
        SetVisible(Btn.Back, !rope);

        // Hold-jump from a tap in the look area.
        if (Time.unscaledTime < jumpHoldUntil)
        {
            InputManager.Instance.SetVirtualHeld(InputAction.Jump, true);
        }
        else if (!buttons[(int)Btn.Jump].pressed)
        {
            InputManager.Instance.SetVirtualHeld(InputAction.Jump, false);
        }

        // Auto-unlatch the run toggle when stamina is exhausted.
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

            Color c = BtnColor;
            if (b.id == Btn.Run && runLatched) c = BtnOn;
            if (b.pressed && b.id != Btn.Run) c = BtnPressed;
            if (b.id >= Btn.Slot0 && b.id <= Btn.Slot2)
            {
                int slot = (int)b.id - (int)Btn.Slot0;
                bool selected = gc != null && gc.itemSelected == slot;
                if (selected) c = new Color(0.9f, 0.15f, 0.15f, 0.65f);
                if (b.pressed) c = BtnPressed;
                if (b.icon != null && gc != null && gc.itemSlot != null && slot < gc.itemSlot.Length && gc.itemSlot[slot] != null)
                {
                    Texture tex = gc.itemSlot[slot].texture;
                    if (b.icon.texture != tex) b.icon.texture = tex;
                    b.icon.color = tex != null ? Color.white : new Color(1f, 1f, 1f, 0f);
                }
            }
            b.bg.color = c;
        }

        // Joystick visuals
        bool stickOn = stickFinger != int.MinValue;
        Vector2 baseScreen = stickOn ? stickCenterScreen : IdleStickScreenPosition();
        SetScreenPosition(stickBase, baseScreen);
        stickBaseImage.color = new Color(1f, 1f, 1f, stickOn ? 0.6f : 0.28f);
        float radiusPx = StickRadius * canvas.scaleFactor * MobileInput.UiScale;
        Vector2 knobScreen = baseScreen + (stickOn ? MobileInput.Move * radiusPx : Vector2.zero);
        SetScreenPosition(stickKnob, knobScreen);
        stickKnobImage.color = new Color(1f, 1f, 1f, stickOn ? 0.85f : 0.4f);
    }

    private void SetVisible(Btn id, bool v)
    {
        TouchButton b = buttons[(int)id];
        if (b == null) return;
        if (b.visible != v)
        {
            b.visible = v;
            if (!v && b.pressed)
            {
                // Make sure a hidden button never leaves an action stuck.
                foreach (KeyValuePair<int, Pointer> kv in pointers)
                {
                    if (kv.Value.role == Role.Button && kv.Value.button == id)
                    {
                        staleIds.Add(kv.Key);
                    }
                }
                for (int i = 0; i < staleIds.Count; i++) EndPointer(staleIds[i]);
                staleIds.Clear();
            }
        }
    }

    private Vector2 IdleStickScreenPosition()
    {
        float s = MobileInput.UiScale;
        Rect safe = Screen.safeArea;
        float px = canvas.scaleFactor;
        float x = (Margin + 62f * s) * px;
        float y = (Margin + 62f * s) * px;
        return MobileInput.LeftHanded
            ? new Vector2(safe.xMax - x, safe.yMin + y)
            : new Vector2(safe.xMin + x, safe.yMin + y);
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
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 16);

        EnsureSprites();

        GameObject cgo = new GameObject("TouchCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        cgo.transform.SetParent(transform, false);
        canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = OverlaySortOrder;
        scaler = cgo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(640f, 360f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        safeRoot = NewRect("SafeArea", cgo.transform);
        safeRoot.pivot = new Vector2(0.5f, 0.5f);

        // --- HUD (polled, never blocks UI) ---
        GameObject hud = new GameObject("Hud", typeof(RectTransform), typeof(CanvasGroup));
        hud.transform.SetParent(safeRoot, false);
        Stretch(hud.GetComponent<RectTransform>());
        hudGroup = hud.GetComponent<CanvasGroup>();
        hudGroup.blocksRaycasts = false;
        hudGroup.interactable = false;

        stickBase = MakeImage("StickBase", hud.transform, circleRing, Color.white, 124f, out stickBaseImage);
        stickKnob = MakeImage("StickKnob", hud.transform, circleFilled, Color.white, 52f, out stickKnobImage);

        MakeButton(Btn.Interact, hud.transform, "ACT");
        MakeButton(Btn.Use, hud.transform, "USE");
        MakeButton(Btn.Run, hud.transform, "RUN");
        MakeButton(Btn.Back, hud.transform, "BACK");
        MakeButton(Btn.Jump, hud.transform, "JUMP");
        MakeButton(Btn.Pause, hud.transform, "II");
        MakeButton(Btn.Slot0, hud.transform, "");
        MakeButton(Btn.Slot1, hud.transform, "");
        MakeButton(Btn.Slot2, hud.transform, "");
        for (int i = 0; i < 3; i++)
        {
            TouchButton slot = buttons[(int)Btn.Slot0 + i];
            GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
            iconGo.transform.SetParent(slot.rect, false);
            RectTransform irt = iconGo.GetComponent<RectTransform>();
            irt.anchorMin = new Vector2(0.14f, 0.14f);
            irt.anchorMax = new Vector2(0.86f, 0.86f);
            irt.offsetMin = irt.offsetMax = Vector2.zero;
            slot.icon = iconGo.GetComponent<RawImage>();
            slot.icon.raycastTarget = false;
        }

        // --- Settings gear + panel (real UGUI buttons, only used outside gameplay) ---
        BuildGear();
        BuildSettingsPanel();
        BuildRotatePanel();

        Layout();
        hud.SetActive(false);
        hudShown = false;
        AdaptMenus();
    }

    private void EnsureSprites()
    {
        if (circleFilled == null) circleFilled = MakeCircleSprite(128, 0f);
        if (circleRing == null) circleRing = MakeCircleSprite(128, 5f);
        if (roundedSquare == null) roundedSquare = MakeRoundedSquareSprite(64, 12);
    }

    private static Sprite MakeCircleSprite(int size, float ringThickness)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[size * size];
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - r;
                float dy = y + 0.5f - r;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(r - d);
                if (ringThickness > 0f) a *= Mathf.Clamp01(d - (r - ringThickness));
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite MakeRoundedSquareSprite(int size, int radius)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                float a = Mathf.Clamp01(radius - d + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        Sprite s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        return s;
    }

    // ---- Small UI factory helpers ----------------------------------------------------------------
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

    private RectTransform MakeImage(string name, Transform parent, Sprite sprite, Color color, float size, out Image image)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);
        image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return rt;
    }

    private Text MakeLabel(Transform parent, string text, int fontSize, TextAnchor anchor, Color color)
    {
        GameObject go = new GameObject("Label", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        Stretch(go.GetComponent<RectTransform>());
        Text t = go.GetComponent<Text>();
        t.font = font;
        t.text = text;
        t.fontSize = fontSize;
        t.fontStyle = FontStyle.Bold;
        t.alignment = anchor;
        t.color = color;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    private void MakeButton(Btn id, Transform parent, string label)
    {
        TouchButton b = new TouchButton();
        b.id = id;
        Image bg;
        bool square = id >= Btn.Slot0 && id <= Btn.Slot2;
        b.rect = MakeImage(id.ToString(), parent, square ? roundedSquare : circleFilled, BtnColor, 60f, out bg);
        if (square)
        {
            bg.type = Image.Type.Sliced;
        }
        b.bg = bg;

        Image ring;
        RectTransform rrt = MakeImage("Ring", b.rect, square ? roundedSquare : circleRing, RingColor, 60f, out ring);
        Stretch(rrt);
        if (square)
        {
            ring.type = Image.Type.Sliced;
            ring.color = new Color(1f, 1f, 1f, 0.35f);
        }
        b.ring = ring;

        b.label = MakeLabel(b.rect, label, 16, TextAnchor.MiddleCenter, TextColor);
        buttons[(int)id] = b;
    }

    private void PlaceCorner(RectTransform rt, float size, float fromSide, float fromBottom, bool anchorRight)
    {
        bool right = anchorRight ^ MobileInput.LeftHanded;
        rt.anchorMin = rt.anchorMax = new Vector2(right ? 1f : 0f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);
        rt.anchoredPosition = new Vector2(right ? -fromSide : fromSide, fromBottom);
    }

    /// <summary>Positions every button from the current preferences (size + handedness).</summary>
    private void Layout()
    {
        float s = MobileInput.UiScale;
        float m = Margin;

        stickBase.sizeDelta = new Vector2(124f * s, 124f * s);
        stickKnob.sizeDelta = new Vector2(52f * s, 52f * s);

        float act = 80f * s, use = 58f * s, run = 52f * s, back = 52f * s, jump = 104f * s, pause = 36f * s, slot = 46f * s;

        // Right-thumb cluster (mirrored when left-handed)
        PlaceCorner(buttons[(int)Btn.Interact].rect, act, m + act * 0.5f, m + act * 0.5f, true);
        PlaceCorner(buttons[(int)Btn.Use].rect, use, m + act + 10f * s + use * 0.5f, m + use * 0.5f + 4f, true);
        PlaceCorner(buttons[(int)Btn.Run].rect, run, m + run * 0.5f, m + act + 10f * s + run * 0.5f, true);
        PlaceCorner(buttons[(int)Btn.Back].rect, back, m + run + 12f * s + back * 0.5f, m + act + 14f * s + back * 0.5f, true);
        PlaceCorner(buttons[(int)Btn.Jump].rect, jump, m + jump * 0.5f, m + jump * 0.5f + 10f, true);

        // Pause: always top-left, below the notebook counter.
        RectTransform pr = buttons[(int)Btn.Pause].rect;
        pr.anchorMin = pr.anchorMax = new Vector2(0f, 1f);
        pr.pivot = new Vector2(0.5f, 0.5f);
        pr.sizeDelta = new Vector2(pause, pause);
        pr.anchoredPosition = new Vector2(m + pause * 0.5f, -(46f + pause * 0.5f));

        // Hotbar: bottom centre.
        float gap = 8f * s;
        for (int i = 0; i < 3; i++)
        {
            RectTransform rt = buttons[(int)Btn.Slot0 + i].rect;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(slot, slot);
            rt.anchoredPosition = new Vector2((i - 1) * (slot + gap), m + slot * 0.5f);
        }

        for (int i = 0; i < buttons.Length; i++)
        {
            TouchButton b = buttons[i];
            if (b == null) continue;
            int fs = Mathf.RoundToInt(Mathf.Clamp(b.rect.sizeDelta.x * 0.3f, 12f, 30f));
            b.label.fontSize = fs;
        }

        lastLeftHanded = MobileInput.LeftHanded;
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
        if (lastLeftHanded != MobileInput.LeftHanded || !Mathf.Approximately(lastUiScale, MobileInput.UiScale))
        {
            Layout();
        }
    }

    // ==========================================================================================
    // Settings gear / panel / rotate prompt (regular UGUI buttons)
    // ==========================================================================================
    private Button MakeUiButton(Transform parent, string name, string text, int fontSize, Vector2 size, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = size;
        Image img = go.GetComponent<Image>();
        img.sprite = roundedSquare;
        img.type = Image.Type.Sliced;
        img.color = new Color(0.12f, 0.12f, 0.12f, 0.92f);
        Button btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        Navigation nav = new Navigation();
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;
        ColorBlock cb = btn.colors;
        cb.highlightedColor = new Color(1f, 1f, 1f, 1f);
        cb.pressedColor = new Color(1f, 0.85f, 0.2f, 1f);
        cb.selectedColor = Color.white;
        btn.colors = cb;
        btn.onClick.AddListener(onClick);
        MakeLabel(rt, text, fontSize, TextAnchor.MiddleCenter, TextColor);
        return btn;
    }

    private void BuildGear()
    {
        Button gear = MakeUiButton(safeRoot, "SettingsGear", "TOUCH", 11, new Vector2(54f, 26f), ToggleSettings);
        RectTransform rt = gear.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-8f, -8f);
        gearObject = gear.gameObject;
        gearObject.SetActive(false);
    }

    private void ToggleSettings()
    {
        bool open = !settingsPanel.activeSelf;
        if (open) RefreshSettingsValues();
        settingsPanel.SetActive(open);
        MobileInput.Vibrate(8);
    }

    private void BuildSettingsPanel()
    {
        GameObject dim = new GameObject("SettingsPanel", typeof(RectTransform), typeof(Image));
        dim.transform.SetParent(safeRoot, false);
        Stretch(dim.GetComponent<RectTransform>());
        Image dimImg = dim.GetComponent<Image>();
        dimImg.color = new Color(0f, 0f, 0f, 0.7f);
        dimImg.raycastTarget = true;
        settingsPanel = dim;

        GameObject box = new GameObject("Box", typeof(RectTransform), typeof(Image));
        box.transform.SetParent(dim.transform, false);
        RectTransform brt = box.GetComponent<RectTransform>();
        brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
        brt.pivot = new Vector2(0.5f, 0.5f);
        brt.sizeDelta = new Vector2(400f, 300f);
        Image bimg = box.GetComponent<Image>();
        bimg.sprite = roundedSquare;
        bimg.type = Image.Type.Sliced;
        bimg.color = new Color(0.08f, 0.08f, 0.1f, 0.98f);

        Text title = MakeLabel(brt, "TOUCH CONTROLS", 20, TextAnchor.UpperCenter, new Color(1f, 0.85f, 0.2f, 1f));
        title.rectTransform.offsetMax = new Vector2(0f, -10f);

        float y = 104f;
        float step = 38f;

        AddStepperRow(brt, "look", "LOOK SPEED", y, delegate { MobileInput.LookSensitivity -= 0.2f; RefreshSettingsValues(); }, delegate { MobileInput.LookSensitivity += 0.2f; RefreshSettingsValues(); });
        y -= step;
        AddStepperRow(brt, "size", "BUTTON SIZE", y, delegate { MobileInput.UiScale -= 0.1f; RefreshSettingsValues(); }, delegate { MobileInput.UiScale += 0.1f; RefreshSettingsValues(); });
        y -= step;
        AddToggleRow(brt, "hand", "HANDEDNESS", y, delegate { MobileInput.LeftHanded = !MobileInput.LeftHanded; RefreshSettingsValues(); });
        y -= step;
        AddToggleRow(brt, "tap", "TAP TO INTERACT", y, delegate { MobileInput.TapToInteract = !MobileInput.TapToInteract; RefreshSettingsValues(); });
        y -= step;
        AddToggleRow(brt, "vib", "VIBRATION", y, delegate { MobileInput.Vibration = !MobileInput.Vibration; RefreshSettingsValues(); });
        y -= step;
        AddToggleRow(brt, "full", "FULLSCREEN", y, delegate { Screen.fullScreen = !Screen.fullScreen; RefreshSettingsValues(); });

        Button close = MakeUiButton(brt, "Close", "DONE", 16, new Vector2(140f, 30f), delegate { PlayerPrefs.Save(); settingsPanel.SetActive(false); });
        RectTransform crt = close.GetComponent<RectTransform>();
        crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0f);
        crt.pivot = new Vector2(0.5f, 0f);
        crt.anchoredPosition = new Vector2(0f, 12f);

        settingsPanel.SetActive(false);
    }

    private void AddRowLabel(RectTransform parent, string text, float y)
    {
        Text t = MakeLabel(parent, text, 14, TextAnchor.MiddleLeft, TextColor);
        RectTransform rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.sizeDelta = new Vector2(170f, 28f);
        rt.anchoredPosition = new Vector2(20f, y);
    }

    private void AddStepperRow(RectTransform parent, string key, string label, float y, UnityEngine.Events.UnityAction minus, UnityEngine.Events.UnityAction plus)
    {
        AddRowLabel(parent, label, y);

        Button m = MakeUiButton(parent, key + "-", "-", 18, new Vector2(34f, 28f), minus);
        RectTransform mrt = m.GetComponent<RectTransform>();
        mrt.anchorMin = mrt.anchorMax = new Vector2(1f, 0.5f);
        mrt.pivot = new Vector2(1f, 0.5f);
        mrt.anchoredPosition = new Vector2(-150f, y);

        Text value = MakeLabel(parent, "", 14, TextAnchor.MiddleCenter, TextColor);
        RectTransform vrt = value.rectTransform;
        vrt.anchorMin = vrt.anchorMax = new Vector2(1f, 0.5f);
        vrt.pivot = new Vector2(1f, 0.5f);
        vrt.sizeDelta = new Vector2(70f, 28f);
        vrt.anchoredPosition = new Vector2(-76f, y);
        settingsValues[key] = value;

        Button p = MakeUiButton(parent, key + "+", "+", 18, new Vector2(34f, 28f), plus);
        RectTransform prt = p.GetComponent<RectTransform>();
        prt.anchorMin = prt.anchorMax = new Vector2(1f, 0.5f);
        prt.pivot = new Vector2(1f, 0.5f);
        prt.anchoredPosition = new Vector2(-30f, y);
    }

    private void AddToggleRow(RectTransform parent, string key, string label, float y, UnityEngine.Events.UnityAction toggle)
    {
        AddRowLabel(parent, label, y);
        Button b = MakeUiButton(parent, key, "", 13, new Vector2(150f, 28f), toggle);
        RectTransform rt = b.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
        rt.pivot = new Vector2(1f, 0.5f);
        rt.anchoredPosition = new Vector2(-30f, y);
        settingsValues[key] = b.GetComponentInChildren<Text>();
    }

    private void RefreshSettingsValues()
    {
        SetValue("look", MobileInput.LookSensitivity.ToString("0.0") + "x");
        SetValue("size", Mathf.RoundToInt(MobileInput.UiScale * 100f) + "%");
        SetValue("hand", MobileInput.LeftHanded ? "LEFT-HANDED" : "RIGHT-HANDED");
        SetValue("tap", MobileInput.TapToInteract ? "ON" : "OFF");
        SetValue("vib", MobileInput.Vibration ? "ON" : "OFF");
        SetValue("full", Screen.fullScreen ? "ON" : "OFF");
    }

    private void SetValue(string key, string value)
    {
        Text t;
        if (settingsValues.TryGetValue(key, out t) && t != null) t.text = value;
    }

    private void BuildRotatePanel()
    {
        GameObject go = new GameObject("RotatePrompt", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(canvas.transform, false);
        Stretch(go.GetComponent<RectTransform>());
        Image img = go.GetComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0.96f);
        img.raycastTarget = true;
        Text t = MakeLabel(go.transform, "PLEASE ROTATE YOUR DEVICE\nTO LANDSCAPE", 26, TextAnchor.MiddleCenter, Color.white);
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        rotatePanel = go;
        rotatePanel.SetActive(false);
    }
}
