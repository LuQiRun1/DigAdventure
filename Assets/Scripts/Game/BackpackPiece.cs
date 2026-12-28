using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class BackpackPiece : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    internal List<Vector2Int> Shape { get; private set; }
    internal Vector2Int Anchor { get; private set; }
    public int Quantity { get; private set; }
    internal int StartingQuantity { get; private set; }
    internal ChestCatalog.Item Item { get; private set; }
    internal string DisplayName { get; private set; }
    private PanelInventoryBase panel;
    private Vector2 grab;
    private readonly List<Image> iconBackplates = new List<Image>();
    private bool dragging;
    private Text stackLabel;
    internal int AddToStack(int requested, bool startingItems = false)
    {
        int added = Mathf.Min(requested, Mathf.Max(0, Item.StackLimit - Quantity));
        Quantity += added;
        if (startingItems) StartingQuantity += added;
        if (stackLabel) stackLabel.text = Quantity > 1 ? Quantity.ToString() : "";
        return added;
    }

    internal int Take(int quantity)
    {
        // 同类物品混合堆叠时优先使用开局物品，剩下的关卡所得仍可计入获得。
        StartingQuantity = Mathf.Max(0, StartingQuantity - quantity);
        Quantity -= quantity;
        if (stackLabel) stackLabel.text = Quantity > 1 ? Quantity.ToString() : "";
        return Quantity;
    }

    internal void Build(PanelInventoryBase owner, List<Vector2Int> shape, Vector2Int anchor, string label, ChestCatalog.Item item, int quantity,
        bool startingItems = false)
    {
        panel = owner;
        Shape = shape;
        Anchor = anchor;
        Quantity = quantity;
        StartingQuantity = startingItems ? quantity : 0;
        Item = item;
        DisplayName = label;
        Sprite sprite = item.PreviewSprite;
        transform.localPosition = panel.Position(anchor);
        // 宝箱保留物品下方的每个格子，背包中才合并矩形物品的边框。
        bool inChest = panel is PanelPopupChest;
        var extent = Vector2Int.one;
        foreach (var offset in shape) extent = Vector2Int.Max(extent, offset + Vector2Int.one);
        bool combined = !inChest && panel.OccupiedSlot && extent.x * extent.y == shape.Count;
        foreach (var offset in shape)
        {
            var block = new GameObject($"Cell_{offset.x}_{offset.y}", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)block.transform;
            rect.SetParent(transform, false);
            Vector2 extra = combined ? Vector2.Scale(extent - Vector2Int.one, panel.Pitch) : Vector2.zero;
            rect.sizeDelta = panel.CellSize + extra - Vector2.one * (panel.OccupiedSlot ? 0 : 4);
            rect.localPosition = new Vector2(offset.x * panel.Pitch.x + extra.x / 2, -offset.y * panel.Pitch.y - extra.y / 2);
            var backplate = block.GetComponent<Image>();
            if (panel.OccupiedSlot)
            {
                backplate.sprite = panel.OccupiedSlot;
                backplate.type = inChest ? Image.Type.Simple : Image.Type.Sliced;
                backplate.pixelsPerUnitMultiplier = 1.45f;
            }
            else backplate.color = new Color(0.32f, 0.44f, 0.52f);
            if (sprite || panel.OccupiedSlot) iconBackplates.Add(backplate);
            if (combined && sprite) break;
            if (sprite || offset != shape[0]) continue;
            var text = new GameObject("ItemNameText", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(rect, false);
            text.rectTransform.sizeDelta = rect.sizeDelta;
            text.font = panel.ItemFont;
            text.text = label;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            if (combined) break;
        }
        if (sprite) AddIcon(sprite);
        if (item.StackLimit > 1)
        {
            var count = new GameObject("QuantityText", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            count.transform.SetParent(transform, false);
            count.rectTransform.sizeDelta = panel.CellSize - Vector2.one * 6;
            count.rectTransform.localPosition = new Vector2(shape[0].x * panel.Pitch.x, -shape[0].y * panel.Pitch.y);
            count.font = panel.ItemFont;
            count.fontSize = 20;
            if (panel.OccupiedSlot)
            {
                count.fontSize = inChest ? Mathf.RoundToInt(panel.CellSize.y * 0.27f) : 26;
                count.fontStyle = FontStyle.Bold;
                var outline = count.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0.28f, 0.12f, 0.02f, 0.95f);
                outline.effectDistance = new Vector2(1, -1) * Mathf.Max(2, Mathf.RoundToInt(count.fontSize * 0.08f));
                if (inChest)
                {
                    count.color = new Color(1f, 0.96f, 0.83f);
                    count.alignByGeometry = true;
                    count.rectTransform.sizeDelta = panel.CellSize * 0.88f;
                }
            }
            count.alignment = TextAnchor.LowerRight;
            stackLabel = count;
            count.text = quantity > 1 ? quantity.ToString() : "";
            count.raycastTarget = false;
        }
    }

    internal void SetSelected(bool value)
    {
        if (!panel.SelectedSlot) return;
        foreach (var plate in iconBackplates)
            plate.sprite = value ? panel.SelectedSlot : panel.OccupiedSlot;
    }

    private void AddIcon(Sprite sprite)
    {
        // 在完全被物品占用的矩形中，选择能完整容纳最大等比图标的一个。
        float bestScale = 0f;
        Vector2 center = Vector2.zero;
        foreach (var start in Shape)
        {
            int width = ChestCatalog.ShapeSize;
            for (int height = 1; height <= ChestCatalog.ShapeSize; height++)
            {
                int rowWidth = 0;
                while (rowWidth < width && Shape.Contains(start + new Vector2Int(rowWidth, height - 1)))
                    rowWidth++;
                width = rowWidth;
                if (width == 0) break;
                Vector2 extra = Vector2.Scale(panel.Pitch, new Vector2(width - 1, height - 1));
                Vector2 available = panel.CellSize + extra - Vector2.one * (panel.OccupiedSlot ? 12f : 4f);
                float scale = Mathf.Min(available.x / sprite.rect.width, available.y / sprite.rect.height);
                if (scale <= bestScale) continue;
                bestScale = scale;
                center = new Vector2(start.x * panel.Pitch.x + extra.x / 2f,
                    -start.y * panel.Pitch.y - extra.y / 2f);
            }
        }
        var icon = new GameObject("ItemIcon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        icon.transform.SetParent(transform, false);
        icon.rectTransform.localPosition = center;
        icon.rectTransform.sizeDelta = sprite.rect.size * (bestScale * panel.IconScale(Item));
        if (panel is PanelPopupChest)
        {
            if (Item.StackLimit > 1)
            {
                icon.rectTransform.sizeDelta *= 0.8f;
                icon.rectTransform.anchoredPosition += Vector2.up * panel.CellSize.y * 0.05f;
            }
            else if (Shape.Count > 1) icon.rectTransform.sizeDelta *= 0.95f;
        }
        icon.sprite = sprite;
        icon.preserveAspect = true;
        icon.raycastTarget = false;
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left || e.dragging) return;
        panel.ShowDetails(this);
        if (panel is PanelPopupChest chest && e.clickCount == 2)
            chest.BringSelected();
    }

    public void OnBeginDrag(PointerEventData e)
    {
        if (panel is PanelPopupChest || e.button != PointerEventData.InputButton.Left || dragging) return;
        if (panel is PanelHomeBackpack home)
        {
            home.BeginMove(this, e);
            return;
        }
        panel.Pointer(e.pressPosition, e.pressEventCamera, out Vector2 point);
        grab = point - (Vector2)transform.localPosition;
        transform.SetAsLastSibling();
        dragging = true;
        if (stackLabel) stackLabel.enabled = false;
        foreach (var backplate in iconBackplates) backplate.canvasRenderer.SetAlpha(0f);
    }

    public void OnDrag(PointerEventData e)
    {
        if (panel is PanelHomeBackpack home) { home.OnDrag(e); return; }
        if (!dragging) return;
        bool inside = panel.Pointer(e.position, e.pressEventCamera, out Vector2 point);
        transform.localPosition = point - grab;
        panel.Preview(this, point - grab, inside, out _);
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (panel is PanelHomeBackpack home) { home.OnEndDrag(e); return; }
        if (!dragging) return;
        bool inside = panel.Pointer(e.position, e.pressEventCamera, out Vector2 point);
        if (panel.Preview(this, point - grab, inside, out var candidate)) MoveTo(candidate);
        Finish();
    }

    internal void MoveTo(Vector2Int anchor)
    {
        Anchor = anchor;
        transform.localPosition = panel.Position(anchor);
    }

    private void OnDisable() { if (dragging) Finish(); }
    private void Finish()
    {
        dragging = false;
        if (stackLabel) stackLabel.enabled = true;
        foreach (var backplate in iconBackplates) backplate.canvasRenderer.SetAlpha(1f);
        panel.ClearPreview();
        transform.localPosition = panel.Position(Anchor);
    }
}
