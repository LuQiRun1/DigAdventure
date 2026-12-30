using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public sealed class ChestCatalog : ScriptableObject
{
    public const int ShapeSize = 5;

    public enum ScanPrecision { Area, Cell, Quality }
    public enum DigMode { Manual, Automatic }

    [Flags]
    public enum ItemSource { None = 0, Shop = 1, Chest = 2 }

    internal static readonly GameDataConfig.ItemType[] OrdinaryTypes = {
        GameDataConfig.ItemType.SpeedPotion, GameDataConfig.ItemType.FastGrowthGrassSeed,
        GameDataConfig.ItemType.Key, GameDataConfig.ItemType.BaitMeat,
        GameDataConfig.ItemType.ObstacleStone, GameDataConfig.ItemType.Coin
    };

    [Serializable]
    public sealed class Shovel : Item
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField, Min(0)] private int scanRadius = 2;
        [SerializeField, Min(0)] private int scanDepth = 1;
        [SerializeField] private ScanPrecision scanPrecision;
        [SerializeField, Min(0)] private float scanSeconds = 1.6f;
        [SerializeField] private DigMode digMode;
        [SerializeField, Min(0.05f)] private float digSecondsPerLayer = 1.2f;
        [SerializeField, Min(1)] private int clicksPerLayer = 3;

        public string Id => string.IsNullOrEmpty(id) ? $"legacy-{Quality}" : id;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? "铲子" : displayName;
        public int ScanRadius => Mathf.Max(0, scanRadius);
        public int ScanDepth => Mathf.Max(0, scanDepth);
        public ScanPrecision Precision => scanPrecision;
        public float ScanSeconds => Mathf.Max(0, scanSeconds);
        public DigMode Mode => digMode;
        public float DigSecondsPerLayer => Mathf.Max(0.05f, digSecondsPerLayer);
        public int ClicksPerLayer => Mathf.Max(1, clicksPerLayer);
    }

    [Serializable]
    public class Item
    {
        [SerializeField, Tooltip("可多选，留空时不在商店或宝箱中投放。")]
        private ItemSource sources;
        public bool FromChest => (sources & ItemSource.Chest) != 0;
        public bool ForSale => (sources & ItemSource.Shop) != 0 && Price > 0;
        [SerializeField] private GameObject worldPrefab;
        public GameObject WorldPrefab => worldPrefab;
        [SerializeField] private Sprite previewSprite;
        public Sprite PreviewSprite => previewSprite;
        [SerializeField, Min(0)] private int price, sellPrice;
        public int Price => price;
        public int SellPrice => sellPrice;
        [SerializeField] private bool allowPickup = true, allowDestroy = true, allowOpen = true, allowInteraction;
        public bool AllowPickup => allowPickup;
        public bool AllowDestroy => allowDestroy;
        public bool AllowOpen => allowOpen;
        public bool AllowInteraction => allowInteraction;
        [SerializeField] private int shape = 1;
        [SerializeField] private float singleCellCost = 1f;
        [SerializeField] private GameDataConfig.ItemQuality quality;
        [SerializeField, TextArea] private string description = "";
        public GameDataConfig.ItemQuality Quality => quality;
        public string Description => description;
        public int StackLimit => (shape & (shape - 1)) == 0 ? StackLimitFor(singleCellCost) : 1;
        public float BackpackCost
        {
            get
            {
                int count = 0;
                for (int bits = shape; bits != 0; bits &= bits - 1) count++;
                return count == 1 ? singleCellCost : count;
            }
        }
        public static int StackLimitFor(float cost)
        {
            if (!(cost > 0f) || cost >= 1f) return 1;
            if (cost <= 1d / int.MaxValue) return int.MaxValue;
            return (int)Math.Min(int.MaxValue, decimal.Floor(1m / (decimal)cost));
        }
        public bool Occupies(int x, int y) => x >= 0 && x < ShapeSize && y >= 0 && y < ShapeSize
            && (shape & (1 << (y * ShapeSize + x))) != 0;
    }

    [Serializable]
    public sealed class Chest : Item
    {
        [NonSerialized] internal IReadOnlyList<Loot> carriedLoot;
        [NonSerialized] internal IReadOnlyList<Vector2Int> carriedCells;
        [NonSerialized] internal Vector2Int carriedCapacity;
        internal Chest WithContents(IReadOnlyList<Loot> loot, IReadOnlyList<Vector2Int> cells, Vector2Int capacity)
        {
            var copy = (Chest)MemberwiseClone();
            copy.carriedLoot = loot;
            copy.carriedCells = cells;
            copy.carriedCapacity = capacity;
            return copy;
        }
        [SerializeField] private int[] weights;
        [SerializeField, Min(1)] private int minDepth = 1;
        [SerializeField, Min(0)] private int maxDepth; // 0 表示不限深度。
        [SerializeField] private DepthWeight[] depthWeights = Array.Empty<DepthWeight>();

        [Serializable]
        private struct DepthWeight
        {
            public int depth;
            public int weight;
        }

        public bool CanAppearAtDepth(int depth) =>
            depth >= minDepth && (maxDepth == 0 || depth <= maxDepth);

#if UNITY_EDITOR
        private int FirstGeneratedDepth => Mathf.Max(1, minDepth);
        private int LastGeneratedDepth => Mathf.Max(FirstGeneratedDepth, maxDepth);

        private long GetTotalDepthWeight()
        {
            long total = (long)LastGeneratedDepth - FirstGeneratedDepth + 1;
            foreach (var entry in depthWeights)
                if (entry.depth >= FirstGeneratedDepth && entry.depth <= LastGeneratedDepth)
                    total += (long)Mathf.Max(0, entry.weight) - 1;
            return total;
        }

        public int RollDepth()
        {
            long total = GetTotalDepthWeight();
            if (total <= 0) return FirstGeneratedDepth;

            long ticket = RollWeight(total);
            long nextDepth = FirstGeneratedDepth;
            // 权重记录按层数升序保存，未显式配置的层权重为 1。
            foreach (var entry in depthWeights)
            {
                if (entry.depth < nextDepth || entry.depth > LastGeneratedDepth) continue;
                long gap = entry.depth - nextDepth;
                if (ticket < gap) return (int)(nextDepth + ticket);
                ticket -= gap;
                int weight = Mathf.Max(0, entry.weight);
                if (ticket < weight) return entry.depth;
                ticket -= weight;
                nextDepth = (long)entry.depth + 1;
            }

            return (int)(nextDepth + ticket);
        }

        private static long RollWeight(long total)
        {
            if (total <= int.MaxValue)
                return UnityEngine.Random.Range(0, (int)total);

            const long range = (long)int.MaxValue * int.MaxValue;
            long limit = range - range % total;
            long sample;
            do
            {
                sample = (long)UnityEngine.Random.Range(0, int.MaxValue) * int.MaxValue
                    + UnityEngine.Random.Range(0, int.MaxValue);
            } while (sample >= limit);
            return sample % total;
        }
#endif

        public List<Vector2Int> CapacityCells
        {
            get
            {
                var cells = new List<Vector2Int>();
                var min = new Vector2Int(ShapeSize, ShapeSize);
                for (int y = 0; y < ShapeSize; y++)
                for (int x = 0; x < ShapeSize; x++)
                    if (Occupies(x, y))
                    {
                        var cell = new Vector2Int(x, y);
                        cells.Add(cell);
                        min = Vector2Int.Min(min, cell);
                    }
                for (int i = 0; i < cells.Count; i++) cells[i] -= min;
                return cells;
            }
        }
        public Vector2Int Capacity
        {
            get
            {
                var max = Vector2Int.zero;
                foreach (var cell in CapacityCells) max = Vector2Int.Max(max, cell + Vector2Int.one);
                return max;
            }
        }

        public double Probability(GameDataConfig.ItemQuality quality)
        {
            long total = 0;
            if (weights == null || (int)quality >= weights.Length) return 0;
            foreach (int weight in weights) total += Mathf.Max(0, weight);
            return total > 0 ? (double)weights[(int)quality] / total : 0;
        }
    }

    [SerializeField] private Chest[] tiers;
    [SerializeField] private Item key = new Item(), coin = new Item();
    [Serializable]
    public class Consumable : Item
    {
    }

    [Serializable]
    public sealed class SpeedBoost : Consumable
    {
        [SerializeField, Min(0.01f)] private float bonusSpeed = 2f, duration = 5f;
        public float BonusSpeed => bonusSpeed;
        public float Duration => duration;
    }

    [SerializeField] private SpeedBoost speedPotion = new SpeedBoost();
    [SerializeField] private Consumable fastGrowthGrassSeed = new Consumable();
    [SerializeField] private Consumable obstacleStone = new Consumable();
    [Serializable]
    public sealed class Bait : Consumable
    {
        [SerializeField, Min(0.1f), Tooltip("从第一只怪物到达开始计时，多只怪物共用同一份肉。")]
        private float eatSeconds = 8f;
        [SerializeField, Tooltip("地面诱饵循环播放的帧，按播放顺序排列。")]
        private Sprite[] idleFrames;
        public float EatSeconds => Mathf.Max(0.1f, eatSeconds);
        public IReadOnlyList<Sprite> IdleFrames => idleFrames;
    }
    [SerializeField, Tooltip("诱饵肉的物品与进食配置")] private Bait baitMeat = new Bait();
    [SerializeField, HideInInspector] private Shovel shovel = new Shovel(); // 旧目录的默认铲子。
    [FormerlySerializedAs("shovelTiers")]
    [SerializeField] private Shovel[] shovels = Array.Empty<Shovel>();
    public IReadOnlyList<Shovel> Shovels => shovels ?? Array.Empty<Shovel>();
    public Item GetItem(GameDataConfig.ItemType type, GameDataConfig.ItemQuality chestQuality = GameDataConfig.ItemQuality.White)
    {
        switch (type)
        {
            case GameDataConfig.ItemType.Key: return key;
            case GameDataConfig.ItemType.Coin: return coin;
            case GameDataConfig.ItemType.SpeedPotion: return speedPotion;
            case GameDataConfig.ItemType.FastGrowthGrassSeed: return fastGrowthGrassSeed;
            case GameDataConfig.ItemType.BaitMeat: return baitMeat;
            case GameDataConfig.ItemType.ObstacleStone: return obstacleStone;
            case GameDataConfig.ItemType.Shovel: return GetShovel(chestQuality);
            case GameDataConfig.ItemType.TreasureChest: return Get(chestQuality);
            default: throw new ArgumentOutOfRangeException(nameof(type));
        }
    }
    [Serializable]
    public sealed class Loot
    {
        public GameDataConfig.ItemType type;
        public string shovelId;
        public int quantity;
        public Vector2Int anchor;
        public Item Resolve(ChestCatalog catalog) => type == GameDataConfig.ItemType.Shovel
            ? catalog.GetShovel(shovelId) : catalog.GetItem(type);
        public string Label(ChestCatalog catalog)
        {
            if (type == GameDataConfig.ItemType.Shovel) return catalog.GetShovel(shovelId)?.DisplayName;
            switch (type)
            {
                case GameDataConfig.ItemType.Key: return "钥匙";
                case GameDataConfig.ItemType.Coin: return "金币";
                case GameDataConfig.ItemType.SpeedPotion: return "急速药水";
                case GameDataConfig.ItemType.BaitMeat: return Langs.BaitMeat;
                case GameDataConfig.ItemType.ObstacleStone: return "障碍石块";
                default: return "急速生长草丛种子";
            }
        }
    }

