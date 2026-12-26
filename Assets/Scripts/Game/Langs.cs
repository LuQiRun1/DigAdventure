public static class Langs
{
    public const string BaitMeat = "诱饵肉";
    public const string Start = "开始游戏";
    public const string Select = "选关";
    public const string SelectTitle = "选择关卡";
    public const string NoLevel = "暂无关卡";
    public const string LoadFailed = "关卡加载失败，请重试";
    public const string Escaped = "成功撤离！";
    public const string Paused = "游戏暂停";
    public const string Continue = "继续游戏";
    public const string Home = "返回主页";
    public const string QuitHint = "返回主页将结束本局";
    public const string Previous = "上一页";
    public const string Next = "下一页";
    public const string Shop = "商店";
    public const string Warehouse = "仓库";
    public const string EmptyWarehouse = "仓库还是空的，购买物品或成功撤离后可在这里查看";
    public const string EmptyShop = "暂无在售商品";
    public const string NotEnoughCoins = "金币不足";
    public static string Balance(int coins) => $"金币  {coins}";
    public static string Owned(int count) => $"拥有 {count}";
    public static string Quantity(int count) => $"×{count}";
    public static string UnitPrice(int price) => $"单价  {price} 金币";
    private static readonly string[] QualityNames = { "白色", "绿色", "蓝色", "紫色", "红色" };
    public static string Quality(GameDataConfig.ItemQuality quality) => $"{QualityNames[(int)quality]}品质";
    public static string ShovelInfo(ChestCatalog.Shovel shovel) =>
        $"探测半径 {shovel.ScanRadius} 格    探测深度 {shovel.ScanDepth} 层";

    public static string ItemDescription(GameDataConfig.ItemType type, ChestCatalog.Item item)
    {
        if (!string.IsNullOrWhiteSpace(item?.Description)) return item.Description;
        if (item is ChestCatalog.SpeedBoost potion)
            return $"使用后移动速度提高 {potion.BonusSpeed:0.##}，持续 {potion.Duration:0.##} 秒。";
        switch (type)
        {
            case GameDataConfig.ItemType.Key: return "把钥匙带到出口即可撤离。";
            case GameDataConfig.ItemType.FastGrowthGrassSeed: return "在脚下种下一片草丛。";
            case GameDataConfig.ItemType.TreasureChest: return "成功撤离后，宝箱和箱内物品分别入库。";
            case GameDataConfig.ItemType.Shovel: return "用于探测和挖掘地下的宝箱。";
            default: return "暂无物品说明";
        }
    }
    public static string Price(int price) => $"购买  {price}";
    public static string Purchased(string name) => $"{name} ×1 已入库";
    public static string Page(int page, int total) => $"{page} / {total}";
    public static string Chest(GameDataConfig.ItemQuality quality) =>
        new[] { "白色宝箱", "绿色宝箱", "蓝色宝箱", "紫色宝箱", "红色宝箱" }[(int)quality];
    public static string Level(int id) => $"第 {id} 关";
    public const string Setting = "设置";
    public const string Music = "音乐";
    public const string Sound = "音效";
    public const string Vibrate = "振动";
    public const string EnergyTitle = "体力";
    public const string EnergyFull = "体力已满";
    public static string Countdown(int seconds) => $"{seconds / 60:00}:{seconds % 60:00}";
    public static string Recover(int seconds) => $"{Countdown(seconds)} 后恢复 1 点体力";
    public static string Cost(int cost) => $"消耗 {cost} 点体力";
    public static string Missing(int amount) => $"体力不足，还差 {amount} 点";
}
