using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public abstract class PanelInventoryBase : PanelBase, ICanvasElement
{
    private readonly List<Image> cells = new List<Image>();
    protected IReadOnlyList<Image> Cells => cells;
    protected int Columns => grid.constraintCount;
    protected int UnlockedSlotCount => availableCells?.Count ?? cells.Count;
    protected RectTransform ItemLayer => objects;
    protected readonly List<BackpackPiece> pieces = new List<BackpackPiece>();
    private readonly Dictionary<Image, (Color color, Sprite sprite)> highlighted = new Dictionary<Image, (Color, Sprite)>();
    private RectTransform content, objects, viewport;
    private GridLayoutGroup grid;
    [SerializeField] private Image detailIcon;
    private Vector3 detailIconBaseScale;
    private Coroutine detailIconAnimation;
    [SerializeField] private Text detailName, detailQuantity, detailDescription;
    [SerializeField] private Button closeButton;
    [SerializeField] private Text detailCategory;
    [SerializeField] private Sprite occupiedSlot, selectedSlot;
    protected ChestCatalog Catalog { get; private set; }
    internal Sprite OccupiedSlot => occupiedSlot;
    internal Sprite SelectedSlot => selectedSlot;
    protected BackpackPiece selected { get; private set; }
    private HashSet<Vector2Int> availableCells;
    protected AdventurerView player { get; private set; }
    internal Vector2 Pitch => grid.cellSize + grid.spacing;
    internal Vector2 CellSize => grid.cellSize;
    internal Font ItemFont => detailName.font;
    internal virtual float IconScale(ChestCatalog.Item item) => 1f;

    protected override void OnInit()
    {
        Catalog = Resources.Load<ChestCatalog>("ChestCatalog");
        detailIcon.preserveAspect = true;
        detailIconBaseScale = detailIcon.rectTransform.localScale;
        ShowDetails(null);
        var scroll = GetComponentInChildren<ScrollRect>(true);
        content = scroll.content;
        viewport = scroll.viewport;
        grid = content.GetComponent<GridLayoutGroup>();
        foreach (RectTransform child in content)
            cells.Add(child.GetComponentInChildren<Image>(true));
        objects = (RectTransform)transform.Find("ItemLayer");
        objects.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        objects.SetParent(content, false);
        objects.anchorMin = Vector2.zero;
        objects.anchorMax = Vector2.one;
        objects.offsetMin = objects.offsetMax = Vector2.zero;
        if (!closeButton) closeButton = transform.Find("CloseButton").GetComponent<Button>();
        closeButton.onClick.AddListener(Close);
    }

    protected override void OnShow()
    {
        player = Hub.Adventurer;
        int rows = Mathf.CeilToInt((float)cells.Count / grid.constraintCount);
        content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
            Mathf.Max(viewport.rect.height, grid.padding.vertical + rows * Pitch.y - grid.spacing.y));
        // 首次打开时子节点的 GridLayoutGroup 尚未启用，在本帧布局完成后再读取格子中心。
        CanvasUpdateRegistry.RegisterCanvasElementForLayoutRebuild(this);
        RefreshSelectedQuantity();
    }

    void ICanvasElement.Rebuild(CanvasUpdate phase)
    {
        if (phase != CanvasUpdate.PostLayout || !isActiveAndEnabled) return;
        foreach (var piece in pieces)
            piece.transform.localPosition = Position(piece.Anchor);
    }

    bool ICanvasElement.IsDestroyed() => !this;
    void ICanvasElement.LayoutComplete() { }
    void ICanvasElement.GraphicUpdateComplete() { }

    protected void RefreshSelectedQuantity()
    {
        if (selected) detailQuantity.text = QuantityText(selected);
    }

    protected void ConfigureGrid(Vector2Int capacity, IReadOnlyList<Vector2Int> capacityCells)
    {
        grid.constraintCount = Mathf.Max(1, capacity.x);
        int rows = Mathf.Max(1, capacity.y);
        int count = grid.constraintCount * rows;
        // 宝箱的格子和间距按同一比例缩小，保留原始容量和物品锚点。
        Vector2 area = viewport.rect.size - new Vector2(grid.padding.horizontal, grid.padding.vertical);
        Vector2 required = Vector2.Scale(new Vector2(grid.constraintCount, rows), Pitch) - grid.spacing;
        float scale = Mathf.Min(1f, area.x / required.x, area.y / required.y);
        grid.cellSize *= scale;
        grid.spacing *= scale;
        while (cells.Count < count)
        {
            var clone = Instantiate(content.GetChild(0), content);
            clone.name = $"Slot{cells.Count + 1:D2}";
            clone.SetSiblingIndex(objects.GetSiblingIndex());
            cells.Add(clone.GetComponentInChildren<Image>(true));
        }
        for (int i = count; i < cells.Count; i++) content.GetChild(i).gameObject.SetActive(false);
        if (cells.Count > count) cells.RemoveRange(count, cells.Count - count);
        availableCells = new HashSet<Vector2Int>(capacityCells);
        for (int i = 0; i < cells.Count; i++)
        {
            var cell = (RectTransform)content.GetChild(i);
            if (!cell.TryGetComponent<CanvasGroup>(out var group))
                group = cell.gameObject.AddComponent<CanvasGroup>();
            bool available = IsSlotUnlocked(i);
            group.alpha = available ? 1f : 0f;
            group.blocksRaycasts = available;
        }
    }

    internal bool ContainsItem(ChestCatalog.Item item)
    {
        foreach (var piece in pieces)
            if (piece.Item == item && piece.Quantity > 0) return true;
        return false;
    }

    protected override void OnHide()
    {
        player = null;
        ResetDetailIconAnimation();
        ClearPreview();
    }

    public bool TryAdd(ChestCatalog.Item item, string label, int quantity = 1, Vector2Int? savedAnchor = null,
        bool startingItems = false)
    {
        if (item == null || quantity < 1 || quantity > item.StackLimit) return false;
        var shape = ShapeOf(item);
        if (shape.Count == 0) return false;
        for (int i = 0; i < cells.Count; i++)
        {
            var anchor = SlotPosition(i);
            if (savedAnchor.HasValue && anchor != savedAnchor.Value) continue;
            if (CheckPlacement(shape, anchor, null) != Placement.Valid) continue;
            var obj = new GameObject(label, typeof(RectTransform), typeof(CanvasGroup), typeof(BackpackPiece));
            obj.transform.SetParent(objects, false);
            var piece = obj.GetComponent<BackpackPiece>();
            piece.Build(this, shape, anchor, label, item, quantity, startingItems);
            pieces.Add(piece);
            return true;
        }
        return false;
    }

    protected static List<Vector2Int> ShapeOf(ChestCatalog.Item item)
    {
        var shape = new List<Vector2Int>();
        for (int y = 0; y < ChestCatalog.ShapeSize; y++)
            for (int x = 0; x < ChestCatalog.ShapeSize; x++)
                if (item.Occupies(x, y)) shape.Add(new Vector2Int(x, y));
        if (shape.Count == 0) return shape;
        Vector2Int min = shape[0];
        foreach (var offset in shape) min = Vector2Int.Min(min, offset);
        for (int i = 0; i < shape.Count; i++) shape[i] -= min;
        return shape;
    }

    private Vector2Int SlotPosition(int index) => new Vector2Int(index % Columns, index / Columns);

    protected bool IsSlotUnlocked(int index) => index >= 0 && index < cells.Count &&
        (availableCells == null || availableCells.Contains(SlotPosition(index)));

    private protected bool TryUnlockSlot(Warehouse inventory, int index)
    {
        if (inventory == null || availableCells == null || IsSlotUnlocked(index) ||
            !inventory.TryUnlockBackpackSlot(index, cells.Count))
            return false;
        availableCells.Add(SlotPosition(index));
        return true;
    }

    protected void EnableAllSlots() => availableCells = null;

    // 主页整理和开局携带共用同一组可用格，先恢复单格解锁记录，再按旧坐标放置物品。
    private protected void RestorePrepared(Warehouse inventory)
    {
        availableCells = new HashSet<Vector2Int>();
        for (int i = 0; i < cells.Count; i++)
            if (inventory.IsBackpackSlotUnlocked(i)) availableCells.Add(SlotPosition(i));
        var requests = inventory.prepared;
        inventory.prepared = new List<Warehouse.Entry>();
        foreach (var entry in requests)
        {
            if (entry.quantity <= 0 || inventory.Remaining(entry) < entry.quantity) continue;
            var item = entry.Resolve(Catalog);
            if (item == null) continue;
            string label = entry.Label(Catalog);
            if (!TryAdd(item, label, entry.quantity, entry.anchor, true) &&
                !TryAdd(item, label, entry.quantity, startingItems: true)) continue;
            entry.anchor = pieces[pieces.Count - 1].Anchor;
            inventory.prepared.Add(entry);
        }
    }

    protected void RemoveSelectedUnit(int quantity = 1)
    {
        RemoveUnits(selected, quantity);
        ShowDetails(selected);
    }

    protected void RemoveUnits(BackpackPiece piece, int quantity)
    {
        if (piece.Take(quantity) == 0)
        {
            pieces.Remove(piece);
            if (selected == piece) selected = null;
            piece.gameObject.SetActive(false);
            Destroy(piece.gameObject);
        }
    }

    protected abstract void RefreshButtons(BackpackPiece piece);

    protected virtual string DefaultDescription(ChestCatalog.Item item)
    {
        var entry = Warehouse.Identify(Catalog, item);
        return entry != null ? Langs.ItemDescription(entry.type, item) : "";
    }

    internal void ShowDetails(BackpackPiece piece)
    {
        if (selected && selected != piece) selected.SetSelected(false);
        selected = piece;
        if (selected) selected.SetSelected(true);
        RefreshButtons(piece);
        DisplayItem(piece?.Item, piece ? piece.DisplayName : "", piece ? QuantityText(piece) : "");
    }

    protected virtual string QuantityText(BackpackPiece piece) =>
        detailCategory ? $"拥有数量：{piece.Quantity}" : $"拥有 {piece.Quantity}";

    protected void DisplayItem(ChestCatalog.Item item, string label, string quantity)
    {
        detailIcon.sprite = item?.PreviewSprite;
        detailIcon.enabled = detailIcon.sprite != null;
        detailName.text = label;
        detailQuantity.text = quantity;
        detailDescription.text = item?.Description ?? "";
        if (item != null && string.IsNullOrWhiteSpace(detailDescription.text))
            detailDescription.text = DefaultDescription(item);
        if (detailCategory)
        {
            var tag = (RectTransform)detailCategory.transform.parent;
            tag.gameObject.SetActive(item != null);
            if (item != null)
            {
                detailCategory.text = Langs.ShopCategory(item);
                float width = Mathf.Min(detailName.preferredWidth, detailName.rectTransform.rect.width);
                tag.anchoredPosition = new Vector2(detailName.rectTransform.anchoredPosition.x + width + 22f,
                    detailName.rectTransform.anchoredPosition.y);
            }
        }
        ResetDetailIconAnimation();
        if (detailIcon.enabled)
            detailIconAnimation = StartCoroutine(AnimateDetailIcon(detailIconBaseScale * IconScale(item)));
    }

    private IEnumerator AnimateDetailIcon(Vector3 targetScale)
    {
        const float duration = 0.16f;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float t = 1f - elapsed / duration;
            detailIcon.rectTransform.localScale = targetScale * (1f - 0.14f * t * t);
            yield return null;
        }
        detailIcon.rectTransform.localScale = targetScale;
        detailIconAnimation = null;
    }

    private void ResetDetailIconAnimation()
    {
        if (detailIconAnimation == null) return;
        StopCoroutine(detailIconAnimation);
        detailIconAnimation = null;
        detailIcon.rectTransform.localScale = detailIconBaseScale;
    }

    protected enum Placement { Valid, Outside, Locked, Occupied }

    protected Placement CheckPlacement(List<Vector2Int> shape, Vector2Int anchor, BackpackPiece self)
    {
        foreach (var offset in shape)
        {
            var pos = anchor + offset;
            int index = pos.y * grid.constraintCount + pos.x;
            if (pos.x < 0 || pos.x >= grid.constraintCount || pos.y < 0 || index >= cells.Count)
                return Placement.Outside;
            if (availableCells != null && !availableCells.Contains(pos))
                return Placement.Locked;
            foreach (var piece in pieces)
                if (piece != self && piece.Shape.Contains(pos - piece.Anchor)) return Placement.Occupied;
        }
        return Placement.Valid;
    }

    internal Vector2 Position(Vector2Int anchor)
    {
        var first = (RectTransform)content.GetChild(0);
        Vector2 center = objects.InverseTransformPoint(first.TransformPoint(first.rect.center));
        return center + new Vector2(anchor.x * Pitch.x, -anchor.y * Pitch.y);
    }

    internal bool Pointer(Vector2 screen, Camera camera, out Vector2 local)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(objects, screen, camera, out local);
        return RectTransformUtility.RectangleContainsScreenPoint(viewport, screen, camera);
    }

    internal bool Preview(BackpackPiece piece, Vector2 local, bool inside, out Vector2Int anchor)
        => PreviewShape(piece.Shape, piece, local, inside, out anchor);

    protected Vector2Int SnapAnchor(Vector2 local)
    {
        Vector2 delta = local - Position(Vector2Int.zero);
        return new Vector2Int(Mathf.RoundToInt(delta.x / Pitch.x), Mathf.RoundToInt(-delta.y / Pitch.y));
    }

    private bool PreviewShape(List<Vector2Int> shape, BackpackPiece piece, Vector2 local, bool inside, out Vector2Int anchor)
    {
        ClearPreview();
        anchor = SnapAnchor(local);
        if (!inside || CheckPlacement(shape, anchor, piece) != Placement.Valid) return false;
        foreach (var offset in shape)
        {
            var p = anchor + offset;
            var image = cells[p.y * grid.constraintCount + p.x];
            highlighted.Add(image, (image.color, image.sprite));
            // 暖色格底会把浅蓝色乘成灰色，预览期间临时移除底图。
            if (occupiedSlot) image.sprite = null;
            image.color = new Color(0.55f, 0.83f, 1f);
        }
        return true;
    }

    internal void ClearPreview()
    {
        foreach (var pair in highlighted)
        {
            if (!pair.Key) continue;
            pair.Key.sprite = pair.Value.sprite;
            pair.Key.color = pair.Value.color;
        }
        highlighted.Clear();
    }
}
