// 每个面板脚本按 Panel + 预制体名命名。
internal static class ViewManager
{
    internal static readonly PanelConfig<PanelHomeUI> Home = new PanelConfig<PanelHomeUI>("HomeUI");
    internal static readonly PanelConfig<PanelPopupSetting> Setting = new PanelConfig<PanelPopupSetting>("PopupSetting");
    internal static readonly PanelConfig<PanelPopupEnergy> Energy = new PanelConfig<PanelPopupEnergy>("PopupEnergy");
    internal static readonly PanelConfig<PanelShop> Shop = new PanelConfig<PanelShop>("Shop");
    internal static readonly PanelConfig<PanelWarehouse> Warehouse = new PanelConfig<PanelWarehouse>("Warehouse");
    internal static readonly PanelConfig<PanelPopupItemDetail> ItemDetail = new PanelConfig<PanelPopupItemDetail>("PopupItemDetail");
    internal static readonly PanelConfig<PanelPopupSelectLevel> SelectLevel = new PanelConfig<PanelPopupSelectLevel>("PopupSelectLevel");
    internal static readonly PanelConfig<PanelPopupPause> Pause = new PanelConfig<PanelPopupPause>("PopupPause");
    internal static readonly PanelConfig<PanelPopupBackage> Backpack = new PanelConfig<PanelPopupBackage>("PopupBackage");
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
