using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Simple on-screen virtual joystick. Attach to a UI Image that acts as the background.
/// Child "Handle" Image will be moved.
/// </summary>
public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [Header("References")]
    public RectTransform background;
    public RectTransform handle;

    [Header("Settings")]
    [Range(0.1f, 1f)] public float handleRange = 1f;
    [Range(0f, 1f)] public float deadZone = 0.05f;
    public bool snapX = false;
    public bool snapY = false;

    private Canvas canvas;
    private Camera cam;
    private Vector2 input = Vector2.zero;

    public float Horizontal => input.x;
    public float Vertical => input.y;
    public Vector2 Direction => input;

    private void Start()
    {
        if (background == null) background = GetComponent<RectTransform>();
        canvas = GetComponentInParent<Canvas>();
        if (handle == null && transform.childCount > 0)
            handle = transform.GetChild(0).GetComponent<RectTransform>();

        Vector2 center = new Vector2(0.5f, 0.5f);
        background.pivot = center;
        if (handle != null) handle.anchorMin = handle.anchorMax = center;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        OnDrag(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        cam = null;
        if (canvas.renderMode == RenderMode.ScreenSpaceCamera)
            cam = canvas.worldCamera;

        Vector2 position = RectTransformUtility.WorldToScreenPoint(cam, background.position);
        Vector2 radius = background.sizeDelta / 2f;
        input = (eventData.position - position) / (radius * canvas.scaleFactor);

        HandleInput(input.magnitude, input.normalized, radius, cam);
        if (handle != null)
            handle.anchoredPosition = input * radius * handleRange;
    }

    private void HandleInput(float magnitude, Vector2 normalised, Vector2 radius, Camera cam)
    {
        if (magnitude > deadZone)
        {
            if (magnitude > 1f)
                input = normalised;
        }
        else
        {
            input = Vector2.zero;
        }

        if (snapX) input.x = Mathf.Abs(input.x) > deadZone ? Mathf.Sign(input.x) : 0f;
        if (snapY) input.y = Mathf.Abs(input.y) > deadZone ? Mathf.Sign(input.y) : 0f;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        input = Vector2.zero;
        if (handle != null) handle.anchoredPosition = Vector2.zero;
    }
}
