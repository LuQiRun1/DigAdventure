using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using System.Globalization;

[DisallowMultipleComponent]
public class fightHub : MonoBehaviour
{
    private (Button button, UnityAction callback)[] bindings;
    private DigAdventureGameBoard board;
    private BackpackPanel backpack;
    private BackpackPanel chestTemplate;
    private DropInfoPanel dropInfo;
    private ChestCatalog itemCatalog;
    internal bool CanLeave => isActiveAndEnabled && !BackpackPanel.OpenPanel && Adventurer && board &&
        board.IsExitCell(Adventurer.CurrentCell) && backpack && itemCatalog &&
        backpack.ContainsItem(itemCatalog.GetItem(GameDataConfig.ItemType.Key));
    private DigTipsPanel digTips;
    private int lastDigRevision;
    private Text detectTimeText;
    private Text digTimeText;
    internal AdventurerView Adventurer => board ? board.Adventurer : null;

    private void Awake()
    {
        itemCatalog = Resources.Load<ChestCatalog>("ChestCatalog");
        // 路径以当前挂载脚本的 FightUI 为起点。
        bindings = new (Button, UnityAction)[]
        {
            (FindButton("down/backpackBtn"), OnBackpackClick),
            (FindButton("down/mapBtn"), OnMapClick),
            (FindButton("Info/pauseBtn"), OnPauseClick),
            (FindButton("prop/detectBtn"), OnDetectClick),
            (FindButton("prop/digBtn"), OnDigClick)
        };
        detectTimeText = FindTimeText("prop/detectBtn/timeText");
        digTimeText = FindTimeText("prop/digBtn/timeText");
        board = FindObjectOfType<DigAdventureGameBoard>();
        foreach (var panel in GetComponentInParent<Canvas>().rootCanvas.GetComponentsInChildren<BackpackPanel>(true))
        {
            if (panel.IsChest) chestTemplate = panel;
            else backpack = panel;
        }
        if (chestTemplate) chestTemplate.Close();
        if (backpack) backpack.Close();
        dropInfo = GetComponentInParent<Canvas>().rootCanvas.GetComponentInChildren<DropInfoPanel>(true);
        if (dropInfo) dropInfo.Initialize(this);
        digTips = GetComponentInParent<Canvas>().rootCanvas.GetComponentInChildren<DigTipsPanel>(true);
        if (digTips) digTips.Initialize();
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
        if (dropInfo) dropInfo.Show(null);
        if (digTips) digTips.gameObject.SetActive(false);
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

    public void OnBackpackClick()
    {
        var adventurer = Adventurer;
        if (adventurer) adventurer.CancelShovelAction();
        if (backpack) backpack.Open(adventurer ? adventurer.EquippedShovel : null, adventurer);
    }
    private void Update()
    {
        if (digTips && Adventurer && lastDigRevision != Adventurer.DigRevision)
        {
            lastDigRevision = Adventurer.DigRevision;
            digTips.ShowAt(Adventurer.LastDigPosition, Adventurer.NearestChestFromLastDig(digTips.IncludeDepth), Adventurer);
        }
        if (!dropInfo) return;
        WorldPickup target = null;
        if (!BackpackPanel.OpenPanel && Adventurer)
        {
            foreach (var pickup in WorldPickup.Active)
            {
                if (!CanReach(pickup) || !pickup.HasActions) continue;
                target = pickup;
                break;
            }
        }
        dropInfo.Show(target, CanLeave);
        if (target && Input.GetKeyDown(KeyCode.E)) dropInfo.PickUp();
    }

    internal bool CanReach(WorldPickup pickup) =>
        isActiveAndEnabled && Adventurer && pickup && pickup.isActiveAndEnabled && Adventurer.IsOnCell(pickup.Center);

    internal bool StorePickup(WorldPickup pickup)
    {
        if (!backpack || !CanReach(pickup) || !pickup.CanPickup) return false;
        return backpack.TryStorePickup(pickup.ItemForPickup, pickup.Label, Adventurer);
    }

    internal void ViewChest(WorldPickup pickup)
    {
        if (chestTemplate && backpack && CanReach(pickup) && pickup.CanView)
            pickup.ShowContents(chestTemplate, backpack, Adventurer);
    }

    public void OnMapClick()
    {
        
    }
    public void OnPauseClick()
    {
        var adventurer = Adventurer;
        if (adventurer) adventurer.CancelShovelAction();
    }

    public void OnDetectClick()
    {
        var adventurer = Adventurer;
        if (adventurer) adventurer.TryStartScan();
        RefreshTimers();
    }

    public void OnDigClick()
    {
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
