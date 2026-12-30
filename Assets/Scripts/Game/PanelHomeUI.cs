using UnityEngine;
using UnityEngine.UI;

public sealed class PanelHomeUI : PanelBase
{
    private const float LogoCycleSeconds = 3.2f;
    private const float LogoScaleIncrease = 0.06f;

    private Button start, select;
    private Text coins, cost, level;
    private RectTransform top, body;
    private Transform logo;
    private Vector3 logoBaseScale;
    private float logoAnimationStartedAt;
    private BlockEnergy energy;
    private long lastSecond;
    private DigAdventureGameManager Game => Hub.Game;

    protected override void OnInit()
    {
        body = (RectTransform)transform.Find("HomeContent");
        logo = body.Find("Logo");
        if (logo) logoBaseScale = logo.localScale;
        top = (RectTransform)transform.Find("top");
        var buttons = top.Find("btns");
        buttons.Find("ButtonSet").GetComponent<Button>().onClick.AddListener(() => ShowPanel(ViewManager.Setting));
        energy = new BlockEnergy(buttons.Find("energy"), OnEnergyClick, OnAddEnergyClick);
        var gold = buttons.Find("gold");
        coins = gold.Find("text").GetComponent<Text>();
        gold.GetComponent<Button>().onClick.AddListener(OnGoldClick);
        level = body.Find("SelectLevelButton/LevelText").GetComponent<Text>();
        cost = body.Find("StartButton/EnergyCostText").GetComponent<Text>();
        var oldMessage = body.Find("MessageText");
        if (oldMessage) oldMessage.gameObject.SetActive(false);
        start = body.Find("StartButton").GetComponent<Button>();
        start.transform.Find("Label").GetComponent<Text>().text = Langs.Start;
        start.onClick.AddListener(Game.StartGame);
        select = body.Find("SelectLevelButton").GetComponent<Button>();
        select.transform.Find("Label").GetComponent<Text>().text = Langs.Select;
        select.onClick.AddListener(Game.ShowLevels);
        foreach (int id in GameConfig.isGm ? Game.EntertainmentLevels : System.Array.Empty<int>())
        {
            var survival = Instantiate(select, body, false);
            survival.name = $"SurvivalButton_{id}";
            var rect = (RectTransform)survival.transform;
            rect.anchoredPosition += Vector2.up * ((rect.rect.height + 16f) * id);
            var levelLabel = survival.transform.Find("LevelText");
            if (levelLabel) levelLabel.gameObject.SetActive(false);
            survival.transform.Find("Label").GetComponent<Text>().text = $"生存挑战 {id}";
            survival.onClick.RemoveAllListeners();
            survival.onClick.AddListener(() => Game.StartSurvival(id));
        }
        BindEntry("ShopButton", Langs.Shop, ViewManager.Shop);
        BindEntry("WarehouseButton", Langs.Warehouse, ViewManager.Warehouse);
        BindEntry("BackpackButton", "背包", ViewManager.HomeBackpack);
    }

    private void BindEntry<T>(string path, string label, PanelConfig<T> config) where T : PanelBase
    {
        var button = transform.Find(path).GetComponent<Button>();
        button.transform.Find("Label").GetComponent<Text>().text = label;
        button.onClick.AddListener(() => ShowPanel(config));
    }

    protected override void OnShow()
    {
        logoAnimationStartedAt = Time.unscaledTime;
        FitTopBar();
        PlayerData.I.OnWarehouseJson += OnWarehouseChanged;
        RefreshCoins();
        Refresh();
    }

    protected override void OnHide()
    {
        PlayerData.I.OnWarehouseJson -= OnWarehouseChanged;
        if (logo) logo.localScale = logoBaseScale;
    }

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

    private static void OnGoldClick()
    {
        if (!GameConfig.isGm)
        {
            // 接入视频后，仅在完整播放的回调中发放金币。
            Debug.Log("视频");
            return;
        }
        Warehouse.Load().AddCoins(GameConfig.HomeCoinReward);
    }
    #endregion

    internal void Refresh()
    {
        RefreshLevel();
        UpdateEnergy(DigAdventureGameManager.Now);
    }

    internal void RefreshLevel()
    {
        select.gameObject.SetActive(GameConfig.EnableLevelSelection);
        select.interactable = Game.Levels.Count > 0;
        level.text = select.interactable ? Langs.Level(Game.SelectedLevel) : Langs.NoLevel;
    }

    private void OnEnergyClick()
    {
        UpdateEnergy(DigAdventureGameManager.Now);
        if (Game.Energy < Game.MaxEnergy)
        {
            ShowPanel(ViewManager.Energy);
            return;
        }
        Game.ShowToast(Langs.EnergyFull);
    }

    private void OnAddEnergyClick()
    {
        if (!GameConfig.isGm)
        {
            Debug.Log("广告");
            return;
        }

        long now = DigAdventureGameManager.Now;
        Game.RefreshEnergy(now);
        if (Game.Energy >= Game.MaxEnergy)
        {
            Game.ShowToast(Langs.EnergyFull);
            return;
        }

        var data = PlayerData.I;
        data.Energy++;
        if (data.Energy >= Game.MaxEnergy) data.NextEnergyAt = 0;
        data.Save();
        UpdateEnergy(now);
    }

    private void Update()
    {
        if (logo)
        {
            float phase = (Time.unscaledTime - logoAnimationStartedAt) * (2f * Mathf.PI / LogoCycleSeconds);
            float pulse = (1f - Mathf.Cos(phase)) * 0.5f;
            logo.localScale = logoBaseScale * (1f + LogoScaleIncrease * pulse);
        }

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
