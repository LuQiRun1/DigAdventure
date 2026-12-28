public static class GameConfig
{
    // 仅在 Unity 编辑器内允许直接领取金币。
#if UNITY_EDITOR
    public static readonly bool isGm = true;
#else
    public static readonly bool isGm = false;
#endif
    public const int HomeCoinReward = 500;

    // 是否开放主页选关入口。修改后重新运行游戏，编辑器和打包版本均生效。
    public static readonly bool EnableLevelSelection = true;
    // 初始格按从左到右、从上到下的顺序开放，其余格子可单独购买。
    public const int HomeBackpackUnlockedSlots = 50;
    public const int HomeBackpackUnlockCost = 100;
    public const int ReviveCoinCost = 100;
}