#if UNITY_EDITOR
    public bool PlaceLevelKey(List<Loot> contents, IReadOnlyList<Vector2Int> capacity)
    {
        if (!key.FromChest) return false;
        var shape = new List<Vector2Int>();
        var min = new Vector2Int(ShapeSize, ShapeSize);
        for (int y = 0; y < ShapeSize; y++)
        for (int x = 0; x < ShapeSize; x++)
            if (key.Occupies(x, y)) { shape.Add(new Vector2Int(x, y)); min = Vector2Int.Min(min, new Vector2Int(x, y)); }
        if (shape.Count == 0) return false;
        for (int i = 0; i < shape.Count; i++) shape[i] -= min;
        var allowed = new HashSet<Vector2Int>(capacity);
        foreach (var anchor in capacity)
        {
            var reserved = new HashSet<Vector2Int>();
            foreach (var offset in shape) reserved.Add(anchor + offset);
            if (!reserved.IsSubsetOf(allowed)) continue;
            contents.RemoveAll(entry =>
            {
                var item = entry.Resolve(this);
                if (item == null) return false;
                var origin = new Vector2Int(ShapeSize, ShapeSize);
                for (int y = 0; y < ShapeSize; y++)
                for (int x = 0; x < ShapeSize; x++)
                    if (item.Occupies(x, y)) origin = Vector2Int.Min(origin, new Vector2Int(x, y));
                for (int y = 0; y < ShapeSize; y++)
                for (int x = 0; x < ShapeSize; x++)
                    if (item.Occupies(x, y) && reserved.Contains(entry.anchor + new Vector2Int(x, y) - origin)) return true;
                return false;
            });
            contents.Add(new Loot { type = GameDataConfig.ItemType.Key, quantity = 1, anchor = anchor });
            return true;
        }
        return false;
    }

    public List<Loot> GenerateContents(Chest chest)
    {
        var result = new List<Loot>();
        var occupied = new HashSet<Vector2Int>();
        var capacityCells = new HashSet<Vector2Int>(chest.CapacityCells);
        var candidates = new List<Loot>();
        foreach (var item in Shovels)
            if (item?.FromChest == true) candidates.Add(new Loot { type = GameDataConfig.ItemType.Shovel, shovelId = item.Id });
        // 钥匙由关卡单独投放，不能参加普通抽取。
        foreach (var type in OrdinaryTypes)
            if (type != GameDataConfig.ItemType.Key && GetItem(type).FromChest)
                candidates.Add(new Loot { type = type });
        // 每次只从仍有足够连续空间的物品中抽取，直到无法再放入任何配置品质的物品。
        while (true)
        {
            var fits = new List<(Loot loot, List<Vector2Int> shape)>();
            var qualityCounts = new int[5];
            foreach (var candidate in candidates)
            {
                var item = candidate.Resolve(this);
                if (item == null || chest.Probability(item.Quality) <= 0) continue;
                var shape = new List<Vector2Int>();
                var min = new Vector2Int(ShapeSize, ShapeSize);
                for (int y = 0; y < ShapeSize; y++)
                for (int x = 0; x < ShapeSize; x++)
                    if (item.Occupies(x, y)) { shape.Add(new Vector2Int(x, y)); min = Vector2Int.Min(min, new Vector2Int(x, y)); }
                if (shape.Count == 0) continue;
                for (int i = 0; i < shape.Count; i++) shape[i] -= min;
                bool found = false;
                for (int y = 0; y < chest.Capacity.y && !found; y++)
                for (int x = 0; x < chest.Capacity.x && !found; x++)
                {
                    var anchor = new Vector2Int(x, y);
                    bool free = true;
                    foreach (var offset in shape)
                    {
                        var cell = anchor + offset;
                        if (!capacityCells.Contains(cell) || occupied.Contains(cell))
                        { free = false; break; }
                    }
                    if (!free) continue;
                    fits.Add((new Loot { type = candidate.type, shovelId = candidate.shovelId,
                        anchor = anchor, quantity = item.StackLimit }, shape));
                    qualityCounts[(int)item.Quality]++;
                    found = true;
                }
            }
            if (fits.Count == 0) break;
            double total = 0;
            foreach (var fit in fits)
            {
                var quality = fit.loot.Resolve(this).Quality;
                total += chest.Probability(quality) / qualityCounts[(int)quality];
            }
            double ticket = UnityEngine.Random.value * total;
            int chosen = fits.Count - 1;
            for (int i = 0; i < fits.Count; i++)
            {
                var quality = fits[i].loot.Resolve(this).Quality;
                ticket -= chest.Probability(quality) / qualityCounts[(int)quality];
                if (ticket <= 0) { chosen = i; break; }
            }
            var selected = fits[chosen];
            result.Add(selected.loot);
            foreach (var offset in selected.shape) occupied.Add(selected.loot.anchor + offset);
        }
        return result;
    }
#endif

    public Chest Get(GameDataConfig.ItemQuality quality) => tiers[(int)quality];

    public Shovel GetShovel(GameDataConfig.ItemQuality quality)
    {
        Shovel firstWhite = null;
        foreach (var item in Shovels)
        {
            if (item == null) continue;
            if (item.Quality == quality) return item;
            if (firstWhite == null && item.Quality == GameDataConfig.ItemQuality.White)
                firstWhite = item;
        }
        return firstWhite ?? shovel;
    }

    public Shovel GetShovel(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var item in Shovels)
            if (item != null && string.Equals(item.Id, id, StringComparison.Ordinal))
                return item;
        return null;
    }
}
