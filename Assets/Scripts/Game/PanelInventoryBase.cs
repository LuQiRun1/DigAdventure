using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public abstract class PanelInventoryBase : PanelBase, ICanvasElement
{
    private readonly List<Image> cells = new List<Image>();
    protected readonly List<BackpackPiece> pieces = new List<BackpackPiece>();
    private readonly Dictionary<Image, Color> highlighted = new Dictionary<Image, Color>();
    private RectTransform content, objects, viewport;
    private GridLayoutGroup grid;
    [SerializeField] private Image detailIcon;
    private Vector3 detailIconBaseScale;
    private Coroutine detailIconAnimation;
    [SerializeField] private Text detailName, detailQuantity, detailDescription;
    protected BackpackPiece selected { get; private set; }
    private HashSet<Vector2Int> availableCells;
    protected AdventurerView player { get; private set; }
    internal Vector2 Pitch => grid.cellSize + grid.spacing;
    internal Vector2 CellSize => grid.cellSize;
    internal Font ItemFont => detailName.font;

    protected override void OnInit()
    {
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
        transform.Find("CloseButton").GetComponent<Button>().onClick.AddListener(Close);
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
        if (selected) detailQuantity.text = selected.Quantity.ToString();
    }

    protected void ConfigureGrid(Vector2Int capacity, IReadOnlyList<Vector2Int> capacityCells)
    {
        grid.constraintCount = Mathf.Max(1, capacity.x);
        int count = grid.constraintCount * Mathf.Max(1, capacity.y);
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
            bool available = availableCells.Contains(new Vector2Int(i % grid.constraintCount, i / grid.constraintCount));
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

    public bool TryAdd(ChestCatalog.Item item, string label, int quantity = 1, Vector2Int? savedAnchor = null)
    {
        if (item == null || quantity < 1 || quantity > item.StackLimit) return false;
        var shape = new List<Vector2Int>();
        for (int y = 0; y < ChestCatalog.ShapeSize; y++)
            for (int x = 0; x < ChestCatalog.ShapeSize; x++)
                if (item.Occupies(x, y)) shape.Add(new Vector2Int(x, y));
        if (shape.Count == 0) return false;
        Vector2Int min = shape[0];
        foreach (var offset in shape) min = Vector2Int.Min(min, offset);
        for (int i = 0; i < shape.Count; i++) shape[i] -= min;
        for (int i = 0; i < cells.Count; i++)
        {
            var anchor = new Vector2Int(i % grid.constraintCount, i / grid.constraintCount);
            if (savedAnchor.HasValue && anchor != savedAnchor.Value) continue;
            if (!Fits(shape, anchor, null)) continue;
            var obj = new GameObject(label, typeof(RectTransform), typeof(CanvasGroup), typeof(BackpackPiece));
            obj.transform.SetParent(objects, false);
            var piece = obj.GetComponent<BackpackPiece>();
            piece.Build(this, shape, anchor, label, item, quantity);
            pieces.Add(piece);
            return true;
        }
        return false;
    }

    protected void RemoveSelectedUnit(int quantity = 1)
    {
        if (selected.Take(quantity) == 0)
        {
            pieces.Remove(selected);
            Destroy(selected.gameObject);
            selected = null;
        }
        ShowDetails(selected);
    }

    protected abstract void RefreshButtons(BackpackPiece piece);

    internal void ShowDetails(BackpackPiece piece)
    {
        selected = piece;
        RefreshButtons(piece);
        detailIcon.sprite = piece ? piece.Item.PreviewSprite : null;
        detailIcon.enabled = detailIcon.sprite != null;
        detailName.text = piece ? piece.DisplayName : "";
        detailQuantity.text = piece ? piece.Quantity.ToString() : "";
        detailDescription.text = piece ? piece.Item.Description : "";
        ResetDetailIconAnimation();
        if (detailIcon.enabled)
            detailIconAnimation = StartCoroutine(AnimateDetailIcon());
    }

    private IEnumerator AnimateDetailIcon()
    {
        const float duration = 0.16f;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float t = 1f - elapsed / duration;
            detailIcon.rectTransform.localScale = detailIconBaseScale * (1f - 0.14f * t * t);
            yield return null;
        }
        detailIcon.rectTransform.localScale = detailIconBaseScale;
        detailIconAnimation = null;
    }

    private void ResetDetailIconAnimation()
    {
        if (detailIconAnimation == null) return;
        StopCoroutine(detailIconAnimation);
        detailIconAnimation = null;
        detailIcon.rectTransform.localScale = detailIconBaseScale;
    }

    private bool Fits(List<Vector2Int> shape, Vector2Int anchor, BackpackPiece self)
    {
        foreach (var offset in shape)
        {
            var pos = anchor + offset;
            if (availableCells != null && !availableCells.Contains(pos)) return false;
            if (pos.x < 0 || pos.x >= grid.constraintCount || pos.y < 0 ||
                pos.y * grid.constraintCount + pos.x >= cells.Count) return false;
            foreach (var piece in pieces)
                if (piece != self && piece.Shape.Contains(pos - piece.Anchor)) return false;
        }
        return true;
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
    {
        ClearPreview();
        Vector2 delta = local - Position(Vector2Int.zero);
        anchor = new Vector2Int(Mathf.RoundToInt(delta.x / Pitch.x), Mathf.RoundToInt(-delta.y / Pitch.y));
        if (!inside || !Fits(piece.Shape, anchor, piece)) return false;
        foreach (var offset in piece.Shape)
        {
            var p = anchor + offset;
            var image = cells[p.y * grid.constraintCount + p.x];
            highlighted.Add(image, image.color);
            image.color = new Color(0.55f, 0.83f, 1f);
        }
        return true;
    }

    internal void ClearPreview()
    {
        foreach (var pair in highlighted) if (pair.Key) pair.Key.color = pair.Value;
        highlighted.Clear();
    }
}
