using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class ForestPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [Header("摇杆操作")]
    [SerializeField, Min(0.01f), Tooltip("按住达到此秒数开始连续挖掘，提前松开为轻点。")] private float holdSeconds = 0.15f;
    [SerializeField, Range(0.01f, 0.5f), Tooltip("拖动识别距离，以控件短边为比例。")] private float dragThreshold = 0.12f;
    [SerializeField, Tooltip("中心挖掘圆，圆外按上下左右四个方向识别单步移动。")] private RectTransform center;
    [SerializeField, Tooltip("当前层挖掘进度，每层一圈。")] private Image progress;
    [SerializeField, Tooltip("长按时显示的中心底图。")] private GameObject holdCenter;
    [SerializeField, Tooltip("中心铲子。")] private RectTransform shovel;
    [SerializeField, Tooltip("轻点回弹圆环。")] private RectTransform pulse;
    [SerializeField, Tooltip("拖动方向的扇形高亮。")] private RectTransform sector;
    [SerializeField, Tooltip("拖动方向的双箭头。")] private RectTransform directionArrow;
    [SerializeField, Tooltip("拖动手柄。")] private RectTransform handle;
    [SerializeField, Tooltip("轻点中心时触发。")] private UnityEvent onTap;
    [SerializeField, Tooltip("长按中心开始时触发。")] private UnityEvent onHold;
    [SerializeField, Tooltip("松开时触发。")] private UnityEvent onRelease;
    public event System.Action<Vector2> DirectionChanged;
    public event System.Action<Vector2> DirectionTapped;
    public event System.Action Tapped, HoldStarted, Released;
    private RectTransform rect;
    private int pointerId;
    private bool pressed, dragging, holding;
    private float started, pulseUntil;
    private Vector2 origin, tapDirection;
    internal RectTransform GuideCenter => center;

    private void Awake() { rect = (RectTransform)transform; sector.SetAsFirstSibling(); ResetVisuals(); }
    private void OnEnable() { if (rect) ResetVisuals(); }
    private void Update()
    {
        if (pressed && tapDirection == Vector2.zero && !dragging && !holding && Time.unscaledTime - started >= holdSeconds)
        {
            holding = true;
            progress.gameObject.SetActive(true);
            holdCenter.SetActive(true);
            onHold?.Invoke();
            HoldStarted?.Invoke();
        }
        if (pulse.gameObject.activeSelf)
        {
            float t = 1f - Mathf.Clamp01((pulseUntil - Time.unscaledTime) / 0.3f);
            pulse.localScale = Vector3.one * Mathf.Lerp(0.7f, 1.2f, t);
            if (Time.unscaledTime >= pulseUntil) pulse.gameObject.SetActive(false);
        }
    }

    internal void SetDigProgress(float amount)
    {
        if (holding) progress.fillAmount = amount;
    }

    private void ClearHold()
    {
        holding = false;
        progress.fillAmount = 0f;
        progress.gameObject.SetActive(false);
        holdCenter.SetActive(false);
    }

    #region 摇杆触控
    public void OnPointerDown(PointerEventData e)
    {
        if (pressed || !RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, e.pressEventCamera, out origin)) return;
        pressed = true; pointerId = e.pointerId; started = Time.unscaledTime;
        // 以按下位置锁定触区，轻微抖动不切换操作。使用中心圆自身坐标以适配缩放。
        Vector2 local = center.InverseTransformPoint(rect.TransformPoint(origin));
        Vector2 offset = local - center.rect.center;
        float radius = Mathf.Min(center.rect.width, center.rect.height) * 0.5f;
        tapDirection = Vector2.zero;
        if (offset.sqrMagnitude <= radius * radius) return;

        tapDirection = Mathf.Abs(offset.x) >= Mathf.Abs(offset.y)
            ? (offset.x > 0 ? Vector2.right : Vector2.left)
            : (offset.y > 0 ? Vector2.up : Vector2.down);
        sector.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(tapDirection.y, tapDirection.x) * Mathf.Rad2Deg);
        sector.gameObject.SetActive(true);
    }
    public void OnDrag(PointerEventData e)
    {
        if (!pressed || e.pointerId != pointerId) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, e.pressEventCamera, out var p)) return;
        Vector2 delta = p - origin;
        float radius = Mathf.Min(rect.rect.width, rect.rect.height) * 0.34f;
        if (!dragging && delta.magnitude < Mathf.Min(rect.rect.width, rect.rect.height) * dragThreshold) return;
        if (holding) { ClearHold(); onRelease?.Invoke(); Released?.Invoke(); }
        dragging = true;
        shovel.gameObject.SetActive(false);
        Vector2 direction = Vector2.ClampMagnitude(delta / radius, 1f);
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        sector.gameObject.SetActive(true); directionArrow.gameObject.SetActive(true); handle.gameObject.SetActive(true);
        sector.localRotation = directionArrow.localRotation = Quaternion.Euler(0, 0, angle);
        directionArrow.anchoredPosition = direction.normalized * radius;
        handle.anchoredPosition = direction * radius;
        DirectionChanged?.Invoke(direction);
    }
    public void OnPointerUp(PointerEventData e)
    {
        if (!pressed || e.pointerId != pointerId) return;
        bool tap = !dragging && !holding;
        if (dragging) DirectionChanged?.Invoke(Vector2.zero);
        if (holding) { onRelease?.Invoke(); Released?.Invoke(); }
        ResetVisuals();
        if (!tap) return;
        if (tapDirection != Vector2.zero)
        {
            DirectionTapped?.Invoke(tapDirection);
            return;
        }
        pulseUntil = Time.unscaledTime + 0.3f;
        pulse.gameObject.SetActive(true);
        onTap?.Invoke();
        Tapped?.Invoke();
    }
    private void OnDisable()
    {
        if (dragging) DirectionChanged?.Invoke(Vector2.zero);
        if (holding) { onRelease?.Invoke(); Released?.Invoke(); }
        if (rect) ResetVisuals();
    }
    private void ResetVisuals()
    {
        pressed = dragging = false;
        ClearHold();
        pulse.gameObject.SetActive(false);
        sector.gameObject.SetActive(false); directionArrow.gameObject.SetActive(false); handle.gameObject.SetActive(false);
        shovel.gameObject.SetActive(true);
    }
    #endregion
}
