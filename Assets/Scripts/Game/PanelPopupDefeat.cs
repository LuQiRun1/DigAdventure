using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class PanelPopupDefeat : PanelBase
{
    [SerializeField] private RectTransform layout;
    [SerializeField] private Text consumedEmpty, lostEmpty;
    [SerializeField] private ScrollRect consumedRow, lostRow;
    [SerializeField] private Button home, revive;
    private ChestCatalog catalog;
    private float previousScale;
    private Vector2 homePosition;

    protected override void OnInit()
    {
        catalog = Resources.Load<ChestCatalog>("ChestCatalog");
        homePosition = ((RectTransform)home.transform).anchoredPosition;
        home.onClick.AddListener(() =>
        {
            Close();
            Hub.Game.LeaveDefeat();
        });
        revive.onClick.AddListener(() =>
        {
            if (Hub.Game.TryRevive()) Close();
            else RefreshRevive();
        });
    }

    internal void ShowResult(IReadOnlyList<Warehouse.Entry> consumed, IReadOnlyList<Warehouse.Entry> lost,
        bool allowRevive)
    {
        revive.gameObject.SetActive(allowRevive);
        var homeRect = (RectTransform)home.transform;
        homeRect.anchoredPosition = allowRevive ? homePosition : new Vector2(
            (layout.sizeDelta.x - homeRect.sizeDelta.x) * 0.5f, homePosition.y);
        SettlementItems.Fill(consumedRow, consumedEmpty, consumed, catalog);
        SettlementItems.Fill(lostRow, lostEmpty, lost, catalog);
        ShowPanel();
    }

    private void RefreshRevive()
    {
        bool affordable = Warehouse.Load().coins >= GameConfig.ReviveCoinCost;
        revive.interactable = affordable;
        var label = revive.GetComponentInChildren<Text>();
        label.fontSize = 32;
        label.text = affordable ? $"复活\n{GameConfig.ReviveCoinCost}金币" : $"金币不足\n需{GameConfig.ReviveCoinCost}金币";
    }

    protected override void OnShow()
    {
        previousScale = Time.timeScale;
        Time.timeScale = 0f;
        RefreshRevive();
        FitLayout();
    }

    protected override void OnHide() => Time.timeScale = previousScale;
    private void OnRectTransformDimensionsChange() => FitLayout();

    private void FitLayout()
    {
        if (!layout) return;
        Rect area = ((RectTransform)transform).rect;
        Vector2 size = layout.sizeDelta;
        layout.localScale = Vector3.one * (0.94f * Mathf.Min(area.width / size.x, area.height / size.y));
    }
}
