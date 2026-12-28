using UnityEngine;
using UnityEngine.UI;

public sealed class PanelPopupQuit : PanelPauseBase
{
    [SerializeField] private ScrollRect consumedRow, lostRow;
    [SerializeField] private Text consumedEmpty, lostEmpty;
    private ChestCatalog catalog;

    protected override void OnInit()
    {
        BindWindow(Langs.QuitRun, Langs.QuitWarning, Langs.Quit, ConfirmExit);
        catalog = Resources.Load<ChestCatalog>("ChestCatalog");
    }

    protected override void OnShow()
    {
        base.OnShow();
        // 这里只预览本局统计，继续游戏时保留背包、角色和棋盘。
        Hub.GetDefeatResult(out var consumed, out var lost);
        SettlementItems.Fill(consumedRow, consumedEmpty, consumed, catalog);
        SettlementItems.Fill(lostRow, lostEmpty, lost, catalog);
    }

    private void ConfirmExit()
    {
        Close();
        Hub.Game.ReturnHome(false);
    }
}
