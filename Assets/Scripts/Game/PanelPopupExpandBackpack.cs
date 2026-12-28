using System;
using UnityEngine;
using UnityEngine.UI;

public sealed class PanelPopupExpandBackpack : PanelBase
{
    [SerializeField] private Text currentSlots, nextSlots, location, cost, balance, confirmLabel;
    [SerializeField] private Button cancel, confirm;

    private Func<bool> unlock;

    protected override void OnInit()
    {
        cancel.onClick.AddListener(Close);
        confirm.onClick.AddListener(Confirm);
    }

    internal void Show(Vector2Int cell, int unlocked, int coins, Func<bool> onConfirm)
    {
        unlock = onConfirm;
        currentSlots.text = $"{unlocked} 格";
        nextSlots.text = $"{unlocked + 1} 格";
        location.text = $"第 {cell.y + 1} 行 · 第 {cell.x + 1} 列";
        cost.text = GameConfig.HomeBackpackUnlockCost.ToString();
        balance.text = $"拥有 {coins}";
        confirm.interactable = coins >= GameConfig.HomeBackpackUnlockCost;
        confirmLabel.text = confirm.interactable ? "确认扩展" : Langs.NotEnoughCoins;
        ShowPanel();
    }

    private void Confirm()
    {
        if (!isActiveAndEnabled || !confirm.interactable || unlock == null) return;
        confirm.interactable = false;
        if (!unlock())
            Hub.Game.ShowToast("背包已变更，请重新打开背包");
        Close();
    }

    protected override void OnHide() => unlock = null;
}
