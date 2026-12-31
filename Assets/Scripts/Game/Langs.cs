public static class Langs
{
    public static readonly string[] AdventureGuidePageTitles =
        { "移动与探宝", "探宝步数图例", "挖掘与深度", "背包与道具", "寻宝与撤离" };
    public static readonly string[] GuideTitles = { "出发，去找宝箱", "试试挖掘", "跟着提示寻找宝箱", "找到宝箱了！" };
    public static readonly string[] GuideDescriptions = {
        "拖动摇杆移动，选择可以行走的地面",
        "在地面上长按铲子，观察头顶的探宝步数提示",
        "移动后继续挖掘，比较距离的变化。点击图例查看计算方式",
        "打开宝箱、收集物品，找到钥匙后前往出口撤离" };
    public const string GuideNeedShovel = "请先打开背包装备铲子，再开始寻宝";
    public const string GuideManualDig = "连续轻点铲子挖掘，观察头顶的探宝步数提示";
    public const string GuideMoveTarget = "拖动摇杆，走到发光的目标格";
    public const string GuideExploreTitle = "试试探宝";
    public const string GuideExplorePrompt = "轻点铲子探测，观察头顶的感叹号";
    public const string GuideLegendLessonTitle = "看懂探宝步数提示";
    public const string GuideLegendLessonPrompt = "看角色头顶的感叹号，点击探宝步数图例对照";
    public static string GuideLegendCurrentDistance(int distance) => $"对照亮框：当前探宝步数 {distance} 格";
    public const string GuideDigPrompt = "位置已确定，按住铲子挖出宝箱";
    public const string GuideMovePast = "先向前走一格，再探测比较探宝步数";
    public const string GuideScanPast = "轻点铲子探测，看看探宝步数的变化";
    public const string GuideReturn = "探宝步数变大，说明走远了。返回上一格";
    public const string GuideDeepDig = "宝箱还在地下，按住铲子向下挖，每挖一层就更接近宝箱";
    public const string GuideFinished = "找到宝箱了！继续寻找场景中的其他宝箱";
    public const string GuideNoTarget = "本关没有适合当前铲子的引导宝箱，可继续自由探索";
    public static string GuideMoveWithResult(string result) =>
        string.IsNullOrEmpty(result) ? GuideMoveTarget : result + "，移动到下一个位置再次尝试";
    public static string GuideDigWithResult(string result) =>
        string.IsNullOrEmpty(result) ? GuideDigPrompt : result + "。按住铲子挖掘";
    public static string GuideScanResult(int? previous, int? current)
    {
        if (!current.HasValue || current > 9) return "探测范围内没有提示，换个位置再试";
        if (!previous.HasValue || previous > 9) return $"发现提示，探宝步数 {current} 格";
        int delta = current.Value - previous.Value;
        return delta == 0 ? $"探宝步数仍为 {current} 格" :
            $"上次 {previous} 格，这次 {current} 格，{(delta < 0 ? "近了" : "远了")} {System.Math.Abs(delta)} 格";
    }
    public static string GuideDepth(int depth) => $"当前深度  {depth} 层";
    public const string GuideLegend = "探宝步数图例";
    public const string GuideClose = "关闭";
    public const string GuideLegendTitle = "探宝步数图例";
    public const string GuideLegendInstruction = "探宝步数 = 地面横向格数 + 纵向格数 + 地下层数";
    public const string GuideLegendLimit = "超过 9 格，或超出铲子探测范围时，不显示感叹号";
    public const string GuideLegendBack = "返回教程";
    public const string GuideLegendBackToTask = "返回任务";
    public const string GuideLegendBackToGuide = "返回指南";
    public const string TaskLegendDescription = "查看感叹号颜色和探宝步数的对应关系";
    public static string GuideLegendValue(int distance) => distance + " 格";
    public static string GuideLegendKey(int distance) => "= " + GuideLegendValue(distance);
    public static string GuideDistance(int? previous, int? current)
    {
        if (!current.HasValue || current > 9) return "没有提示时可换位置再挖，点击图例查看规则";
        if (!previous.HasValue || previous > 9) return $"当前探宝步数 {current} 格，移动后再挖并比较";
        int change = current.Value - previous.Value;
        return change == 0 ? $"当前探宝步数 {current} 格，换个方向再试" :
            $"上次 {previous} 格，本次 {current} 格，{(change < 0 ? "近了" : "远了")} {System.Math.Abs(change)} 格";
    }
    public const string BaitMeat = "诱饵肉";
    public const string Start = "开始探险";
    public const string Select = "选关";
    public const string SelectTitle = "选择关卡";
    public const string NoLevel = "暂无关卡";
    public const string LoadFailed = "关卡加载失败，请重试";
    public const string NoAvailableShovel = "没有可用的铲子，去商店获取";
    public const string Escaped = "成功撤离！";
    public const string LootStored = "本次探险所得物品已自动存入<color=#FFCC55>仓库</color>";
    public const string Paused = "游戏暂停";
    public const string Continue = "继续游戏";
    public const string Home = "返回主页";
    public const string QuitHint = "退出前会再次确认";
    public const string Quit = "退出";
    public const string QuitRun = "退出本局";
    public const string QuitWarning = "退出后将结束本局并返回主页";
    public const string Previous = "上一页";
    public const string Next = "下一页";
    public const string Shop = "商店";
    public const string Warehouse = "仓库";
    public const string EmptyWarehouse = "仓库还是空的，购买物品或成功撤离后可在这里查看";
    public const string EmptyShop = "暂无在售商品";
    public const string NotEnoughCoins = "金币不足";
    public const string InventoryFull = "库存已满";
    public const string Buy = "购买";
    public static string Owned(int count) => $"已拥有 {count}";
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
            case GameDataConfig.ItemType.Key: return "把钥匙带到出口即可撤离。撤离时消耗，不进入仓库。";
            case GameDataConfig.ItemType.Coin: return "撤离后计入金币余额，可在商店购买物品。";
            case GameDataConfig.ItemType.FastGrowthGrassSeed: return "在脚下种下一片草丛。";
            case GameDataConfig.ItemType.ObstacleStone: return "放在相邻格，阻挡怪物移动。";
            case GameDataConfig.ItemType.TreasureChest: return "成功撤离后，宝箱和箱内物品分别入库。";
            case GameDataConfig.ItemType.Shovel: return "用于探测和挖掘地下的宝箱。";
            default: return "暂无物品说明";
        }
    }
    public static string ShopCategory(ChestCatalog.Item item) =>
        item is ChestCatalog.Shovel ? "工具" : item is ChestCatalog.Consumable ? "消耗品" : "物品";
    public static string ShopEffect(GameDataConfig.ItemType type, ChestCatalog.Item item)
    {
        if (item is ChestCatalog.SpeedBoost potion)
            return $"移动速度 <color=#128023>+{potion.BonusSpeed:0.##}</color>\n持续 <color=#128023>{potion.Duration:0.##}</color> 秒";
        if (item is ChestCatalog.Shovel shovel)
            return $"探测半径 <color=#128023>{shovel.ScanRadius}</color> 格\n探测深度 <color=#128023>{shovel.ScanDepth}</color> 层";
        if (item is ChestCatalog.Bait bait)
            return $"吸引怪物进食\n进食时间 <color=#128023>{bait.EatSeconds:0.##}</color> 秒";
        return ItemDescription(type, item);
    }

    public static string Purchased(string name, int quantity) => $"{name} ×{quantity} 已入库";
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
