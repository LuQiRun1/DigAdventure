using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using System.Collections.Generic;

[DisallowMultipleComponent]
public class fightHub : MonoBehaviour
{
    private (Button button, UnityAction callback)[] bindings;
    [SerializeField, Tooltip("战斗界面下动态加载弹窗和提示的父节点。")]
    private RectTransform panelRoot;
    [SerializeField, Tooltip("GameUI 下常驻的主页实例。")]
    private PanelHomeUI home;
    [SerializeField] private PanelQuickItems quickItems;
    internal PanelHomeUI Home => home;
    private PanelManager panels;
    internal bool HasPopup => panels.HasPopup;
    internal bool IsTreasureGuideActive => panels != null && panels.IsTreasureGuideActive();
    internal DigAdventureGameManager Game { get; private set; }
    private DigAdventureGameBoard board;
    private ChestCatalog itemCatalog;
    private List<MonsterPatrolView> introductionMonsters;
    private SurvivalChallengeManager survival;
    private int survivalLevel;
    private readonly RunSettlement settlement = new RunSettlement();
    internal bool CanLeave => isActiveAndEnabled && !panels.HasPopup && Adventurer &&
        board.IsExitCell(Adventurer.CurrentCell) && (board.IsSurvival ? survival != null && survival.ExitOpen : itemCatalog &&
        panels.GetPanel(ViewManager.Backpack, loadIfMissing: false)?.ContainsItem(
            itemCatalog.GetItem(GameDataConfig.ItemType.Key)) == true);
    private int lastDigRevision, lastScanRevision;
    private RectTransform bottomBar, levelInfo, canvasRect;
    private ForestPad pad;
    internal AdventurerView Adventurer => board ? board.Adventurer : null;
    internal RectTransform GuidePadCenter => pad ? pad.GuideCenter : null;
    internal RectTransform GuidePad => pad ? (RectTransform)pad.GetComponentInParent<ForestPadSurface>().transform : null;

    internal Vector2 PlayAreaY
    {
        get
        {
            Rect canvas = canvasRect.rect;
            float bottom = canvasRect.InverseTransformPoint(bottomBar.TransformPoint(Vector3.up * bottomBar.rect.yMax)).y;
            float top = canvasRect.InverseTransformPoint(levelInfo.TransformPoint(Vector3.up * levelInfo.rect.yMin)).y;
            return new Vector2(Mathf.InverseLerp(canvas.yMin, canvas.yMax, bottom),
                Mathf.InverseLerp(canvas.yMin, canvas.yMax, top));
        }
    }

    internal PanelManager Initialize(DigAdventureGameManager game)
    {
        Game = game;
        itemCatalog = Resources.Load<ChestCatalog>("ChestCatalog");
        canvasRect = (RectTransform)GetComponentInParent<Canvas>(true).rootCanvas.transform;
        bottomBar = (RectTransform)transform.Find("BottomBar");
        levelInfo = (RectTransform)transform.Find("LevelInfo");
        // 路径以当前挂载脚本的 FightUI 为起点。
        bindings = new (Button, UnityAction)[]
        {
            (FindButton("BottomBar/BackpackButton"), OnBackpackClick),
            (FindButton("BottomBar/TaskButton"), OnTaskClick),
            (FindButton("LevelInfo/PauseButton"), OnPauseClick)
        };
        panels = new PanelManager(this, panelRoot);
        pad = GetComponentInChildren<ForestPadSurface>(true).Pad;
        pad.Tapped += PadTap;
        pad.DirectionTapped += PadStep;
        pad.HoldStarted += PadHold;
        pad.Released += PadRelease;
        pad.DirectionChanged += PadDirection;
        quickItems.Initialize(panels, false);
        return panels;
    }

    private void PadTap() { if (!HasPopup && Adventurer && !panels.HandleGuidePadTap()) Adventurer.TryDigCurrentCell(); }
    private void PadStep(Vector2 direction) { if (!HasPopup && Adventurer) Adventurer.StepWithPad(direction); }
    private void PadHold() { if (!HasPopup && Adventurer && !panels.BlockGuidePadHold()) Adventurer.BeginPadDig(); }
    private void PadRelease() { if (Adventurer) Adventurer.EndPadDig(); }
    private void PadDirection(Vector2 value) { if (Adventurer) Adventurer.SetPadDirection(HasPopup ? Vector2.zero : value); }

