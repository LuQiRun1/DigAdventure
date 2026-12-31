using UnityEngine;
using UnityEngine.UI;

public sealed class PanelPopupAdventureGuide : PanelBase
{
    protected override void OnInit()
    {
        transform.Find("指南面板/关闭按钮").GetComponent<Button>().onClick.AddListener(Close);
        string[] entries = { "1_移动与探宝", "2_探宝距离图例", "3_挖掘与深度", "4_背包与道具", "5_寻宝与撤离" };
        for (int i = 0; i < entries.Length; i++)
        {
            int page = i;
            var entry = transform.Find("指南面板/指南条目/" + entries[i]).gameObject;
            var hitArea = entry.AddComponent<Image>();
            hitArea.color = Color.clear;
            hitArea.raycastTarget = true;
            entry.AddComponent<Button>().onClick.AddListener(() => OpenPage(page));
        }
    }

    private void OpenPage(int page)
    {
        var legend = GetPanel(ViewManager.TreasureLegend);
        if (legend) legend.ShowPageFromGuide(page);
    }
}
