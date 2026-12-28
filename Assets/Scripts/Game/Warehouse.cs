using System;
using System.Collections.Generic;
using UnityEngine;
using static GameDataConfig;

[Serializable]
internal sealed class Warehouse
{
    [Serializable]
    internal sealed class Entry
    {
        public ItemType type;
        public string shovelId;
        public ItemQuality quality;
        public int quantity;
        // 仅 prepared 使用，每条记录对应一个物品格组，坐标从左上角开始。
        public Vector2Int anchor;

        internal ChestCatalog.Item Resolve(ChestCatalog catalog) =>
            type == ItemType.Shovel ? catalog.GetShovel(shovelId) : catalog.GetItem(type, quality);

        internal string Label(ChestCatalog catalog)
        {
            if (type == ItemType.TreasureChest) return Langs.Chest(quality);
            return new ChestCatalog.Loot { type = type, shovelId = shovelId }.Label(catalog) ?? shovelId;
        }
    }

    public int coins = 500;
    public List<Entry> items = new List<Entry>();
    public List<Entry> prepared = new List<Entry>();
    // 只保存额外购买的格子，索引从背包左上角的 0 开始。
    [SerializeField] private List<int> unlockedBackpackSlots = new List<int>();
    private string savedJson = "";

    internal static Warehouse Load()
    {
        string json = PlayerData.I.WarehouseJson;
        if (string.IsNullOrEmpty(json)) return new Warehouse();
        var warehouse = JsonUtility.FromJson<Warehouse>(json);
        warehouse.savedJson = json;
        // 兼容旧存档，之前带出的钥匙不再显示，下次保存时一并移除。
        warehouse.items.RemoveAll(entry => entry.type == ItemType.Key);
        if (warehouse.prepared == null) warehouse.prepared = new List<Entry>();
        if (warehouse.unlockedBackpackSlots == null) warehouse.unlockedBackpackSlots = new List<int>();
        return warehouse;
    }

    private void Save()
    {
        savedJson = JsonUtility.ToJson(this);
        PlayerData.I.WarehouseJson = savedJson;
        PlayerData.I.Save();
    }

    internal bool IsBackpackSlotUnlocked(int index) =>
        index >= 0 && (index < GameConfig.HomeBackpackUnlockedSlots || unlockedBackpackSlots.Contains(index));

    internal bool TryUnlockBackpackSlot(int index, int capacity)
    {
        int cost = GameConfig.HomeBackpackUnlockCost;
        if (index < 0 || index >= capacity || IsBackpackSlotUnlocked(index) || cost < 0 || coins < cost)
            return false;
        // 弹窗打开期间若有其他操作更新过仓库，不能用过期数据覆盖余额和库存。
        if (savedJson != PlayerData.I.WarehouseJson) return false;
        coins -= cost;
        unlockedBackpackSlots.Add(index);
        Save();
        return true;
    }

    #region 商店
    internal void AddCoins(int amount)
    {
        if (amount <= 0 || coins == int.MaxValue) return;
        Add(new Entry { type = ItemType.Coin }, amount);
        Save();
    }

    internal bool TrySpendCoins(int amount)
    {
        if (amount < 0 || coins < amount) return false;
        coins -= amount;
        Save();
        return true;
    }

    internal static List<Entry> Offers(ChestCatalog catalog)
    {
        var offers = new List<Entry>();
        foreach (var type in ChestCatalog.OrdinaryTypes)
            if (type != ItemType.Key && catalog.GetItem(type).ForSale) offers.Add(new Entry { type = type });
        foreach (var shovel in catalog.Shovels)
            if (shovel?.ForSale == true)
                offers.Add(new Entry { type = ItemType.Shovel, shovelId = shovel.Id });
        return offers;
    }

    private Entry Find(Entry item) => Find(items, item);

    internal static Entry Find(List<Entry> entries, Entry item) => entries.Find(x => SameItem(x, item));

    private static bool SameItem(Entry x, Entry item) => x.type == item.type &&
        (item.type != ItemType.Shovel || x.shovelId == item.shovelId) && x.quality == item.quality;

    internal int Count(Entry item) => Find(item)?.quantity ?? 0;

    internal bool IsPrepared(Entry entry) => Find(prepared, entry) != null;

    internal void TogglePrepared(Entry entry)
    {
        var existing = Find(prepared, entry);
        if (existing != null)
            prepared.RemoveAll(x => SameItem(x, entry));
        else if (Count(entry) > 0)
        {
            if (entry.type == ItemType.Shovel)
                prepared.RemoveAll(item => item.type == ItemType.Shovel);
            CountSettlementItem(prepared, entry, 1);
        }
        Save();
    }

    internal int Carried(Entry item)
    {
        int count = 0;
        foreach (var entry in prepared)
            if (SameItem(entry, item)) count += entry.quantity;
        return count;
    }

    internal int Remaining(Entry item) => Math.Max(0, Count(item) - Carried(item));

    // 整理背包只预留库存。真正进入关卡前，不扣除物品。
    internal void SavePrepared(IReadOnlyList<BackpackPiece> pieces, ChestCatalog catalog)
    {
        prepared.Clear();
        foreach (var piece in pieces)
        {
            var entry = Identify(catalog, piece.Item);
            entry.quantity = piece.Quantity;
            entry.anchor = piece.Anchor;
            prepared.Add(entry);
        }
        Save();
    }