    private void LateUpdate()
    {
        CheckMonsterIntroductions();
        var player = Adventurer;
        if (pad) pad.SetDigProgress(player && !HasPopup ? player.PadDigProgress : 0f);
    }

    internal void BeginFight(DigAdventureGameBoard current, int level)
    {
        introductionMonsters = new List<MonsterPatrolView>(current.GetComponentsInChildren<MonsterPatrolView>());
        board = current;
        settlement.Clear();
        board.Panels = panels;
        var backpack = panels.GetPanel(ViewManager.Backpack);
        backpack.EquipPrepared(Adventurer, board.IsSurvival);
        quickItems.Bind(backpack);
        lastDigRevision = 0;
        lastScanRevision = 0;
        levelInfo.Find("LevelText").GetComponent<Text>().text = board.IsSurvival ? $"生存 {level}" : Langs.Level(level);
        gameObject.SetActive(true);
        if (board.IsSurvival)
        {
            survivalLevel = level;
            survival = new SurvivalChallengeManager(board, board.SurvivalConfig, backpack, itemCatalog);
        }
        if (!board.IsSurvival && level == 1)
        {
            var guide = panels.GetPanel(ViewManager.TreasureGuide);
            if (guide) guide.Begin(Adventurer);
        }
    }

    internal void RecordConsumable(ChestCatalog.Item item)
    {
        if (survival == null)
            Warehouse.CountSettlementItem(settlement.Consumed, Warehouse.Identify(itemCatalog, item), 1);
    }

    internal void RecordAcquired(ChestCatalog.Item item, int quantity)
    {
        Warehouse.CountSettlementItem(settlement.Acquired, Warehouse.Identify(itemCatalog, item), quantity);
        if (item is ChestCatalog.Chest chest && chest.carriedLoot != null)
            foreach (var loot in chest.carriedLoot)
                Warehouse.CountSettlementItem(settlement.Acquired,
                    Warehouse.Identify(itemCatalog, loot.Resolve(itemCatalog)), loot.quantity);
    }

    internal void GetDefeatResult(out List<Warehouse.Entry> consumed, out List<Warehouse.Entry> lost)
    {
        consumed = new List<Warehouse.Entry>(settlement.Consumed);
        lost = settlement.Lost();
    }

    internal void EndFight(bool completed, List<Warehouse.Entry> gained, List<Warehouse.Entry> consumed)
    {
        introductionMonsters = null;
        if (completed && board)
        {
            consumed.AddRange(settlement.Consumed);
            panels.GetPanel(ViewManager.Backpack, loadIfMissing: false)?.DepositOnEscape(itemCatalog, gained, consumed,
                board.IsSurvival);
        }
        quickItems.Unbind();
        // 恢复教程临时提升的摇杆层级后，再停用战斗界面。
        panels.CloseAll();
        gameObject.SetActive(false);
        panels.Release(ViewManager.Backpack);
        board = null;
        survival = null;
    }

    private Button FindButton(string path)
    {
        var target = transform.Find(path);
        if (target && target.TryGetComponent<Button>(out var button))
            return button;

        Debug.LogError($"FightUI/{path} 找不到 Button 组件。", this);
        return null;
    }

    private void OnEnable() => SetListening(true);

    private void OnDisable()
    {
        SetListening(false);
        panels.CloseAll();
    }

    private void SetListening(bool listen)
    {
        foreach (var (button, callback) in bindings)
        {
            if (!button) continue;

            if (listen)
                button.onClick.AddListener(callback);
            else
                button.onClick.RemoveListener(callback);
        }
    }

    #region 战斗面板
    public void OnBackpackClick()
    {
        if (panels.HasPopup) return;
        var adventurer = Adventurer;
        if (adventurer) adventurer.CancelShovelAction();
        panels.ShowPanel(ViewManager.Backpack);
    }

    public void OnTaskClick()
    {
        if (survival != null) { Game.ShowToast(survival.ExitOpen ? "出口已开启" : "坚持到倒计时结束，前往出口撤离"); return; }
        if (!panels.HasPopup) panels.ShowPanel(ViewManager.Task);
    }

