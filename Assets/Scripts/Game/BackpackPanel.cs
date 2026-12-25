using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class BackpackPanel : MonoBehaviour
{
    private readonly List<Image> cells = new List<Image>();
    private readonly List<BackpackPiece> pieces = new List<BackpackPiece>();
    private readonly Dictionary<Image, Color> highlighted = new Dictionary<Image, Color>();
    private RectTransform content, objects, viewport;
    private GridLayoutGroup grid;
    [SerializeField] private Image detailIcon;
    private Vector3 detailIconBaseScale;
    private Coroutine detailIconAnimation;
    [SerializeField] private Text detailName, detailQuantity, detailDescription;
    private BackpackPiece selected;
    [SerializeField] private Button useButton, discardButton;
    [SerializeField] private Button bringButton;
    internal bool IsChest => bringButton;
    private BackpackPanel destination;
    private HashSet<Vector2Int> availableCells;
    private AdventurerView player;
    private bool seeded;
    [SerializeField, Min(0), Tooltip("测试用初始金币数量，设为 0 可关闭。")]
    private int startingTestCoins = 100;
    private bool coinsSeeded;
    public static BackpackPanel OpenPanel { get; private set; }
    internal Vector2 Pitch => grid.cellSize + grid.spacing;
    internal Vector2 CellSize => grid.cellSize;

    private void Awake() => EnsureInitialized();

    private void EnsureInitialized()
    {
        if (grid) return;
        detailIcon.preserveAspect = true;
        detailIconBaseScale = detailIcon.rectTransform.localScale;
        if (IsChest) bringButton.onClick.AddListener(BringSelected);
        else
        {
            useButton.onClick.AddListener(() => ActOnSelection(false));
            discardButton.onClick.AddListener(() => ActOnSelection(true));
        }
        ShowDetails(null);
        var scroll = GetComponentInChildren<ScrollRect>(true);
        content = scroll.content;
        viewport = scroll.viewport;
        grid = content.GetComponent<GridLayoutGroup>();
        foreach (RectTransform child in content)
            cells.Add(child.GetComponentInChildren<Image>(true));
        objects = (RectTransform)transform.Find("object");
        objects.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        objects.SetParent(content, false);
        objects.anchorMin = Vector2.zero;
        objects.anchorMax = Vector2.one;
        objects.offsetMin = objects.offsetMax = Vector2.zero;
        transform.Find("closeBtn").GetComponent<Button>().onClick.AddListener(Close);
    }

    public void Open(ChestCatalog.Shovel shovel, AdventurerView adventurer = null)
    {
        gameObject.SetActive(true);
        player = adventurer;
        OpenPanel = this;
        int rows = Mathf.CeilToInt((float)cells.Count / grid.constraintCount);
        content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
            Mathf.Max(viewport.rect.height, grid.padding.vertical + rows * Pitch.y - grid.spacing.y));
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        foreach (var piece in pieces)
            piece.transform.localPosition = Position(piece.Anchor);
        if (!IsChest) EnsureStartingItems(shovel);
        if (selected) detailQuantity.text = selected.Quantity.ToString();
    }

    private void EnsureStartingItems(ChestCatalog.Shovel shovel)
    {
        if (!seeded && shovel != null) seeded = TryAdd(shovel, shovel.DisplayName);
        if (!coinsSeeded && startingTestCoins > 0)
        {
            var catalog = Resources.Load<ChestCatalog>("ChestCatalog");
            if (catalog)
            {
                var coin = catalog.GetItem(GameDataConfig.ItemType.Coin);
                int remaining = startingTestCoins;
                while (remaining > 0)
                {
                    int stack = Mathf.Min(remaining, coin.StackLimit);
                    if (!TryAdd(coin, "金币", stack)) break;
                    remaining -= stack;
                }
                coinsSeeded = true;
                if (remaining > 0) Debug.LogWarning($"背包空间不足，未放入 {remaining} 个测试金币。", this);
            }
        }
    }

    internal void InitializeChest(Vector2Int capacity, IReadOnlyList<ChestCatalog.Loot> loot, IReadOnlyList<Vector2Int> capacityCells, BackpackPanel backpack, AdventurerView adventurer)
    {
        EnsureInitialized();
        destination = backpack;
        grid.constraintCount = Mathf.Max(1, capacity.x);
        int count = grid.constraintCount * Mathf.Max(1, capacity.y);
        while (cells.Count < count)
        {
            var clone = Instantiate(content.GetChild(0), content);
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
        Open(null, adventurer);
        var catalog = Resources.Load<ChestCatalog>("ChestCatalog");
        if (loot == null) return;
        foreach (var entry in loot)
            if (!TryAdd(entry.Resolve(catalog), entry.Label(catalog), entry.quantity, entry.anchor))
                Debug.LogWarning("宝箱中有物品无法按保存的位置放入，请检查物品配置或重新生成关卡宝箱。", this);
    }

    internal bool ContainsItem(ChestCatalog.Item item)
    {
        foreach (var piece in pieces)
            if (piece.Item == item && piece.Quantity > 0) return true;
        return false;
    }

    internal void BringSelected()
    {
        if (!selected || !destination) return;
        int transferred = destination.StoreUpTo(selected.Item, selected.DisplayName, selected.Quantity, player);
        if (transferred > 0) RemoveSelectedUnit(transferred);
    }

    internal bool TryStorePickup(ChestCatalog.Item item, string label, AdventurerView adventurer)
        => StoreUpTo(item, label, 1, adventurer) == 1;

    private int StoreUpTo(ChestCatalog.Item item, string label, int requested, AdventurerView adventurer)
    {
        if (item == null || requested <= 0 || !adventurer) return 0;
        EnsureInitialized();
        EnsureStartingItems(adventurer.EquippedShovel);
        int remaining = requested;
        foreach (var piece in pieces)
        {
            if (piece.Item == item) remaining -= piece.AddToStack(remaining);
            if (remaining == 0) break;
        }
        while (remaining > 0)
        {
            int quantity = Mathf.Min(remaining, item.StackLimit);
            if (!TryAdd(item, label, quantity)) break;
            remaining -= quantity;
        }
        int stored = requested - remaining;
        if (stored > 0 && item is ChestCatalog.Shovel shovel && adventurer.EquippedShovel == null)
            adventurer.TryEquipShovel(shovel);
        if (selected) detailQuantity.text = selected.Quantity.ToString();
        return stored;
    }

    public void Close() => gameObject.SetActive(false);
    private void OnDisable()
    {
        if (OpenPanel == this) OpenPanel = null;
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

    private void ActOnSelection(bool discard)
    {
        if (!player || !selected) return;
        bool completed = discard ? player.DropItem(selected.Item, selected.DisplayName) :
            selected.Item is ChestCatalog.Consumable item && player.UseConsumable(item);
        if (!completed) return;
        RemoveSelectedUnit();
    }

    private void RemoveSelectedUnit(int quantity = 1)
    {
        if (selected.Take(quantity) == 0)
        {
            pieces.Remove(selected);
            Destroy(selected.gameObject);
            selected = null;
        }
        ShowDetails(selected);
    }

    internal void ShowDetails(BackpackPiece piece)
    {
        selected = piece;
        if (IsChest) bringButton.interactable = piece;
        else
        {
            useButton.interactable = piece && piece.Item is ChestCatalog.Consumable;
            discardButton.interactable = piece;
        }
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