    internal void CommitPrepared()
    {
        foreach (var entry in prepared)
        {
            var stock = Find(entry);
            stock.quantity -= entry.quantity;
            if (stock.quantity == 0) items.Remove(stock);
        }
        prepared.Clear();
        Save();
    }

    internal int PurchaseLimit(Entry offer, ChestCatalog.Item item)
    {
        if (offer.type == ItemType.Key || item?.ForSale != true) return 0;
        return Math.Min(coins / item.Price, int.MaxValue - Count(offer));
    }

    internal bool Buy(Entry offer, ChestCatalog catalog, int quantity = 1)
    {
        var item = offer.Resolve(catalog);
        // 先按余额和库存上限校验整笔订单，避免总价溢出或只买到一部分。
        if (quantity < 1 || quantity > PurchaseLimit(offer, item)) return false;
        coins -= item.Price * quantity;
        Add(offer, quantity);
        Save();
        return true;
    }

    internal bool TrySell(Entry entry, ChestCatalog catalog, int quantity)
    {
        if (entry == null || quantity < 1 || entry.type == ItemType.Coin || entry.type == ItemType.Key)
            return false;
        var stock = Find(entry);
        if (stock == null || Remaining(stock) < quantity) return false;
        int price = stock.Resolve(catalog)?.SellPrice ?? 0;
        long proceeds = (long)price * quantity;
        if (price <= 0 || proceeds > int.MaxValue - (long)coins) return false;

        stock.quantity -= quantity;
        coins += (int)proceeds;
        if (stock.quantity == 0) items.Remove(stock);
        Save();
        return true;
    }
    #endregion

    #region 撤离结算
    private void Add(Entry item, int amount)
    {
        // 通关消耗本关钥匙。背包和随身宝箱共用此入库入口。
        if (item.type == ItemType.Key) return;
        if (item.type == ItemType.Coin)
        {
            coins = (int)Math.Min(int.MaxValue, (long)coins + amount);
            return;
        }
        var stack = Find(item);
        if (stack == null)
        {
            stack = new Entry { type = item.type, shovelId = item.shovelId, quality = item.quality };
            items.Add(stack);
        }
        stack.quantity = (int)Math.Min(int.MaxValue, (long)stack.quantity + amount);
    }

    internal static Entry Identify(ChestCatalog catalog, ChestCatalog.Item item)
    {
        if (item is ChestCatalog.Shovel shovel)
            return new Entry { type = ItemType.Shovel, shovelId = shovel.Id };
        if (item is ChestCatalog.Chest chest)
            return new Entry { type = ItemType.TreasureChest, quality = chest.Quality };
        foreach (var type in ChestCatalog.OrdinaryTypes)
            if (item == catalog.GetItem(type)) return new Entry { type = type };
        return null;
    }

    internal static void CountSettlementItem(List<Entry> list, Entry item, int amount)
    {
        if (item == null || amount <= 0) return;
        var existing = Find(list, item);
        if (existing == null)
        {
            list.Add(new Entry { type = item.type, shovelId = item.shovelId, quality = item.quality, quantity = amount });
        }
        else
            existing.quantity = (int)Math.Min(int.MaxValue, (long)existing.quantity + amount);
    }

    internal void Deposit(IReadOnlyList<BackpackPiece> pieces, ChestCatalog catalog,
        List<Entry> gained, List<Entry> consumed)
    {
        foreach (var piece in pieces)
        {
            Settle(Identify(catalog, piece.Item), piece.Quantity, piece.Quantity - piece.StartingQuantity);
            if (piece.Item is ChestCatalog.Chest chest && chest.carriedLoot != null)
                foreach (var loot in chest.carriedLoot)
                    Settle(new Entry { type = loot.type, shovelId = loot.type == ItemType.Shovel ? loot.shovelId : null },
                        loot.quantity, piece.StartingQuantity > 0 ? 0 : loot.quantity);
        }
        Save();

        void Settle(Entry entry, int quantity, int acquired)
        {
            if (entry == null) return;
            if (entry.type == ItemType.Key)
                CountSettlementItem(consumed, entry, quantity);
            else
            {
                Add(entry, quantity);
                CountSettlementItem(gained, entry, acquired);
            }
        }
    }
    #endregion
}

// 开局物品、本局已出土或拾取的物品减去实际消耗，就是失败时的损失。
internal sealed class RunSettlement
{
    internal readonly List<Warehouse.Entry> Acquired = new List<Warehouse.Entry>();
    internal readonly List<Warehouse.Entry> Consumed = new List<Warehouse.Entry>();

    internal void Clear()
    {
        Acquired.Clear();
        Consumed.Clear();
    }

    internal List<Warehouse.Entry> Lost()
    {
        var result = new List<Warehouse.Entry>();
        foreach (var entry in Acquired)
            Warehouse.CountSettlementItem(result, entry,
                Math.Max(0, entry.quantity - (Warehouse.Find(Consumed, entry)?.quantity ?? 0)));
        return result;
    }
}
