using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public sealed class PanelPopupChest : PanelInventoryBase
{
    [SerializeField, Tooltip("将选中物品带入背包的按钮。")] private Button bringButton;
    [SerializeField, Tooltip("按占用格数从大到小将物品带入背包的按钮。")] private Button bringAllButton;
    [SerializeField] private GameObject itemInfo, emptyHint;
    [SerializeField] private RectTransform selectionGlints;
    private PanelPopupBackage destination;
    private bool startingItems, alreadyCollected;

    // 这两张图的透明留白较多，格子和详情用同一放大比例。
    internal override float IconScale(ChestCatalog.Item item) =>
        item is ChestCatalog.SpeedBoost || item == Catalog.GetItem(GameDataConfig.ItemType.FastGrowthGrassSeed)
            ? 1.24f : 1f;

    protected override string DefaultDescription(ChestCatalog.Item item) =>
        item is ChestCatalog.SpeedBoost ? "使用后提升移动速度。" : base.DefaultDescription(item);

    protected override void OnInit()
    {
        base.OnInit();
        bringButton.onClick.AddListener(BringSelected);
        bringAllButton.onClick.AddListener(BringAll);
    }

    protected override void RefreshButtons(BackpackPiece piece)
    {
        bringButton.interactable = destination && piece;
        bringAllButton.interactable = destination && pieces.Count > 0;
        itemInfo.SetActive(piece);
        emptyHint.SetActive(pieces.Count == 0);
        selectionGlints.gameObject.SetActive(piece);
        selectionGlints.SetParent(piece ? piece.transform : transform, false);
        if (!piece) return;

        // 闪光跟随选中物品的外沿，点击仍交给下面各个实际占用的格子。
        Vector2Int extent = Vector2Int.zero;
        foreach (var offset in piece.Shape) extent = Vector2Int.Max(extent, offset);
        Vector2 span = Vector2.Scale(extent, Pitch);
        selectionGlints.sizeDelta = CellSize + span;
        selectionGlints.anchoredPosition = new Vector2(span.x, -span.y) * 0.5f;
    }

    protected override void OnShow()
    {
        base.OnShow();
        RefreshSelection();
    }

    private void RefreshSelection()
    {
        ShowDetails(selected ? selected : pieces.Count > 0 ? pieces[0] : null);
    }

    internal void InitializeChest(Vector2Int capacity, IReadOnlyList<ChestCatalog.Loot> loot,
        IReadOnlyList<Vector2Int> capacityCells, PanelPopupBackage backpack,
        bool startingItems = false, bool alreadyCollected = false)
    {
        this.startingItems = startingItems;
        this.alreadyCollected = alreadyCollected;
        destination = backpack;
        ConfigureGrid(capacity, capacityCells);
        if (loot != null)
        {
            foreach (var entry in loot)
                if (!TryAdd(entry.Resolve(Catalog), entry.Label(Catalog), entry.quantity, entry.anchor))
                    Debug.LogWarning("宝箱中有物品无法按保存的位置放入，请检查物品配置或重新生成关卡宝箱。", this);
        }
    }

    internal void BringSelected()
    {
        if (selected && destination && BringPiece(selected))
            RefreshSelection();
    }

    private void BringAll()
    {
        if (!destination || !player) return;

        var ordered = pieces.OrderByDescending(piece => piece.Shape.Count).ToArray();
        bool transferred = false;
        foreach (var piece in ordered)
            transferred |= BringPiece(piece);

        if (transferred)
            RefreshSelection();
    }

    private bool BringPiece(BackpackPiece piece)
    {
        int transferred = destination.StoreUpTo(piece.Item, piece.DisplayName, piece.Quantity, player,
            startingItems, alreadyCollected);
        if (transferred <= 0) return false;

        RemoveUnits(piece, transferred);
        return true;
    }
}
