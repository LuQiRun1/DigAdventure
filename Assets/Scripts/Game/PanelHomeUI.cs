using UnityEngine;
using UnityEngine.UI;

public sealed class PanelHomeUI : PanelBase
{
    private Button start, select;
    private Text coins, cost, level, message;
    private RectTransform top, body;
    private BlockEnergy energy;
    private float hideMessageAt;
    private long lastSecond;
    private DigAdventureGameManager Game => Hub.Game;

    protected override void OnInit()
    {
        body = (RectTransform)transform.Find("HomeContent");
        body.Find("TitleText").GetComponent<Text>().text = Langs.Title;
        top = (RectTransform)transform.Find("top");
        var buttons = top.Find("btns");
        buttons.Find("ButtonSet").GetComponent<Button>().onClick.AddListener(() => ShowPanel(ViewManager.Setting));
        energy = new BlockEnergy(buttons.Find("energy"), OnEnergyClick);
        coins = buttons.Find("gold/text").GetComponent<Text>();
        level = body.Find("SelectLevelButton/LevelText").GetComponent<Text>();
        cost = body.Find("StartButton/EnergyCostText").GetComponent<Text>();
        message = body.Find("MessageText").GetComponent<Text>();
        start = body.Find("StartButton").GetComponent<Button>();
        start.transform.Find("Label").GetComponent<Text>().text = Langs.Start;
        start.onClick.AddListener(Game.StartGame);
        select = body.Find("SelectLevelButton").GetComponent<Button>();
        select.transform.Find("Label").GetComponent<Text>().text = Langs.Select;
        select.onClick.AddListener(Game.ShowLevels);
        BindEntry("ShopButton", Langs.Shop, ViewManager.Shop);
        BindEntry("WarehouseButton", Langs.Warehouse, ViewManager.Warehouse);
    }

    private void BindEntry<T>(string path, string label, PanelConfig<T> config) where T : PanelBase
    {
        var button = transform.Find(path).GetComponent<Button>();
        button.transform.Find("Label").GetComponent<Text>().text = label;
        button.onClick.AddListener(() => ShowPanel(config));
    }

    protected override void OnShow()
    {
        FitTopBar();
        PlayerData.I.OnWarehouseJson += OnWarehouseChanged;
        RefreshCoins();
        Refresh();
    }

    protected override void OnHide() => PlayerData.I.OnWarehouseJson -= OnWarehouseChanged;

    #region 顶栏
    private void OnRectTransformDimensionsChange() => FitTopBar();

    private void FitTopBar()
    {
        if (!top || Screen.height <= 0) return;
        var area = ((RectTransform)transform).rect;
        if (area.height <= 0) return;
        // 顶栏按屏幕左上角定位，短屏随主页内容一起缩小，预留异形屏的顶部安全区。
        float scale = Mathf.Min(1f, area.height / body.sizeDelta.y);
        float inset = (Screen.height - Screen.safeArea.yMax) * area.height / Screen.height;
        top.localScale = Vector3.one * scale;
        top.anchoredPosition = Vector2.down * Mathf.Max(0f, inset - 40f * scale);
    }

    private void OnWarehouseChanged(string _) => RefreshCoins();

    private void RefreshCoins() => coins.text = Warehouse.Load().coins.ToString();
    #endregion

    internal void Refresh()
    {
        ShowMessage("");
        RefreshLevel();
        UpdateEnergy(DigAdventureGameManager.Now);
    }

    internal void RefreshLevel()
    {
        select.gameObject.SetActive(GameConfig.isGm);
        select.interactable = Game.Levels.Count > 0;
        level.text = select.interactable ? Langs.Level(Game.SelectedLevel) : Langs.NoLevel;
    }

    internal void ShowMessage(string text)
    {
        message.text = text;
        hideMessageAt = 0;
    }

    private void OnEnergyClick()
    {
        UpdateEnergy(DigAdventureGameManager.Now);
        if (Game.Energy < Game.MaxEnergy)
        {
            ShowPanel(ViewManager.Energy);
            return;
        }
        ShowMessage(Langs.EnergyFull);
        hideMessageAt = Time.unscaledTime + 2f;
    }

    private void Update()
    {
        if (hideMessageAt > 0 && Time.unscaledTime >= hideMessageAt) ShowMessage("");
        long now = DigAdventureGameManager.Now;
        if (now != lastSecond) UpdateEnergy(now);
    }

    private void UpdateEnergy(long now)
    {
        lastSecond = now;
        int remaining = Game.RefreshEnergy(now);
        energy.Refresh(Game.Energy, Game.MaxEnergy, remaining);
        int missing = Game.StartCost - Game.Energy;
        start.interactable = Game.Levels.Count > 0 && missing <= 0;
        cost.text = missing > 0 ? Langs.Missing(missing) : Langs.Cost(Game.StartCost);
    }
}
