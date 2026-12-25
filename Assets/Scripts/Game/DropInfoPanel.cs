using UnityEngine;
using UnityEngine.UI;

public sealed class DropInfoPanel : MonoBehaviour
{
    private Button pickUp, open, destroy, interact, view, leave;
    private WorldPickup target;
    private fightHub hub;
    private RectTransform panel, container;
    private RectTransform content, background;
    private Canvas canvas;
    private bool layoutChanged;

    public void Initialize(fightHub owner)
    {
        hub = owner;
        panel = (RectTransform)transform;
        container = (RectTransform)panel.parent;
        canvas = GetComponentInParent<Canvas>().rootCanvas;
        content = (RectTransform)transform.Find("content");
        background = (RectTransform)transform.Find("bg");
        open = content.Find("openBtn").GetComponent<Button>();
        interact = content.Find("interactBtn").GetComponent<Button>();
        pickUp = content.Find("pickUpBtn").GetComponent<Button>();
        destroy = content.Find("destroyBtn").GetComponent<Button>();
        view = content.Find("chackBtn").GetComponent<Button>();
        leave = content.Find("leaveBtn").GetComponent<Button>();
        leave.onClick.AddListener(() =>
        {
            if (hub.CanLeave) Debug.Log("离开");
        });
        view.onClick.AddListener(() => { if (Available) hub.ViewChest(target); });
        pickUp.onClick.AddListener(PickUp);
        destroy.onClick.AddListener(() => { if (Available && target.CanDestroy) RemoveTarget(); });
        open.onClick.AddListener(() =>
        {
            if (!Available) return;
            target.OpenChest();
            hub.ViewChest(target);
            Show(target);
        });
        interact.onClick.AddListener(() => { if (Available && target.CanInteract) target.Interact(); });
        Show(null);
    }

    private bool Available => target && hub.CanReach(target);

    public void Show(WorldPickup pickup, bool showLeave = false)
    {
        target = pickup;
        SetVisible(view, pickup && pickup.CanView);
        SetVisible(pickUp, pickup && pickup.CanPickup);
        SetVisible(destroy, pickup && pickup.CanDestroy);
        SetVisible(open, pickup && pickup.CanOpen);
        SetVisible(interact, pickup && pickup.CanInteract);
        SetVisible(leave, showLeave);
        layoutChanged |= !gameObject.activeSelf;
        gameObject.SetActive(pickup != null || showLeave);
    }

    private void SetVisible(Button button, bool visible)
    {
        if (button.gameObject.activeSelf == visible) return;
        button.gameObject.SetActive(visible);
        layoutChanged = true;
    }

    private void LateUpdate()
    {
        if (!hub || !hub.Adventurer) return;
        if (layoutChanged)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, LayoutUtility.GetPreferredWidth(content));
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, LayoutUtility.GetPreferredHeight(content));
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            layoutChanged = false;
        }

        // 格子位置和屏幕边界都换算到同一个 UI 坐标系，兼容 CanvasScaler。
        var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        var screen = canvas.pixelRect;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(container, hub.Adventurer.CurrentCellTopOnScreen, camera, out var top) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(container, screen.min, camera, out var min) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(container, screen.max, camera, out var max)) return;

        Vector2 size = panel.rect.size;
        if (size.x <= 0 || size.y <= 0 || max.x <= min.x || max.y <= min.y) return;
        var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(panel, background);
        float scale = Mathf.Min(1f, Mathf.Min((max.x - min.x) / bounds.size.x, (max.y - min.y) / bounds.size.y));
        panel.localScale = Vector3.one * scale;
        size *= scale;
        Vector2 desired = top + Vector2.Scale(panel.pivot, size) - Vector2.right * size.x * 0.5f;
        panel.localPosition = new Vector2(
            Mathf.Clamp(desired.x, min.x - bounds.min.x * scale, max.x - bounds.max.x * scale),
            Mathf.Clamp(desired.y, min.y - bounds.min.y * scale, max.y - bounds.max.y * scale));
    }

    public void PickUp()
    {
        if (Available && hub.StorePickup(target)) RemoveTarget();
    }

    private void RemoveTarget()
    {
        if (!Available) return;
        var removed = target.gameObject;
        Show(null);
        removed.SetActive(false);
        Destroy(removed);
    }
}
