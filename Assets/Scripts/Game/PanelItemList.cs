using UnityEngine;
using UnityEngine.UI;

public abstract class PanelItemList : PanelBase
{
    protected abstract bool IsShop { get; }
    protected ChestCatalog Catalog { get; private set; }
    protected Transform Body { get; private set; }
    protected Text Message { get; private set; }
    private protected Warehouse Inventory { get; private set; }

    protected override void OnInit()
    {
        Catalog = Resources.Load<ChestCatalog>("ChestCatalog");
        Body = transform.Find("PanelContent");
        Body.Find("TitleText").GetComponent<Text>().text = IsShop ? Langs.Shop : Langs.Warehouse;
        Body.Find("CloseButton").GetComponent<Button>().onClick.AddListener(Close);
        Message = Body.Find("MessageText").GetComponent<Text>();
    }

    protected override void OnShow() => Inventory = Warehouse.Load();

    #region 物品卡片与详情
    private protected void RenderIcon(Image icon, Warehouse.Entry entry, ChestCatalog.Item item)
    {
        icon.sprite = item?.PreviewSprite;
        icon.enabled = icon.sprite != null;
        if (!IsShop) return;

        // 药水和种子图标四周留白较多，统一它们在商品卡和详情中的视觉大小。
        bool padded = entry.type == GameDataConfig.ItemType.SpeedPotion ||
                      entry.type == GameDataConfig.ItemType.FastGrowthGrassSeed;
        icon.rectTransform.localScale = Vector3.one * (padded ? 1.28f : 1f);
    }

    private protected void RenderCard(Transform card, Warehouse.Entry entry)
    {
        var item = entry.Resolve(Catalog);
        RenderIcon(card.Find("ItemIcon").GetComponent<Image>(), entry, item);
        card.Find("ItemNameText").GetComponent<Text>().text = entry.Label(Catalog);
        if (IsShop)
            card.Find("PriceText").GetComponent<Text>().text = item.Price.ToString();
        else
            card.Find("QuantityText").GetComponent<Text>().text = Langs.Quantity(Inventory.Remaining(entry));
    }

    private protected void ShowDetails(Warehouse.Entry entry)
    {
        var panel = GetPanel(ViewManager.ItemDetail);
        if (panel) panel.Show(entry, Catalog, IsShop ? Inventory.Count(entry) : Inventory.Remaining(entry), IsShop);
    }
    #endregion
}
