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
    private bool exitGuideEligible;
    private readonly List<Vector2Int> exitGuidePath = new List<Vector2Int>();
    private readonly List<Image> exitGuideArrows = new List<Image>();
    private Vector2Int exitGuideLastCell = new Vector2Int(int.MinValue, int.MinValue);
    private bool exitGuideHadKey;
    private Sprite exitGuideSprite;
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
        UpdateExitGuide(player);
    }

    internal void BeginFight(DigAdventureGameBoard current, int level)
    {
        introductionMonsters = new List<MonsterPatrolView>(current.GetComponentsInChildren<MonsterPatrolView>());
        board = current;
        exitGuideEligible = !current.IsSurvival && level >= 1 && level <= 4;
        exitGuideLastCell = new Vector2Int(int.MinValue, int.MinValue);
        exitGuideHadKey = false;
        exitGuidePath.Clear();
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
        HideExitGuide();
        // 恢复教程临时提升的摇杆层级后，再停用战斗界面。
        panels.CloseAll();
        gameObject.SetActive(false);
        panels.Release(ViewManager.Backpack);
        board = null;
        survival = null;
    }

    #region 前四关出口路引
    private void HideExitGuide()
    {
        foreach (var image in exitGuideArrows)
            if (image) image.gameObject.SetActive(false);
    }

    private void UpdateExitGuide(AdventurerView player)
    {
        var backpack = exitGuideEligible ? panels.GetPanel(ViewManager.Backpack, loadIfMissing: false) : null;
        bool hasKey = player && board && itemCatalog && backpack &&
            backpack.ContainsItem(itemCatalog.GetItem(GameDataConfig.ItemType.Key));
        if (!hasKey)
        {
            if (exitGuideHadKey) { exitGuidePath.Clear(); exitGuideLastCell = new Vector2Int(int.MinValue, int.MinValue); }
            exitGuideHadKey = false;
            HideExitGuide();
            return;
        }
        if (!exitGuideHadKey || exitGuideLastCell != player.CurrentCell)
        {
            exitGuideHadKey = true;
            exitGuideLastCell = player.CurrentCell;
            player.TryGuidePath(player.CurrentCell, board.Level.Exit, exitGuidePath);
        }
        var camera = Camera.main;
        if (HasPopup || !camera || exitGuidePath.Count < 2)
        {
            HideExitGuide();
            return;
        }
        if (!exitGuideSprite)
        {
            var template = Resources.Load<PanelPopupTreasureGuide>(ViewManager.TreasureGuide.Path);
            if (template) exitGuideSprite = template.RouteArrowSprite;
        }
        if (!exitGuideSprite) { HideExitGuide(); return; }
        int start = Mathf.Max(0, exitGuidePath.Count - 4);
        int count = exitGuidePath.Count - 1 - start;
        while (exitGuideArrows.Count < count)
        {
            var node = new GameObject("出口路引", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            node.layer = panelRoot.gameObject.layer;
            var rect = (RectTransform)node.transform;
            rect.SetParent(panelRoot, false);
            rect.anchorMin = rect.anchorMax = panelRoot.pivot;
            var image = node.GetComponent<Image>();
            image.sprite = exitGuideSprite;
            image.raycastTarget = false;
            exitGuideArrows.Add(image);
        }
        var canvas = panelRoot.GetComponentInParent<Canvas>().rootCanvas;
        var uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        for (int i = 0; i < exitGuideArrows.Count; i++)
        {
            var image = exitGuideArrows[i];
            image.gameObject.SetActive(i < count);
            if (i >= count) continue;
            int index = start + i;
            Vector2Int direction = exitGuidePath[index + 1] - exitGuidePath[index];
            Vector3 center = player.GuideCellCenter(exitGuidePath[index]);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(panelRoot, camera.WorldToScreenPoint(center), uiCamera, out var point) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(panelRoot, camera.WorldToScreenPoint(center + Vector3.right * player.GuideCellSize), uiCamera, out var edge)) continue;
            float width = Mathf.Abs(edge.x - point.x);
            float phase = Mathf.Repeat(Time.unscaledTime - i * .2f, 1.6f);
            float pulse = phase < .4f ? Mathf.Sin(phase / .4f * Mathf.PI) : 0f;
            var rect = image.rectTransform;
            rect.anchoredPosition = point + new Vector2(direction.x, -direction.y) * (width * .12f * pulse);
            rect.sizeDelta = Vector2.one * width * .45f * (1f + .3f * pulse);
            rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-direction.y, direction.x) * Mathf.Rad2Deg + 90f);
            image.color = Color.Lerp(new Color(1f, .85f, .55f, .65f), Color.white, pulse);
        }
    }
    #endregion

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
        if (!panels.HasPopup) panels.ShowPanel(ViewManager.AdventureGuide);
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
