using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// Runtime bootstrap that creates a complete set of mobile touch controls
/// when none are present in the scene.
/// </summary>
public class MobileControlsBootstrap : MonoBehaviour
{
    private static bool created;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (created || !MobileDetector.IsMobile) return;
        if (FindObjectOfType<MobileControls>() != null) return;

        var go = new GameObject("MobileControlsBootstrap");
        DontDestroyOnLoad(go);
        go.AddComponent<MobileControlsBootstrap>();
        created = true;
    }

    private void Start()
    {
        if (!MobileDetector.IsMobile) { Destroy(gameObject); return; }
        BuildControls();
    }

    private void BuildControls()
    {
        if (FindObjectOfType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        var canvasGo = new GameObject("MobileControlsCanvas");
        DontDestroyOnLoad(canvasGo);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        var safeGo = CreateUIObject("SafeArea", canvasGo.transform);
        var safeRt = safeGo.GetComponent<RectTransform>();
        StretchFull(safeRt);

        var joyBg = CreateImage("MoveJoystick", safeGo.transform, new Color(1,1,1,0.25f));
        var joyBgRt = joyBg.rectTransform;
        joyBgRt.anchorMin = new Vector2(0f, 0f);
        joyBgRt.anchorMax = new Vector2(0f, 0f);
        joyBgRt.pivot = new Vector2(0.5f, 0.5f);
        joyBgRt.anchoredPosition = new Vector2(180f, 180f);
        joyBgRt.sizeDelta = new Vector2(220f, 220f);

        var joyHandle = CreateImage("Handle", joyBg.transform, new Color(1,1,1,0.55f));
        var handleRt = joyHandle.rectTransform;
        handleRt.anchorMin = handleRt.anchorMax = new Vector2(0.5f, 0.5f);
        handleRt.pivot = new Vector2(0.5f, 0.5f);
        handleRt.sizeDelta = new Vector2(90f, 90f);
        handleRt.anchoredPosition = Vector2.zero;

        var joystick = joyBg.gameObject.AddComponent<VirtualJoystick>();
        joystick.background = joyBgRt;
        joystick.handle = handleRt;
        joystick.handleRange = 0.8f;
        joystick.deadZone = 0.12f;

        var lookGo = CreateUIObject("LookArea", safeGo.transform);
        var lookRt = lookGo.GetComponent<RectTransform>();
        lookRt.anchorMin = new Vector2(0.4f, 0f);
        lookRt.anchorMax = new Vector2(1f, 1f);
        lookRt.offsetMin = lookRt.offsetMax = Vector2.zero;
        var lookImg = lookGo.AddComponent<Image>();
        lookImg.color = Color.clear;
        lookImg.raycastTarget = false;

        var runBtn = CreateButton("RunButton", safeGo.transform, "RUN", new Vector2(1f, 0f), new Vector2(-140f, 120f), new Vector2(120f, 120f));
        var interactBtn = CreateButton("InteractButton", safeGo.transform, "USE", new Vector2(1f, 0f), new Vector2(-140f, 260f), new Vector2(120f, 80f));
        var useItemBtn = CreateButton("UseItemButton", safeGo.transform, "ITEM", new Vector2(1f, 0f), new Vector2(-280f, 120f), new Vector2(120f, 80f));
        var lookBehindBtn = CreateButton("LookBehindButton", safeGo.transform, "LOOK", new Vector2(1f, 0f), new Vector2(-280f, 220f), new Vector2(120f, 80f));
        var pauseBtn = CreateButton("PauseButton", safeGo.transform, "II", new Vector2(1f, 1f), new Vector2(-60f, -60f), new Vector2(80f, 80f));

        var slot1 = CreateButton("Slot1", safeGo.transform, "1", new Vector2(0f, 1f), new Vector2(60f, -60f), new Vector2(70f, 70f));
        var slot2 = CreateButton("Slot2", safeGo.transform, "2", new Vector2(0f, 1f), new Vector2(140f, -60f), new Vector2(70f, 70f));
        var slot3 = CreateButton("Slot3", safeGo.transform, "3", new Vector2(0f, 1f), new Vector2(220f, -60f), new Vector2(70f, 70f));

        var mc = canvasGo.AddComponent<MobileControls>();
        mc.mobileRoot = canvasGo;
        mc.moveJoystick = joystick;
        mc.lookArea = lookRt;
        mc.runButton = runBtn.GetComponent<Button>();
        mc.runButtonImage = runBtn.GetComponent<Image>();
        mc.interactButton = interactBtn.GetComponent<Button>();
        mc.useItemButton = useItemBtn.GetComponent<Button>();
        mc.lookBehindButton = lookBehindBtn.GetComponent<Button>();
        mc.pauseButton = pauseBtn.GetComponent<Button>();
        mc.slotButtons = new Button[] {
            slot1.GetComponent<Button>(),
            slot2.GetComponent<Button>(),
            slot3.GetComponent<Button>()
        };

        Debug.Log("[MobileControls] Runtime touch controls created.");
    }

    private static GameObject CreateUIObject(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static Image CreateImage(string name, Transform parent, Color color)
    {
        var go = CreateUIObject(name, parent);
        var img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = true;
        return img;
    }

    private static GameObject CreateButton(string name, Transform parent, string label,
        Vector2 anchor, Vector2 anchoredPos, Vector2 size)
    {
        var go = CreateUIObject(name, parent);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        var img = go.AddComponent<Image>();
        img.color = new Color(0.1f, 0.1f, 0.1f, 0.55f);
        img.raycastTarget = true;

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        var colors = btn.colors;
        colors.highlightedColor = new Color(0.3f, 0.3f, 0.3f, 0.7f);
        colors.pressedColor = new Color(0.5f, 0.5f, 0.5f, 0.8f);
        btn.colors = colors;

        var textGo = CreateUIObject("Text", go.transform);
        var textRt = textGo.GetComponent<RectTransform>();
        StretchFull(textRt);
        var text = textGo.AddComponent<Text>();
        text.text = label;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.fontSize = 28;
        text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.raycastTarget = false;

        return go;
    }

    private static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
