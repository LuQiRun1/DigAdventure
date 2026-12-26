using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class PanelPopupChest : PanelInventoryBase
{
    [SerializeField, Tooltip("将选中物品带入背包的按钮。")] private Button bringButton;
    private PanelPopupBackage destination;

    protected override void OnInit()
    {
        base.OnInit();
        bringButton.onClick.AddListener(BringSelected);
    }

    protected override void RefreshButtons(BackpackPiece piece) => bringButton.interactable = piece;

    internal void InitializeChest(Vector2Int capacity, IReadOnlyList<ChestCatalog.Loot> loot,
        IReadOnlyList<Vector2Int> capacityCells, PanelPopupBackage backpack)
    {
        destination = backpack;
        ConfigureGrid(capacity, capacityCells);
        var catalog = Resources.Load<ChestCatalog>("ChestCatalog");
        if (loot == null) return;
        foreach (var entry in loot)
            if (!TryAdd(entry.Resolve(catalog), entry.Label(catalog), entry.quantity, entry.anchor))
                Debug.LogWarning("宝箱中有物品无法按保存的位置放入，请检查物品配置或重新生成关卡宝箱。", this);
    }

    internal void BringSelected()
    {
        if (!selected || !destination) return;
        int transferred = destination.StoreUpTo(selected.Item, selected.DisplayName, selected.Quantity, player);
        if (transferred > 0) RemoveSelectedUnit(transferred);
    }
}
