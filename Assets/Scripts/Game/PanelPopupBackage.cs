using UnityEngine;
using UnityEngine.UI;

public sealed class PanelPopupBackage : PanelInventoryBase
{
    [SerializeField, Tooltip("使用选中物品的按钮。")] private Button useButton;
    [SerializeField, Tooltip("丢弃选中物品的按钮。")] private Button discardButton;
    private bool seeded;
    [SerializeField, Min(0), Tooltip("测试用初始金币数量，设为 0 可关闭。")]
    private int startingTestCoins = 100;
    private bool coinsSeeded;

    internal void DepositOnEscape(ChestCatalog catalog) => Warehouse.Load().Deposit(pieces, catalog);

    protected override void OnInit()
    {
        base.OnInit();
        useButton.onClick.AddListener(() => ActOnSelection(false));
        discardButton.onClick.AddListener(() => ActOnSelection(true));
    }

    protected override void OnShow()
    {
        base.OnShow();
        if (player) EnsureStartingItems(player.EquippedShovel);
    }

    protected override void RefreshButtons(BackpackPiece piece)
    {
        useButton.interactable = piece && piece.Item is ChestCatalog.Consumable;
        discardButton.interactable = piece;
    }

    private void ActOnSelection(bool discard)
    {
        if (!player || !selected) return;
        bool completed = discard ? player.DropItem(selected.Item, selected.DisplayName) :
            selected.Item is ChestCatalog.Consumable item && player.UseConsumable(item);
        if (!completed) return;
        RemoveSelectedUnit();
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

    internal bool TryStorePickup(ChestCatalog.Item item, string label, AdventurerView adventurer)
        => StoreUpTo(item, label, 1, adventurer) == 1;

    internal int StoreUpTo(ChestCatalog.Item item, string label, int requested, AdventurerView adventurer)
    {
        if (item == null || requested <= 0 || !adventurer) return 0;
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
        RefreshSelectedQuantity();
        return stored;
    }
}
