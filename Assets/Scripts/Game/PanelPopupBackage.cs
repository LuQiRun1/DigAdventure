using UnityEngine;
using UnityEngine.UI;

public sealed class PanelPopupBackage : PanelInventoryBase
{
    internal event System.Action ContentsChanged;
    [SerializeField, Tooltip("使用选中物品的按钮。")] private Button useButton;
    [SerializeField, Tooltip("丢弃选中物品的按钮。")] private Button discardButton;
    [SerializeField, Min(0), Tooltip("测试用初始金币数量，设为 0 可关闭。")]
    private int startingTestCoins = 100;

    internal void DepositOnEscape(ChestCatalog catalog, System.Collections.Generic.List<Warehouse.Entry> gained,
        System.Collections.Generic.List<Warehouse.Entry> consumed, bool survival = false)
    {
        if (!survival) { Warehouse.Load().Deposit(pieces, catalog, gained, consumed); return; }
        var coins = new System.Collections.Generic.List<BackpackPiece>();
        var coin = catalog.GetItem(GameDataConfig.ItemType.Coin);
        foreach (var piece in pieces)
            if (piece.Item == coin) coins.Add(piece);
        Warehouse.Load().Deposit(coins, catalog, gained, consumed);
    }

    protected override void OnInit()
    {
        base.OnInit();
        useButton.onClick.AddListener(() => ActOnSelection(false));
        discardButton.onClick.AddListener(() => ActOnSelection(true));
    }

    protected override void OnShow()
    {
        base.OnShow();
        if (!selected) ShowDetails(pieces.Count > 0 ? pieces[0] : null);
    }

    protected override void RefreshButtons(BackpackPiece piece)
    {
        useButton.interactable = piece && piece.Item is ChestCatalog.Consumable;
        discardButton.interactable = piece;
    }

    private void ActOnSelection(bool discard)
    {
        if (!player || !selected) return;
        if (!discard)
        {
            TryUse(selected);
            return;
        }
        if (!player.DropItem(selected.Item, selected.DisplayName, selected.StartingQuantity > 0)) return;
        RemoveSelectedUnit();
        ContentsChanged?.Invoke();
    }

    // 快捷栏按道具种类汇总，背包里同一种道具可以分布在多个格子中。
    internal void GetConsumables(System.Collections.Generic.List<ChestCatalog.Consumable> items)
    {
        items.Clear();
        foreach (var piece in pieces)
            if (piece.Item is ChestCatalog.Consumable item && !items.Contains(item)) items.Add(item);
    }

    internal int CountItem(ChestCatalog.Item item)
    {
        int count = 0;
        foreach (var piece in pieces)
            if (piece.Item == item) count += piece.Quantity;
        return count;
    }

    internal bool UseQuickItem(ChestCatalog.Consumable item) =>
        item != null && TryUse(pieces.Find(piece => piece.Item == item));

    private bool TryUse(BackpackPiece piece)
    {
        // 背包隐藏时 player 已清空，快捷使用仍需找到本关角色。
        var adventurer = Hub.Adventurer;
        if (!piece || !(piece.Item is ChestCatalog.Consumable item) || !adventurer ||
            !adventurer.UseConsumable(item)) return false;
        Hub.RecordConsumable(item);
        RemoveUnits(piece, 1);
        if (isActiveAndEnabled) ShowDetails(selected);
        ContentsChanged?.Invoke();
        return true;
    }

    internal bool PrepareRun(Warehouse inventory, SurvivalChallengeConfig survival = null)
    {
        if (survival)
        {
            EnableAllSlots();
            foreach (var supply in survival.StartingItems)
            {
                if (supply.quantity < 1 || supply.item == GameDataConfig.ItemType.Coin) continue;
                var item = Catalog.GetItem(supply.item);
                int remaining = supply.quantity;
                while (remaining > 0)
                {
                    int count = Mathf.Min(item.StackLimit, remaining);
                    if (!TryAdd(item, new ChestCatalog.Loot { type = supply.item }.Label(Catalog), count,
                            startingItems: true)) break;
                    remaining -= count;
                }
            }
            return true;
        }
        RestorePrepared(inventory);
        if (pieces.Exists(piece => piece.Item is ChestCatalog.Shovel)) return true;
        bool hasShovel = false;
        foreach (var stock in inventory.items)
        {
            if (stock.type != GameDataConfig.ItemType.Shovel || stock.quantity < 1 ||
                !(stock.Resolve(Catalog) is ChestCatalog.Shovel shovel)) continue;
            hasShovel = true;
            if (!TryAdd(shovel, shovel.DisplayName, startingItems: true)) continue;
            var entry = Warehouse.Identify(Catalog, shovel);
            entry.quantity = 1;
            entry.anchor = pieces[pieces.Count - 1].Anchor;
            inventory.prepared.Add(entry);
            return true;
        }
        if (hasShovel)
            Debug.Log("背包空间不足，无法携带铲子");
        else
            Hub.Game.ShowToast(Langs.NoAvailableShovel);
        return false;
    }

    internal void EquipPrepared(AdventurerView adventurer, bool survival = false)
    {
        // 整理和自动选铲结束，关卡内拾取仍使用完整背包。
        EnableAllSlots();
        if (survival) return;
        var tool = pieces.Find(piece => piece.Item is ChestCatalog.Shovel);
        if (!tool || !adventurer || !adventurer.TryEquipShovel((ChestCatalog.Shovel)tool.Item))
            throw new System.InvalidOperationException("无法装备探险铲子。");
        foreach (var piece in pieces) Hub.RecordAcquired(piece.Item, piece.Quantity);
        // 测试金币只占用整理完背包后的空位。
        if (startingTestCoins > 0)
        {
            var coin = Catalog.GetItem(GameDataConfig.ItemType.Coin);
            int remaining = startingTestCoins;
            while (remaining > 0)
            {
                int stack = Mathf.Min(remaining, coin.StackLimit);
                if (!TryAdd(coin, "金币", stack, startingItems: true)) break;
                Hub.RecordAcquired(coin, stack);
                remaining -= stack;
            }
        }
    }

    internal bool TryStorePickup(ChestCatalog.Item item, string label, AdventurerView adventurer,
        bool startingItems = false, bool alreadyCollected = false)
        => StoreUpTo(item, label, 1, adventurer, startingItems, alreadyCollected) == 1;

    internal int StoreUpTo(ChestCatalog.Item item, string label, int requested, AdventurerView adventurer,
        bool startingItems = false, bool alreadyCollected = false)
    {
        if (item == null || requested <= 0 || !adventurer) return 0;
        int remaining = requested;
        foreach (var piece in pieces)
        {
            if (piece.Item == item) remaining -= piece.AddToStack(remaining, startingItems);
            if (remaining == 0) break;
        }
        while (remaining > 0)
        {
            int quantity = Mathf.Min(remaining, item.StackLimit);
            if (!TryAdd(item, label, quantity, startingItems: startingItems)) break;
            remaining -= quantity;
        }
        int stored = requested - remaining;
        if (stored > 0 && !alreadyCollected) Hub.RecordAcquired(item, stored);
        if (stored > 0 && item is ChestCatalog.Shovel shovel && adventurer.EquippedShovel == null)
            adventurer.TryEquipShovel(shovel);
        RefreshSelectedQuantity();
        if (stored > 0) ContentsChanged?.Invoke();
        return stored;
    }
}
