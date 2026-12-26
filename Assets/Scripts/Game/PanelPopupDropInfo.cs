using UnityEngine;
using UnityEngine.UI;

public sealed class PanelPopupDropInfo : PanelBase
{
    private Button pickUp, open, destroy, interact, view, leave;
    private WorldPickup target;
    private RectTransform panel, container;
    private RectTransform content, background;
    private Canvas canvas;
    private bool layoutChanged;

    protected override void OnInit()
    {
        panel = (RectTransform)transform;
        container = (RectTransform)panel.parent;
        canvas = GetComponentInParent<Canvas>().rootCanvas;
        content = (RectTransform)transform.Find("Actions");
        background = (RectTransform)transform.Find("Background");
        open = content.Find("OpenButton").GetComponent<Button>();
        interact = content.Find("InteractButton").GetComponent<Button>();
        pickUp = content.Find("PickUpButton").GetComponent<Button>();
        destroy = content.Find("DestroyButton").GetComponent<Button>();
        view = content.Find("ViewButton").GetComponent<Button>();
        leave = content.Find("LeaveButton").GetComponent<Button>();
        leave.onClick.AddListener(() =>
        {
            if (Hub.CanLeave) Hub.Game.ReturnHome(true);
        });
        view.onClick.AddListener(() => { if (Available) Hub.ViewChest(target); });
        pickUp.onClick.AddListener(PickUp);
        destroy.onClick.AddListener(() => { if (Available && target.CanDestroy) RemoveTarget(); });
        open.onClick.AddListener(() =>
        {
            if (!Available) return;
            target.OpenChest();
            Hub.ViewChest(target);
        });
        interact.onClick.AddListener(() => { if (Available && target.CanInteract) target.Interact(); });
    }

    protected override void OnHide() => target = null;

    private bool Available => target && Hub.CanReach(target);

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
        ShowPanel();
    }

    private void SetVisible(Button button, bool visible)
    {
        if (button.gameObject.activeSelf == visible) return;
        button.gameObject.SetActive(visible);
        layoutChanged = true;
    }

    private void LateUpdate()
    {
        if (!Hub || !Hub.Adventurer) return;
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
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(container, Hub.Adventurer.CurrentCellTopOnScreen, camera, out var top) ||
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
        if (Available && Hub.StorePickup(target)) RemoveTarget();
    }

    private void RemoveTarget()
    {
        if (!Available) return;
        var removed = target.gameObject;
        Close();
        removed.SetActive(false);
        Destroy(removed);
    }
}
