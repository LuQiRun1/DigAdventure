using System.Collections.Generic;
using UnityEngine;

internal sealed class PanelManager
{
    private readonly Transform root;
    private readonly Dictionary<string, PanelBase> cache = new Dictionary<string, PanelBase>();
    private readonly List<PanelBase> stack = new List<PanelBase>();
    private GlobalToast toast;
    internal fightHub Hub { get; }
    internal bool HasPopup => stack.Count > 0;

    internal PanelManager(fightHub hub, Transform panelRoot)
    {
        Hub = hub;
        root = panelRoot;
    }

    #region 面板加载
    internal T GetPanel<T>(PanelConfig<T> config, bool loadIfMissing = true) where T : PanelBase
    {
        if (cache.TryGetValue(config.Path, out var panel) && panel) return (T)panel;
        if (!loadIfMissing) return null;
        var instance = CreatePanel(config);
        if (instance) cache[config.Path] = instance;
        return instance;
    }

    // 宝箱由各自的拾取物持有实例，不能共用一份物品列表。
    internal T CreatePanel<T>(PanelConfig<T> config) where T : PanelBase
    {
        if (!root)
        {
            Debug.LogError("FightUI 缺少面板父节点。", Hub);
            return null;
        }
        var prefab = Resources.Load<GameObject>(config.Path);
        if (!prefab || !prefab.TryGetComponent<T>(out var template))
        {
            Debug.LogError($"Resources/{config.Path} 预制体缺失或根节点未挂载 {typeof(T).Name}。", Hub);
            return null;
        }

        var instance = Object.Instantiate(template, root, false);
        instance.name = prefab.name;
        instance.gameObject.SetActive(false);
        instance.Initialize(this, config.IsTip);
        return instance;
    }
    #endregion

    #region 面板显示与关闭
    internal void ShowPanel<T>(PanelConfig<T> config) where T : PanelBase
    {
        var panel = GetPanel(config);
        if (panel) ShowPanel(panel);
    }

    internal void ShowPanel(PanelBase panel)
    {
        if (panel.gameObject.activeSelf) return;
        if (panel.IsTip)
        {
            if (HasPopup) return;
            // 教程遮罩上方显示探测结果，避免感叹号被暗层压住。
            var guide = GetPanel(ViewManager.TreasureGuide, loadIfMissing: false);
            if (panel is PanelPopupDigTips && guide && guide.isActiveAndEnabled)
                panel.transform.SetAsLastSibling();
            else panel.transform.SetAsFirstSibling();
        }
        else
        {
            // 打开背包或图例时保留首关引导，弹窗关闭后继续。
            CloseTips(true);
            // 常驻主页保持在 PanelRoot 下方，避免返回主页后遮住弹窗。
            if (panel.transform.parent == root) panel.transform.SetAsLastSibling();
        }
        panel.gameObject.SetActive(true);
        if (toast) toast.transform.SetAsLastSibling();
    }

    internal void ShowToast(string message)
    {
        if (!root || string.IsNullOrWhiteSpace(message)) return;
        if (!toast)
        {
            var template = Resources.Load<GlobalToast>("Panel/GlobalToast");
            if (!template)
            {
                Debug.LogError("Resources/Panel/GlobalToast 缺少全局提示预制体。", Hub);
                return;
            }
            toast = Object.Instantiate(template, root, false);
        }
        toast.transform.SetAsLastSibling();
        toast.Show(message);
    }

    internal bool BlocksGuideWorldPointer(Vector2 screenPosition)
    {
        var guide = GetPanel(ViewManager.TreasureGuide, loadIfMissing: false);
        return guide && guide.isActiveAndEnabled && guide.BlocksWorldPointer(screenPosition);
    }

    internal bool IsTreasureGuideActive()
    {
        var guide = GetPanel(ViewManager.TreasureGuide, loadIfMissing: false);
        return guide && guide.isActiveAndEnabled;
    }

    internal bool HandleGuidePadTap()
    {
        var guide = GetPanel(ViewManager.TreasureGuide, loadIfMissing: false);
        return guide && guide.isActiveAndEnabled && guide.HandlePadTap();
    }

    internal bool BlockGuidePadHold()
    {
        var guide = GetPanel(ViewManager.TreasureGuide, loadIfMissing: false);
        return guide && guide.isActiveAndEnabled && guide.BlockPadHold;
    }

    internal bool BlockGuideDig()
    {
        var guide = GetPanel(ViewManager.TreasureGuide, loadIfMissing: false);
        return guide && guide.isActiveAndEnabled && guide.BlockDig;
    }

    internal void ClosePanel(PanelBase panel)
    {
        if (panel is PanelPopupTreasureGuide guide) guide.RestorePadBeforeClose();
        panel.gameObject.SetActive(false);
    }

    internal void OnPanelShown(PanelBase panel)
    {
        if (!panel.IsTip) stack.Add(panel);
    }

    internal void OnPanelHidden(PanelBase panel)
    {
        if (!panel.IsTip) stack.Remove(panel);
    }

    internal void CloseAll()
    {
        for (int i = stack.Count - 1; i >= 0; i--) ClosePanel(stack[i]);
        CloseTips();
    }

    internal void Release<T>(PanelConfig<T> config) where T : PanelBase
    {
        if (!cache.TryGetValue(config.Path, out var panel)) return;
        cache.Remove(config.Path);
        if (!panel) return;
        ClosePanel(panel);
        Object.Destroy(panel.gameObject);
    }

    private void CloseTips(bool preserveGuide = false)
    {
        foreach (var panel in cache.Values)
            if (panel && panel.IsTip && !(preserveGuide && (panel is PanelPopupTreasureGuide ||
                (panel is PanelPopupDigTips && IsTreasureGuideActive())))) ClosePanel(panel);
    }
    #endregion
}
