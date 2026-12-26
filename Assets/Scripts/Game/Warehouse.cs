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

    internal static Warehouse Load()
    {
        string json = PlayerData.I.WarehouseJson;
        return string.IsNullOrEmpty(json) ? new Warehouse() : JsonUtility.FromJson<Warehouse>(json);
    }

    private void Save()
    {
        PlayerData.I.WarehouseJson = JsonUtility.ToJson(this);
        PlayerData.I.Save();
    }

    #region 商店
    internal static List<Entry> Offers(ChestCatalog catalog)
    {
        var offers = new List<Entry>();
        foreach (var type in ChestCatalog.OrdinaryTypes)
            if (catalog.GetItem(type).ForSale) offers.Add(new Entry { type = type });
        foreach (var shovel in catalog.Shovels)
            if (shovel?.ForSale == true)
                offers.Add(new Entry { type = ItemType.Shovel, shovelId = shovel.Id });
        return offers;
    }

    private Entry Find(Entry item) => items.Find(x => x.type == item.type &&
        (item.type != ItemType.Shovel || x.shovelId == item.shovelId) && x.quality == item.quality);

    internal int Count(Entry item) => Find(item)?.quantity ?? 0;

    internal bool Buy(Entry offer, ChestCatalog catalog)
    {
        var item = offer.Resolve(catalog);
        if (item?.ForSale != true) return false;
        int price = item.Price;
        if (price <= 0 || coins < price || Count(offer) == int.MaxValue) return false;
        coins -= price;
        Add(offer, 1);
        Save();
        return true;
    }
    #endregion

    #region 撤离结算
    private void Add(Entry item, int amount)
    {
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

    internal void Deposit(IReadOnlyList<BackpackPiece> pieces, ChestCatalog catalog)
    {
        foreach (var piece in pieces)
        {
            if (piece.Item is ChestCatalog.Shovel shovel)
                Add(new Entry { type = ItemType.Shovel, shovelId = shovel.Id }, piece.Quantity);
            else if (piece.Item is ChestCatalog.Chest chest)
            {
                Add(new Entry { type = ItemType.TreasureChest, quality = chest.Quality }, piece.Quantity);
                // 撤离时将箱内剩余物品分别归入仓库，金币并入余额。
                if (chest.carriedLoot != null)
                    foreach (var loot in chest.carriedLoot)
                        Add(new Entry { type = loot.type, shovelId = loot.type == ItemType.Shovel ? loot.shovelId : null }, loot.quantity);
            }
            else
            {
                foreach (var type in ChestCatalog.OrdinaryTypes)
                    if (piece.Item == catalog.GetItem(type))
                    {
                        Add(new Entry { type = type }, piece.Quantity);
                        break;
                    }
            }
        }
        Save();
    }
    #endregion
}
