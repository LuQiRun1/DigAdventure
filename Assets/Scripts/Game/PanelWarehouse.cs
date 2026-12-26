using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class PanelWarehouse : PanelItemList
{
    protected override bool IsShop => false;
    private ScrollRect scroll;
    private RectTransform template;
    private List<Warehouse.Entry> entries;

    protected override void OnInit()
    {
        base.OnInit();
        scroll = Body.Find("ItemScrollView").GetComponent<ScrollRect>();
        template = (RectTransform)Body.Find("ItemCardTemplate");
    }

    protected override void OnShow()
    {
        base.OnShow();
        // 每条库存记录占一格，背包中的形状和大小不参与仓库排版。
        entries = Inventory.items.FindAll(entry => entry.type != GameDataConfig.ItemType.Coin && entry.quantity > 0);
        Message.text = entries.Count == 0 ? Langs.EmptyWarehouse : "";
        var content = scroll.content;
        while (content.childCount < entries.Count)
        {
            int index = content.childCount;
            var card = Instantiate(template, content, false);
            card.name = $"ItemCard{index + 1:D2}";
            card.GetComponent<Button>().onClick.AddListener(() => ShowDetails(entries[index]));
        }
        for (int i = 0; i < content.childCount; i++)
        {
            var card = content.GetChild(i);
            card.gameObject.SetActive(i < entries.Count);
            if (i < entries.Count) RenderCard(card, entries[i]);
        }
        scroll.StopMovement();
        content.anchoredPosition = Vector2.zero;
    }
}
