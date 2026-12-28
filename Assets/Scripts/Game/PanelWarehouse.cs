using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class PanelWarehouse : PanelItemList
{
    protected override bool IsShop => false;

    [SerializeField] private Button[] tabs;
    [SerializeField] private Button previous, next, sell, use;
    [SerializeField] private RectTransform slots, details;
    [SerializeField] private Image detailIcon;
    [SerializeField] private Text detailTitle, category, owned, description, pageText, useLabel;
    [SerializeField] private Sprite emptySlot, itemSlot, selectedSlot;

    private readonly List<Warehouse.Entry> entries = new List<Warehouse.Entry>();
    private int filter, page, selection;

    protected override void OnInit()
    {
        base.OnInit();
        for (int i = 0; i < tabs.Length; i++)
        {
            int tab = i;
            tabs[i].onClick.AddListener(() => SetFilter(tab));
        }
        for (int i = 0; i < slots.childCount; i++)
        {
            int index = i;
            slots.GetChild(i).GetComponent<Button>().onClick.AddListener(() => Select(index));
        }
        previous.onClick.AddListener(() => SetPage(page - 1));
        next.onClick.AddListener(() => SetPage(page + 1));
        sell.onClick.AddListener(OpenSale);
        use.onClick.AddListener(TogglePrepared);
    }

    protected override void OnShow()
    {
        base.OnShow();
        SetFilter(0);
    }

    private int PageSize => slots.childCount;
    private int PageCount => Mathf.Max(1, Mathf.CeilToInt((float)entries.Count / PageSize));

    private static int ItemCategory(Warehouse.Entry entry, ChestCatalog.Item item)
    {
        if (item is ChestCatalog.Consumable) return 1;
        if (item is ChestCatalog.Shovel) return 3;
        return entry.type == GameDataConfig.ItemType.TreasureChest ? 0 : 2;
    }

    private void RebuildEntries()
    {
        entries.Clear();
        foreach (var entry in Inventory.items)
        {
            if (entry.type == GameDataConfig.ItemType.Coin || Inventory.Remaining(entry) <= 0) continue;
            if (filter == 0 || ItemCategory(entry, Catalog ? entry.Resolve(Catalog) : null) == filter)
                entries.Add(entry);
        }
    }

    private void SetFilter(int index)
    {
        filter = index;
        RebuildEntries();
        for (int i = 0; i < tabs.Length; i++)
        {
            bool active = i == filter;
            tabs[i].image.color = active ? new Color32(31, 140, 117, 255) : Color.white;
            tabs[i].GetComponentInChildren<Text>().color = active
                ? new Color32(255, 239, 196, 255) : new Color32(88, 38, 15, 255);
        }
        SetPage(0);
    }

    private void SetPage(int index)
    {
        page = Mathf.Clamp(index, 0, PageCount - 1);
        selection = page * PageSize;
        Refresh();
    }

    private void Select(int index)
    {
        selection = page * PageSize + index;
        Refresh();
    }

    private void Refresh()
    {
        Message.text = entries.Count == 0 ? (filter == 0 ? Langs.EmptyWarehouse : "此分类暂无物品") : "";
        for (int i = 0; i < PageSize; i++)
        {
            var card = slots.GetChild(i);
            int index = page * PageSize + i;
            bool occupied = index < entries.Count;
            var button = card.GetComponent<Button>();
            button.interactable = occupied;
            button.image.sprite = !occupied ? emptySlot : index == selection ? selectedSlot : itemSlot;
            for (int child = 0; child < card.childCount; child++)
                card.GetChild(child).gameObject.SetActive(occupied);
            if (occupied && Catalog) RenderCard(card, entries[index]);
        }

        pageText.text = PageCount > 1 ? Langs.Page(page + 1, PageCount) : "";
        previous.gameObject.SetActive(PageCount > 1);
        next.gameObject.SetActive(PageCount > 1);
        previous.interactable = page > 0;
        next.interactable = page + 1 < PageCount;

        details.gameObject.SetActive(selection < entries.Count);
        if (selection >= entries.Count || !Catalog) return;
        var entry = entries[selection];
        var item = entry.Resolve(Catalog);
        detailTitle.text = entry.Label(Catalog);
        detailIcon.sprite = item?.PreviewSprite;
        detailIcon.enabled = detailIcon.sprite != null;
        category.text = ItemCategory(entry, item) switch { 1 => "消耗品", 2 => "材料", 3 => "工具", _ => "宝箱" };
        int remaining = Inventory.Remaining(entry);
        owned.text = $"仓库数量：{remaining}";
        description.text = Langs.ItemDescription(entry.type, item);
        if (item is ChestCatalog.Shovel shovel) description.text += "\n" + Langs.ShovelInfo(shovel);
        sell.interactable = item != null && remaining > 0;
        use.interactable = item is ChestCatalog.Consumable || item is ChestCatalog.Shovel;
        useLabel.text = Inventory.IsPrepared(entry) ? "取消携带" : "携带";
    }

    private void OpenSale()
    {
        if (selection >= entries.Count || !Catalog) return;
        var popup = GetPanel(ViewManager.Sale);
        if (popup) popup.Show(Inventory, entries[selection], Catalog, RefreshAfterStockChange);
    }

    private void RefreshAfterStockChange()
    {
        // 更换铲子时，原先携带的铲子也要重新显示在仓库里。
        var current = entries[selection];
        RebuildEntries();
        int index = entries.IndexOf(current);
        selection = index >= 0 ? index : Mathf.Clamp(selection, 0, Mathf.Max(0, entries.Count - 1));
        page = selection / PageSize;
        Refresh();
    }

    private void TogglePrepared()
    {
        if (selection >= entries.Count || !Catalog) return;
        var entry = entries[selection];
        var item = entry.Resolve(Catalog);
        if (!(item is ChestCatalog.Consumable) && !(item is ChestCatalog.Shovel)) return;
        Inventory.TogglePrepared(entry);
        RefreshAfterStockChange();
    }
}
