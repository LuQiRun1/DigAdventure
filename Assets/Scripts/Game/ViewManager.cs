// 每个面板脚本按 Panel + 预制体名命名。
internal static class ViewManager
{
    internal static readonly PanelConfig<PanelPopupAdventureGuide> AdventureGuide = new PanelConfig<PanelPopupAdventureGuide>("PopupAdventureGuide");
    internal static readonly PanelConfig<PanelPopupTreasureGuide> TreasureGuide = new PanelConfig<PanelPopupTreasureGuide>("PopupTreasureGuide", true);
    internal static readonly PanelConfig<PanelPopupTreasureLegend> TreasureLegend = new PanelConfig<PanelPopupTreasureLegend>("PopupAdventureGuidePage");
    internal static readonly PanelConfig<PanelPopupModeIntro> ModeIntro = new PanelConfig<PanelPopupModeIntro>("PopupModeIntro");
    internal static readonly PanelConfig<PanelPopupMonsterIntro> MonsterIntro = new PanelConfig<PanelPopupMonsterIntro>("PopupMonsterIntro");
    internal static readonly PanelConfig<PanelPopupSetting> Setting = new PanelConfig<PanelPopupSetting>("PopupSetting");
    internal static readonly PanelConfig<PanelPopupEnergy> Energy = new PanelConfig<PanelPopupEnergy>("PopupEnergy");
    internal static readonly PanelConfig<PanelShop> Shop = new PanelConfig<PanelShop>("Shop");
    internal static readonly PanelConfig<PanelWarehouse> Warehouse = new PanelConfig<PanelWarehouse>("Warehouse");
    internal static readonly PanelConfig<PanelPopupSale> Sale = new PanelConfig<PanelPopupSale>("PopupSale");
    internal static readonly PanelConfig<PanelPopupItemDetail> ItemDetail = new PanelConfig<PanelPopupItemDetail>("PopupItemDetail");
    internal static readonly PanelConfig<PanelPopupSelectLevel> SelectLevel = new PanelConfig<PanelPopupSelectLevel>("PopupSelectLevel");
    internal static readonly PanelConfig<PanelPopupPause> Pause = new PanelConfig<PanelPopupPause>("PopupPause");
    internal static readonly PanelConfig<PanelPopupQuit> Quit = new PanelConfig<PanelPopupQuit>("PopupQuit");
    internal static readonly PanelConfig<PanelPopupVictory> Victory = new PanelConfig<PanelPopupVictory>("PopupVictory");
    internal static readonly PanelConfig<PanelPopupDefeat> Defeat = new PanelConfig<PanelPopupDefeat>("PopupDefeat");
    internal static readonly PanelConfig<PanelPopupBackage> Backpack = new PanelConfig<PanelPopupBackage>("BackpackUI");
    internal static readonly PanelConfig<PanelHomeBackpack> HomeBackpack = new PanelConfig<PanelHomeBackpack>("HomeBackpack");
    internal static readonly PanelConfig<PanelPopupExpandBackpack> ExpandBackpack = new PanelConfig<PanelPopupExpandBackpack>("PopupExpandBackpack");
    internal static readonly PanelConfig<PanelPopupChest> Chest = new PanelConfig<PanelPopupChest>("PopupChest");
    internal static readonly PanelConfig<PanelPopupTask> Task = new PanelConfig<PanelPopupTask>("PopupTask");
    internal static readonly PanelConfig<PanelPopupDropInfo> DropInfo = new PanelConfig<PanelPopupDropInfo>("PopupDropInfo", true);
    internal static readonly PanelConfig<PanelPopupDigTips> DigTips = new PanelConfig<PanelPopupDigTips>("PopupDigTips", true);
}

internal sealed class PanelConfig<T> where T : PanelBase
{
    internal readonly string Path;
    internal readonly bool IsTip;

    internal PanelConfig(string prefab, bool isTip = false)
    {
        Path = "Panel/" + prefab;
        IsTip = isTip;
    }
}
