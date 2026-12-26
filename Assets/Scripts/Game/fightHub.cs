using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using System.Globalization;

[DisallowMultipleComponent]
public class fightHub : MonoBehaviour
{
    private (Button button, UnityAction callback)[] bindings;
    [SerializeField, Tooltip("战斗界面下动态加载弹窗和提示的父节点。")]
    private RectTransform panelRoot;
    private PanelManager panels;
    internal DigAdventureGameManager Game { get; private set; }
    private DigAdventureGameBoard board;
    private ChestCatalog itemCatalog;
    internal bool CanLeave => isActiveAndEnabled && !panels.HasPopup && Adventurer &&
        board.IsExitCell(Adventurer.CurrentCell) && itemCatalog &&
        panels.GetPanel(ViewManager.Backpack, loadIfMissing: false)?.ContainsItem(
            itemCatalog.GetItem(GameDataConfig.ItemType.Key)) == true;
    private int lastDigRevision;
    private Text detectTimeText;
    private Text digTimeText;
    private RectTransform tools, stageProgress, canvasRect;
    internal AdventurerView Adventurer => board ? board.Adventurer : null;

    internal Vector2 PlayAreaY
    {
        get
        {
            Rect canvas = canvasRect.rect;
            float bottom = canvasRect.InverseTransformPoint(tools.TransformPoint(Vector3.up * tools.rect.yMax)).y;
            float top = canvasRect.InverseTransformPoint(stageProgress.TransformPoint(Vector3.up * stageProgress.rect.yMin)).y;
            return new Vector2(Mathf.InverseLerp(canvas.yMin, canvas.yMax, bottom),
                Mathf.InverseLerp(canvas.yMin, canvas.yMax, top));
        }
    }

    internal PanelManager Initialize(DigAdventureGameManager game)
    {
        Game = game;
        itemCatalog = Resources.Load<ChestCatalog>("ChestCatalog");
        canvasRect = (RectTransform)GetComponentInParent<Canvas>(true).rootCanvas.transform;
        tools = (RectTransform)transform.Find("Tools");
        stageProgress = (RectTransform)transform.Find("StageProgress");
        // 路径以当前挂载脚本的 FightUI 为起点。
        bindings = new (Button, UnityAction)[]
        {
            (FindButton("BottomBar/BackpackButton"), OnBackpackClick),
            (FindButton("BottomBar/TaskButton"), OnTaskClick),
            (FindButton("BottomBar/MapButton"), OnMapClick),
            (FindButton("LevelInfo/PauseButton"), OnPauseClick),
            (FindButton("Tools/DetectButton"), OnDetectClick),
            (FindButton("Tools/DigButton"), OnDigClick)
        };
        detectTimeText = FindTimeText("Tools/DetectButton/TimerText");
        digTimeText = FindTimeText("Tools/DigButton/TimerText");
        panels = new PanelManager(this, panelRoot);
        return panels;
    }

    internal void BeginFight(DigAdventureGameBoard current, int level)
    {
        board = current;
        board.Panels = panels;
        lastDigRevision = 0;
        transform.Find("LevelInfo/LevelText").GetComponent<Text>().text = Langs.Level(level);
        gameObject.SetActive(true);
    }

    internal void EndFight(bool completed)
    {
        if (completed && board)
            panels.GetPanel(ViewManager.Backpack, loadIfMissing: false)?.DepositOnEscape(itemCatalog);
        gameObject.SetActive(false);
        panels.Release(ViewManager.Backpack);
        board = null;
    }

    private Text FindTimeText(string path)
    {
        var target = transform.Find(path);
        if (target && target.TryGetComponent<Text>(out var label))
            return label;

        Debug.LogError($"FightUI/{path} 找不到 Text 组件。", this);
        return null;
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
        if (!panels.HasPopup) panels.ShowPanel(ViewManager.Task);
    }

    private void Update()
    {
        var player = Adventurer;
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
                if (!CanReach(pickup) || !pickup.HasActions) continue;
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
        return backpack && backpack.TryStorePickup(pickup.ItemForPickup, pickup.Label, Adventurer);
    }

    internal void ViewChest(WorldPickup pickup)
    {
        if (panels.HasPopup || !CanReach(pickup) || !pickup.CanView) return;
        var backpack = panels.GetPanel(ViewManager.Backpack);
        if (backpack) pickup.ShowContents(panels, backpack);
    }
    #endregion

    public void OnMapClick()
    {
        
    }
    public void OnPauseClick()
    {
        if (!panels.HasPopup) panels.ShowPanel(ViewManager.Pause);
    }

    public void OnDetectClick()
    {
        if (panels.HasPopup) return;
        var adventurer = Adventurer;
        if (adventurer) adventurer.TryStartScan();
        RefreshTimers();
    }

    public void OnDigClick()
    {
        if (panels.HasPopup) return;
        var adventurer = Adventurer;
        if (adventurer) adventurer.TryDigCurrentCell();
        RefreshTimers();
    }

    private void LateUpdate() => RefreshTimers();

    private void RefreshTimers()
    {
        var adventurer = Adventurer;
        if (!adventurer || !adventurer.HasShovel) return;

        if (detectTimeText)
            detectTimeText.text = FormatSeconds(adventurer.ScanSecondsRemaining);
        if (digTimeText)
            digTimeText.text = adventurer.UsesManualDig
                ? $"{adventurer.DigClicksRemaining}次"
                : FormatSeconds(adventurer.DigSecondsRemaining);
    }

    private static string FormatSeconds(float seconds) =>
        (Mathf.Ceil(seconds * 10f) / 10f).ToString("0.0", CultureInfo.InvariantCulture) + "s";
}
