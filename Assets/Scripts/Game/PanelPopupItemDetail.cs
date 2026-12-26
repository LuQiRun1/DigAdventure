using UnityEngine.UI;

public sealed class PanelPopupItemDetail : PanelBase
{
    private Image icon;
    private Text title, quality, owned, price, description, stats;

    protected override void OnInit()
    {
        var window = transform.Find("Window");
        window.Find("CloseButton").GetComponent<Button>().onClick.AddListener(Close);
        title = window.Find("TitleText").GetComponent<Text>();
        icon = window.Find("ItemIcon").GetComponent<Image>();
        quality = window.Find("ItemInfo/QualityText").GetComponent<Text>();
        owned = window.Find("ItemInfo/QuantityText").GetComponent<Text>();
        price = window.Find("ItemInfo/PriceText").GetComponent<Text>();
        description = window.Find("Details/DescriptionText").GetComponent<Text>();
        stats = window.Find("Details/StatsText").GetComponent<Text>();
    }

    internal void Show(Warehouse.Entry entry, ChestCatalog catalog, int quantity, bool showPrice)
    {
        var item = entry.Resolve(catalog);
        title.text = entry.Label(catalog);
        icon.sprite = item?.PreviewSprite;
        icon.enabled = icon.sprite != null;
        quality.text = item != null ? Langs.Quality(item.Quality) : "";
        owned.text = Langs.Owned(quantity);
        price.text = showPrice && item != null ? Langs.UnitPrice(item.Price) : "";
        price.gameObject.SetActive(price.text.Length > 0);
        description.text = Langs.ItemDescription(entry.type, item);
        stats.text = item is ChestCatalog.Shovel shovel ? Langs.ShovelInfo(shovel) : "";
        stats.gameObject.SetActive(stats.text.Length > 0);
        ShowPanel();
    }
}
