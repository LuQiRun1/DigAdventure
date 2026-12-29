using UnityEngine;
using UnityEngine.EventSystems;

// 轮盘固定在屏幕下方，触摸从轮盘自身传递到此节点。
public sealed class ForestPadSurface : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [SerializeField, Tooltip("固定显示的轮盘。")] private ForestPad pad;
    [Header("摇杆布局")]
    [SerializeField, Range(0f, 1f), Tooltip("屏幕水平位置比例。 ")] private float screenX = 0.5f;
    [SerializeField, Range(0f, 1f), Tooltip("屏幕垂直位置比例，从下往上。 ")] private float screenY = 0.2f;
    [SerializeField, Range(0.4f, 1f), Tooltip("轮盘相对原始尺寸的缩放。 ")] private float padScale = 0.8f;
    internal ForestPad Pad => pad;
    private RectTransform area;
    private RectTransform padRect;
    private bool pressed;
    private int pointerId;
    private Canvas rootCanvas;

    private void Awake()
    {
        area = (RectTransform)transform;
        padRect = (RectTransform)pad.transform;
        padRect.localScale = Vector3.one * padScale;
        rootCanvas = GetComponentInParent<Canvas>().rootCanvas;
        pad.gameObject.SetActive(true);
        PositionPad();
    }

    private void OnEnable() { if (padRect) { pad.gameObject.SetActive(true); PositionPad(); } }

    private void LateUpdate() => PositionPad();

    private void PositionPad()
    {
        if (!rootCanvas || !padRect) return;
        var canvasRect = (RectTransform)rootCanvas.transform;
        Rect bounds = canvasRect.rect;
        var point = new Vector3(Mathf.Lerp(bounds.xMin, bounds.xMax, screenX), Mathf.Lerp(bounds.yMin, bounds.yMax, screenY));
        padRect.position = canvasRect.TransformPoint(point);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (pressed) return;
        pressed = true;
        pointerId = eventData.pointerId;
        pad.OnPointerDown(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (pressed && eventData.pointerId == pointerId) pad.OnDrag(eventData);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!pressed || eventData.pointerId != pointerId) return;
        pressed = false;
        pad.OnPointerUp(eventData);
    }

    private void OnDisable()
    {
        pressed = false;
        if (pad) pad.gameObject.SetActive(false);
    }
}
