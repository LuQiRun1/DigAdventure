using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class PanelHomeBackpack : PanelInventoryBase, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private RectTransform stockRow;
    [SerializeField] private Button previous, next;
    [SerializeField] private Text pages, hint;
    [SerializeField] private Image dragIcon;
    [SerializeField] private Sprite stockSlot;
    [Header("格子与拖放反馈")]
    [SerializeField] private Sprite lockedSlot, availableSlot, originSlot, validSlot, invalidSlot;
    [SerializeField] private Image badge;
    [SerializeField] private Sprite check, cross;
    [Header("放回仓库")]
    [SerializeField] private GameObject stockBrowser;
    [SerializeField] private Image returnZone, returnBorder;
    [SerializeField] private Sprite returnIdle, returnHover, dashedBorder, solidBorder;

    private readonly List<Warehouse.Entry> entries = new List<Warehouse.Entry>();
    private readonly List<RectTransform> trail = new List<RectTransform>();
    private readonly List<Image> origin = new List<Image>();
    private readonly List<Image> preview = new List<Image>();
    private Color hintColor;
    private string placeHint;
    private Vector2Int extent;
    private Warehouse inventory;
    private Warehouse.Entry focused, dragging, lastStockClick;
    private BackpackPiece moving;
    private List<Vector2Int> shape;
    private ScrollRect scroll;
    private Vector2 grab, dragStart, iconOffset, dragPosition;
    private Camera dragCamera;
    private float edgeStart;
    private int edgeDirection;
    private int page, pointerId;
    private int PageSize => stockRow.childCount;
    private int PageCount => Mathf.Max(1, (entries.Count + PageSize - 1) / PageSize);

    internal override float IconScale(ChestCatalog.Item item) =>
        item is ChestCatalog.SpeedBoost || item == Catalog.GetItem(GameDataConfig.ItemType.FastGrowthGrassSeed)
            ? 1.25f : 1f;

    protected override string DefaultDescription(ChestCatalog.Item item) =>
        item is ChestCatalog.SpeedBoost potion
            ? $"移动速度提升 {potion.BonusSpeed:0.##}，持续 {potion.Duration:0.##} 秒"
            : base.DefaultDescription(item);

    protected override void OnInit()
    {
        base.OnInit();
        hintColor = hint.color;
        scroll = GetComponentInChildren<ScrollRect>(true);
        for (int i = 0; i < PageSize; i++)
        {
            int index = i;
            stockRow.GetChild(i).GetComponent<Button>().onClick.AddListener(() => ClickStock(index));
        }
        previous.onClick.AddListener(() => ChangePage(-1));
        next.onClick.AddListener(() => ChangePage(1));
        dragIcon.gameObject.SetActive(false);
    }

    protected override void OnShow()
    {
        // Content 顶部对齐。直接复位，避免设置 normalizedPosition 提前触发
        // Canvas 布局，导致首次打开时物品按尚未排版的格子定位。
        scroll.StopMovement();
        scroll.content.anchoredPosition = Vector2.zero;
        base.OnShow();
        inventory = Warehouse.Load();
        RestorePrepared(inventory);
        RefreshSlots();
        page = 0;
        RefreshStock();
        if (pieces.Count > 0) ShowDetails(pieces[0]);
        else if (entries.Count > 0) SelectStock(0);
        else ShowDetails(null);
    }

    protected override void OnHide()
    {
        CancelDrag();
        base.OnHide();
        foreach (var piece in pieces)
        {
            piece.gameObject.SetActive(false);
            Destroy(piece.gameObject);
        }
        pieces.Clear();
        entries.Clear();
        focused = null;
        ShowDetails(null);
    }

    private void RefreshSlots()
    {
        for (int i = 0; i < Cells.Count; i++)
        {
            bool locked = !IsSlotUnlocked(i);
            Cells[i].overrideSprite = locked ? lockedSlot : null;
            Cells[i].raycastTarget = locked;
        }
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left || e.dragging || dragging != null) return;
        // 仅响应在同一个锁格按下、抬起的点击。滚动和物品拖拽仍由原组件处理。
        var hit = e.pointerPressRaycast.gameObject;
        if (!hit || hit != e.pointerCurrentRaycast.gameObject || hit.transform.parent != scroll.content) return;
        int index = hit.transform.GetSiblingIndex();
        if (index >= Cells.Count || IsSlotUnlocked(index)) return;

        var popup = GetPanel(ViewManager.ExpandBackpack);
        if (!popup || popup.gameObject.activeSelf) return;
        lastStockClick = null;
        scroll.StopMovement();
        var cell = new Vector2Int(index % Columns, index / Columns);
        popup.Show(cell, UnlockedSlotCount, inventory.coins, () => UnlockSlot(index));
    }

    private bool UnlockSlot(int index)
    {
        if (!isActiveAndEnabled || !TryUnlockSlot(inventory, index)) return false;
        RefreshSlots();
        return true;
    }

    private string Counts(Warehouse.Entry entry) =>
        $"已携带 {inventory.Carried(entry)}     仓库剩余 {inventory.Remaining(entry)}";

    protected override string QuantityText(BackpackPiece piece) => Counts(Warehouse.Identify(Catalog, piece.Item));

    protected override void RefreshButtons(BackpackPiece piece)
    {
        lastStockClick = null;
        if (focused == null) return;
        focused = null;
        DrawPage();
    }

    private void SelectStock(int index)
    {
        int slot = page * PageSize + index;
        if (index < 0 || slot >= entries.Count || dragging != null) return;
        ShowDetails(null);
        focused = entries[slot];
        DisplayItem(focused.Resolve(Catalog), focused.Label(Catalog), Counts(focused));
        DrawPage();
    }

    private void ClickStock(int index)
    {
        int slot = page * PageSize + index;
        if (dragging != null || slot >= entries.Count) return;
        var entry = entries[slot];
        // 自动选中和拖拽不计入连点，库存耗尽后补位的物品也需要先选中。
        if (lastStockClick != entry)
        {
            SelectStock(index);
            lastStockClick = entry;
            return;
        }

        if (inventory.Remaining(entry) < 1) return;
        var item = entry.Resolve(Catalog);
        var piece = pieces.Find(p => p.Item == item && p.Quantity < item.StackLimit);
        if (piece)
            piece.AddToStack(1);
        else if (TryAdd(item, entry.Label(Catalog)))
            piece = pieces[pieces.Count - 1];
        else
        {
            Hub.Game.ShowToast("背包空间不足，无法带入");
            return;
        }

        inventory.SavePrepared(pieces, Catalog);
        RefreshStock();
        if (inventory.Remaining(entry) > 0)
            DisplayItem(item, entry.Label(Catalog), Counts(entry));
        else
            ShowDetails(piece);
    }

    private void RefreshStock()
    {
        entries.Clear();
        foreach (var entry in inventory.items)
            if (entry.type != GameDataConfig.ItemType.Coin && inventory.Remaining(entry) > 0 &&
                entry.Resolve(Catalog) != null) entries.Add(entry);
        page = Mathf.Clamp(page, 0, PageCount - 1);
        ResetHint();
        DrawPage();
    }

    private void ResetHint()
    {
        hint.color = hintColor;
        hint.text = entries.Count > 0 ? "连续点击同一道具可逐个带入，也可拖放" :
            pieces.Count > 0 ? "将背包物品拖到下方可放回仓库" : "仓库暂无物品，可前往商店购买";
    }

    private void ChangePage(int delta)
    {
        if (dragging != null) return;
        page = Mathf.Clamp(page + delta, 0, PageCount - 1);
        SelectStock(0);
    }

    private void DrawPage()
    {
        previous.gameObject.SetActive(page > 0);
        next.gameObject.SetActive(page + 1 < PageCount);
        pages.text = "";
        for (int i = 0; i < PageCount; i++)
            pages.text += i == page ? "<color=#006B59>●</color> " : "● ";
        for (int i = 0; i < PageSize; i++)
        {
            int index = page * PageSize + i;
            var entry = index < entries.Count ? entries[index] : null;
            var card = stockRow.GetChild(i);
            var button = card.GetComponent<Button>();
            button.interactable = entry != null;
            button.image.sprite = entry != null && focused == entry ? SelectedSlot : stockSlot;
            var icon = card.Find("Icon").GetComponent<Image>();
            var item = entry?.Resolve(Catalog);
            icon.sprite = item?.PreviewSprite;
            icon.rectTransform.localScale = Vector3.one * IconScale(item);
            icon.enabled = icon.sprite;
            card.Find("Quantity").GetComponent<Text>().text = entry == null ? "" : $"×{inventory.Remaining(entry)}";
        }
    }

    public void OnBeginDrag(PointerEventData e)
    {
        if (dragging != null || e.button != PointerEventData.InputButton.Left) return;
        var hit = e.pointerPressRaycast.gameObject;
        var card = hit ? hit.GetComponentInParent<Button>() : null;
        if (!card || card.transform.parent != stockRow || !card.interactable) return;
        SelectStock(card.transform.GetSiblingIndex());
        BeginDrag(focused, null, e);
    }

    internal void BeginMove(BackpackPiece piece, PointerEventData e)
    {
        if (dragging != null) return;
        ShowDetails(piece);
        BeginDrag(Warehouse.Identify(Catalog, piece.Item), piece, e);
    }

    private void BeginDrag(Warehouse.Entry entry, BackpackPiece piece, PointerEventData e)
    {
        pointerId = e.pointerId;
        dragCamera = e.pressEventCamera;
        scroll.StopMovement();
        dragging = entry;
        moving = piece;
        var item = entry.Resolve(Catalog);
        shape = ShapeOf(item);
        placeHint = "松手放置" + entry.Label(Catalog);
        extent = Vector2Int.zero;
        foreach (var offset in shape) extent = Vector2Int.Max(extent, offset);
        Vector2 extra = Vector2.Scale(extent, Pitch);
        var center = new Vector2(extra.x, -extra.y) / 2;
        grab = center;
        if (moving)
        {
            Pointer(e.pressPosition, e.pressEventCamera, out var point);
            grab = point - Position(moving.Anchor);
            moving.GetComponent<CanvasGroup>().alpha = 0.3f;
            ShowFootprint(origin, moving.Anchor, originSlot);
            stockBrowser.SetActive(false);
            returnZone.gameObject.SetActive(true);
        }
        for (int i = 0; i < Cells.Count; i++)
            if (IsSlotUnlocked(i)) Cells[i].overrideSprite = availableSlot;
        foreach (var other in pieces)
        {
            if (other == moving) continue;
            foreach (var offset in other.Shape)
            {
                var p = other.Anchor + offset;
                Cells[p.y * Columns + p.x].overrideSprite = null;
            }
        }
        iconOffset = center - grab;
        dragIcon.sprite = item.PreviewSprite;
        dragIcon.rectTransform.sizeDelta = (CellSize + extra - Vector2.one * 6) * IconScale(item);
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)dragIcon.transform.parent,
            e.pressPosition, e.pressEventCamera, out dragStart);
        dragIcon.gameObject.SetActive(true);
        OnDrag(e);
    }

    // 预览画在物品上层。矩形合并为一块，异形逐格绘制，空洞不参与覆盖。
    private void ShowFootprint(List<Image> pool, Vector2Int anchor, Sprite sprite)
    {
        bool rectangle = (extent.x + 1) * (extent.y + 1) == shape.Count;
        int count = rectangle ? 1 : shape.Count;
        Vector2 extra = rectangle ? Vector2.Scale(extent, Pitch) : Vector2.zero;
        while (pool.Count < count)
        {
            var image = new GameObject("DragFootprint", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(ItemLayer, false);
            image.raycastTarget = false;
            pool.Add(image);
        }
        for (int i = 0; i < count; i++)
        {
            var image = pool[i];
            if (!image.gameObject.activeSelf || image.sprite == null)
            {
                image.gameObject.SetActive(true);
                image.transform.SetAsLastSibling();
            }
            image.sprite = sprite;
            image.rectTransform.sizeDelta = CellSize + extra;
            image.rectTransform.localPosition = Position(anchor + shape[i]) + new Vector2(extra.x, -extra.y) / 2;
        }
    }

    private static void HideFootprint(List<Image> pool)
    {
        foreach (var image in pool) image.gameObject.SetActive(false);
    }

    private bool OverReturnZone(Vector2 screen) => moving &&
        RectTransformUtility.RectangleContainsScreenPoint(returnZone.rectTransform, screen, dragCamera);

    private Placement Target(Vector2 screen, out Vector2Int anchor, out bool inside)
    {
        inside = Pointer(screen, dragCamera, out var local);
        anchor = SnapAnchor(local - grab);
        return inside ? CheckPlacement(shape, anchor, moving) : Placement.Outside;
    }

    private void RefreshTarget()
    {
        var result = Target(dragPosition, out var anchor, out bool inside);
        bool valid = result == Placement.Valid;
        bool returning = OverReturnZone(dragPosition);
        if (moving)
        {
            returnZone.sprite = returning ? returnHover : returnIdle;
            returnBorder.sprite = returning ? solidBorder : dashedBorder;
        }
        badge.enabled = inside;
        if (inside)
        {
            ShowFootprint(preview, anchor, valid ? validSlot : invalidSlot);
            badge.sprite = valid ? check : cross;
        }
        else HideFootprint(preview);

        hint.color = returning || valid ? new Color32(0, 106, 83, 255) :
            inside ? new Color32(151, 54, 24, 255) : hintColor;
        if (returning) hint.text = "松手即可放回仓库";
        else if (!inside) hint.text = moving ? "拖至空格或放回仓库" : "拖至已解锁的空格";
        else if (valid) hint.text = placeHint;
        else if (result == Placement.Occupied) hint.text = "格子已被占用，无法放置";
        else if (result == Placement.Locked) hint.text = "格子未解锁，无法放置";
        else hint.text = "超出背包范围，无法放置";
    }

    public void OnDrag(PointerEventData e)
    {
        if (dragging == null || pointerId != e.pointerId) return;
        dragPosition = e.position;
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)dragIcon.transform.parent,
            dragPosition, dragCamera, out var point);
        dragIcon.rectTransform.anchoredPosition = point + iconOffset;
        if (!moving) DrawTrail(point);
        RefreshTarget();

        // 从仓库穿过下边缘时先短暂停留，避免掠过时误滚动。
        var viewport = scroll.viewport;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, dragPosition, dragCamera, out var cursor);
        int direction = 0;
        if (viewport.rect.Contains(cursor))
        {
            float margin = CellSize.y * 0.55f;
            if (cursor.y > viewport.rect.yMax - margin) direction = 1;
            else if (cursor.y < viewport.rect.yMin + margin) direction = -1;
        }
        if (direction == edgeDirection) return;
        edgeDirection = direction;
        edgeStart = Time.unscaledTime;
    }

    private void Update()
    {
        if (dragging == null || edgeDirection == 0 || Time.unscaledTime - edgeStart < 0.2f) return;
        float overflow = scroll.content.rect.height - scroll.viewport.rect.height;
        if (overflow <= 0f) return;
        float current = scroll.verticalNormalizedPosition;
        float target = Mathf.Clamp01(current + edgeDirection * 3f * Pitch.y * Time.unscaledDeltaTime / overflow);
        if (Mathf.Approximately(current, target)) return;
        scroll.verticalNormalizedPosition = target;
        RefreshTarget();
    }

    private void DrawTrail(Vector2 end)
    {
        int count = Mathf.Min(26, Mathf.FloorToInt(Vector2.Distance(dragStart, end) / 24f));
        while (trail.Count < count)
        {
            var dot = Instantiate(pages, dragIcon.transform.parent);
            dot.name = "TrailDot";
            dot.text = "●";
            dot.color = new Color32(255, 238, 119, 255);
            dot.rectTransform.sizeDelta = new Vector2(16, 16);
            dot.resizeTextMinSize = 8;
            dot.resizeTextMaxSize = 13;
            dot.raycastTarget = false;
            dot.transform.SetSiblingIndex(dragIcon.transform.GetSiblingIndex());
            trail.Add(dot.rectTransform);
        }
        for (int i = 0; i < trail.Count; i++)
        {
            trail[i].gameObject.SetActive(i < count);
            if (i >= count) continue;
            float t = (i + 1f) / (count + 1f);
            trail[i].anchoredPosition = Vector2.Lerp(dragStart, end, t) +
                Vector2.up * (Mathf.Min(90f, count * 5f) * 4f * t * (1f - t));
        }
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (dragging == null || pointerId != e.pointerId) return;
        var entry = dragging;
        var piece = moving;
        bool returnToStock = OverReturnZone(e.position);
        bool valid = Target(e.position, out var anchor, out _) == Placement.Valid;
        CancelDrag();
        if (returnToStock)
        {
            RemoveUnits(piece, piece.Quantity);
        }
        else if (!valid) return;
        else if (piece) piece.MoveTo(anchor);
        else
        {
            if (inventory.Remaining(entry) < 1 || !TryAdd(entry.Resolve(Catalog), entry.Label(Catalog), 1, anchor)) return;
            piece = pieces[pieces.Count - 1];
        }
        inventory.SavePrepared(pieces, Catalog);
        RefreshStock();
        if (!returnToStock) ShowDetails(piece);
        else
        {
            int index = entries.IndexOf(Warehouse.Find(inventory.items, entry));
            page = index / PageSize;
            SelectStock(index % PageSize);
        }
    }

    private void CancelDrag()
    {
        if (dragging == null) return;
        if (moving)
        {
            moving.GetComponent<CanvasGroup>().alpha = 1;
            returnZone.gameObject.SetActive(false);
            stockBrowser.SetActive(true);
        }
        RefreshSlots();
        HideFootprint(origin);
        HideFootprint(preview);
        ResetHint();
        dragging = null;
        dragCamera = null;
        edgeDirection = 0;
        moving = null;
        dragIcon.gameObject.SetActive(false);
        foreach (var dot in trail) dot.gameObject.SetActive(false);
    }
}
