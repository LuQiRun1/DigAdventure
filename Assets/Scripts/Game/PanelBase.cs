using UnityEngine;

public abstract class PanelBase : MonoBehaviour
{
    private PanelManager manager;
    internal bool IsTip { get; private set; }
    protected fightHub Hub => manager.Hub;

    internal void Initialize(PanelManager owner, bool isTip)
    {
        manager = owner;
        IsTip = isTip;
        OnInit();
    }

    protected virtual void OnInit() { }
    protected virtual void OnShow() { }
    protected virtual void OnHide() { }

    internal void ShowPanel() => manager.ShowPanel(this);
    internal T GetPanel<T>(PanelConfig<T> config) where T : PanelBase => manager.GetPanel(config);
    internal T GetPanelIfLoaded<T>(PanelConfig<T> config) where T : PanelBase => manager.GetPanel(config, loadIfMissing: false);
    internal void ShowPanel<T>(PanelConfig<T> config) where T : PanelBase => manager.ShowPanel(config);
    public void Close() => manager.ClosePanel(this);

    private void OnEnable()
    {
        if (manager == null) return;
        manager.OnPanelShown(this);
        OnShow();
    }

    private void OnDisable()
    {
        if (manager == null) return;
        manager.OnPanelHidden(this);
        OnHide();
    }
}