    private void CheckMonsterIntroductions()
    {
        if (!board || panels.HasPopup || Time.timeScale <= 0f || introductionMonsters == null) return;
        Camera camera = Camera.main;
        if (!camera) return;
        Vector2 limits = PlayAreaY;
        foreach (var monster in introductionMonsters)
        {
            if (!monster || !monster.isActiveAndEnabled || !monster.IntroductionIllustration ||
                PlayerPrefs.GetInt(monster.IntroductionKey, 0) != 0) continue;
            var renderer = monster.GetComponent<SpriteRenderer>();
            if (!renderer || !renderer.enabled) continue;
            Bounds bounds = renderer.bounds;
            Vector3 min = camera.WorldToViewportPoint(bounds.min);
            Vector3 max = camera.WorldToViewportPoint(bounds.max);
            if (max.z < camera.nearClipPlane || min.z > camera.farClipPlane ||
                max.x < 0f || min.x > 1f || max.y < limits.x || min.y > limits.y) continue;
            var panel = panels.GetPanel(ViewManager.MonsterIntro);
            if (panel) panel.ShowMonster(monster);
            return;
        }
    }

    internal void RegisterMonster(MonsterPatrolView monster)
    {
        if (monster && introductionMonsters != null) introductionMonsters.Add(monster);
    }

    private void Update()
    {
        if (survival != null && !panels.HasPopup)
        {
            survival.Tick(Time.deltaTime);
            int seconds = Mathf.CeilToInt(survival.SecondsRemaining);
            levelInfo.Find("LevelText").GetComponent<Text>().text = $"生存 {survivalLevel} · {seconds / 60:00}:{seconds % 60:00}";
        }
        var player = Adventurer;
        if (player && lastScanRevision != player.ScanRevision)
        {
            lastScanRevision = player.ScanRevision;
            if (!panels.HasPopup)
            {
                var tips = panels.GetPanel(ViewManager.DigTips);
                if (tips) tips.ShowAt(player.GuideCellCenter(player.CurrentCell), player.LastScanDistance, player);
            }
        }
        if (player && lastDigRevision != player.DigRevision)
        {
            lastDigRevision = player.DigRevision;
            if (!panels.HasPopup)
            {
                var tips = panels.GetPanel(ViewManager.DigTips);
                if (tips) tips.ShowAt(player.LastDigPosition, player.NearestChestFromLastDig(tips.IncludeDepth), player);
            }
        }
        if (panels.HasPopup) return;
        WorldPickup target = null;
        if (player)
        {
            foreach (var pickup in WorldPickup.Active)
            {
                if (pickup.Automatic || !CanReach(pickup) || !pickup.HasActions) continue;
                target = pickup;
                break;
            }
        }
        bool canLeave = CanLeave;
        bool show = target || canLeave;
        var dropInfo = panels.GetPanel(ViewManager.DropInfo, loadIfMissing: show);
        if (!dropInfo) return;
        if (!show)
        {
            if (dropInfo.isActiveAndEnabled) dropInfo.Close();
            return;
        }
        dropInfo.Show(target, canLeave);
        if (target && Input.GetKeyDown(KeyCode.E)) dropInfo.PickUp();
    }

    internal bool CanReach(WorldPickup pickup) =>
        isActiveAndEnabled && Adventurer && pickup && pickup.isActiveAndEnabled && Adventurer.IsOnCell(pickup.Center);

    internal bool StorePickup(WorldPickup pickup)
    {
        if (!CanReach(pickup) || !pickup.CanPickup) return false;
        var backpack = panels.GetPanel(ViewManager.Backpack);
        return backpack && backpack.TryStorePickup(pickup.ItemForPickup, pickup.Label, Adventurer,
            pickup.StartingItems, pickup.AlreadyCollected);
    }

    internal void ViewChest(WorldPickup pickup)
    {
        if (panels.HasPopup || !CanReach(pickup) || !pickup.CanView) return;
        var backpack = panels.GetPanel(ViewManager.Backpack);
        if (backpack) pickup.ShowContents(panels, backpack);
    }
    #endregion

    public void OnPauseClick()
    {
        if (!panels.HasPopup) panels.ShowPanel(ViewManager.Pause);
    }

}
