using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
[DefaultExecutionOrder(100)]
public sealed class WorldPickup : MonoBehaviour
{
    private static readonly List<WorldPickup> pickups = new List<WorldPickup>();
    public static IReadOnlyList<WorldPickup> Active => pickups;
    [SerializeField] private GameDataConfig.ItemType type;
    public GameDataConfig.ItemType Type { get => type; set => type = value; }
    [SerializeField] private GameDataConfig.ItemQuality quality;
    [SerializeField] private UnityEngine.Events.UnityEvent interaction;
    public GameDataConfig.ItemQuality Quality => quality;
    private static ChestCatalog catalog;
    private ChestCatalog.Item droppedItem;
    internal bool Automatic { get; set; }
    private string droppedLabel;
    internal bool StartingItems { get; private set; }
    internal bool AlreadyCollected { get; private set; }
    internal void RecordDiscovery(fightHub hub)
    {
        if (AlreadyCollected || !hub) return;
        hub.RecordAcquired(ItemForPickup, 1);
        AlreadyCollected = true;
    }
    public ChestCatalog.Item Settings => droppedItem ?? (catalog ? catalog.GetItem(type, quality) : null);
    public ChestCatalog.Item ItemForPickup => Settings is ChestCatalog.Chest chest
        ? chest.WithContents(savedLoot, savedCapacityCells, savedCapacity) : Settings;
    public void SetDroppedItem(ChestCatalog.Item item, string label, bool startingItems = false, bool alreadyCollected = false)
    {
        StartingItems = startingItems;
        AlreadyCollected = alreadyCollected;
        droppedItem = item;
        droppedLabel = label;
        quality = item.Quality;
        if (item is ChestCatalog.Chest chest)
        {
            savedLoot = chest.carriedLoot;
            savedCapacityCells = chest.carriedCells;
            savedCapacity = chest.carriedCapacity;
        }
    }
    #region 诱饵肉
    internal LevelData BaitLevel { get; private set; }
    internal Vector2Int BaitCell { get; private set; }
    private bool eating;
    private Vector3 droppedCellCenter;
    private bool fitDroppedSprite;

    internal void FitDroppedSprite(Vector3 cellCenter)
    {
        droppedCellCenter = cellCenter;
        fitDroppedSprite = true;
        FitCurrentSprite(GetComponent<SpriteRenderer>());
    }

    private void FitCurrentSprite(SpriteRenderer renderer)
    {
        if (!fitDroppedSprite || !renderer || !renderer.sprite) return;
        Bounds bounds = renderer.sprite.bounds;
        float scale = .8f / Mathf.Max(.001f, bounds.size.x, bounds.size.y);
        transform.localScale = Vector3.one * scale;
        transform.localPosition = droppedCellCenter -
            transform.localRotation * Vector3.Scale(bounds.center, transform.localScale);
    }

    internal void PlaceBait(LevelData level, Vector2Int cell, ChestCatalog.Bait bait, SpriteRenderer sprite)
    {
        type = GameDataConfig.ItemType.BaitMeat;
        BaitLevel = level;
        BaitCell = cell;
        if (bait.IdleFrames?.Count > 0) StartCoroutine(AnimateBait(sprite, bait.IdleFrames));
    }

    private System.Collections.IEnumerator AnimateBait(SpriteRenderer sprite, IReadOnlyList<Sprite> frames)
    {
        var interval = new WaitForSeconds(0.15f);
        for (int i = 0; ; i = (i + 1) % frames.Count)
        {
            if (frames[i])
            {
                sprite.sprite = frames[i];
                FitCurrentSprite(sprite);
            }
            yield return interval;
        }
    }

    internal void BeginEating()
    {
        // 计时属于这块肉，后到的怪物不会重置计时或重复消耗。
        if (eating || !(Settings is ChestCatalog.Bait bait)) return;
        eating = true;
        StartCoroutine(ConsumeBait(bait.EatSeconds));
    }

    private System.Collections.IEnumerator ConsumeBait(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        gameObject.SetActive(false);
        Destroy(gameObject);
    }
    #endregion

    public bool CanView => opened;
    public bool CanPickup => !eating && !opened && Settings?.AllowPickup == true;
    public bool CanDestroy => !eating && !ContainsKey && (opened || Settings?.AllowDestroy == true);
    private bool ContainsKey
    {
        get
        {
            if (!(Settings is ChestCatalog.Chest)) return false;
            if (contents) return contents.ContainsItem(catalog.GetItem(GameDataConfig.ItemType.Key));
            if (savedLoot != null)
                foreach (var item in savedLoot)
                    if (item.type == GameDataConfig.ItemType.Key && item.quantity > 0) return true;
            return false;
        }
    }
    public bool CanInteract => !eating && !opened && Settings?.AllowInteraction == true;
    public bool HasActions => CanView || CanPickup || CanDestroy || CanOpen || CanInteract;
    public void Interact()
    {
        if (CanInteract) interaction?.Invoke();
    }
    public bool CanOpen => !opened && Settings is ChestCatalog.Chest chest && chest.AllowOpen;
    private bool opened;
    private IReadOnlyList<ChestCatalog.Loot> savedLoot;
    private Vector2Int savedCapacity;
    private IReadOnlyList<Vector2Int> savedCapacityCells;
    private PanelPopupChest contents;
    internal void ShowContents(PanelManager panels, PanelPopupBackage backpack)
    {
        if (!opened || !(Settings is ChestCatalog.Chest chest)) return;
        if (!contents)
        {
            contents = panels.CreatePanel(ViewManager.Chest);
            if (!contents) return;
            contents.InitializeChest(savedCapacity.x > 0 ? savedCapacity : chest.Capacity, savedLoot,
                savedCapacityCells ?? chest.CapacityCells, backpack, StartingItems, AlreadyCollected);
        }
        panels.ShowPanel(contents);
    }

    private void OnDestroy()
    {
        if (contents) Destroy(contents.gameObject);
    }
    private Vector3? landingCenter;

    public void InitializeChest(GameDataConfig.ItemQuality tier, Vector3 center, IReadOnlyList<ChestCatalog.Loot> loot, Vector2Int capacity, IReadOnlyList<Vector2Int> capacityCells)
    {
        savedLoot = loot;
        savedCapacity = capacity;
        savedCapacityCells = capacityCells;
        type = GameDataConfig.ItemType.TreasureChest;
        quality = tier;
        landingCenter = center;
    }

    public void OpenChest()
    {
        if (!CanOpen || !TryGetComponent<Animator>(out var animator)) return;
        animator.enabled = true;
        animator.Play(0, 0, 0f);
        opened = true;
    }

    public string Label => droppedLabel ?? (type == GameDataConfig.ItemType.Coin ? "金币" :
        type == GameDataConfig.ItemType.BaitMeat ? Langs.BaitMeat :
        type == GameDataConfig.ItemType.TreasureChest ? "宝箱（" + quality + "）" :
        type == GameDataConfig.ItemType.SpeedPotion ? "急速药水" : "急速生长草丛种子");
    public Vector3 Center => landingCenter ?? GetComponent<SpriteRenderer>().bounds.center;
    private void OnEnable()
    {
        if (!catalog) catalog = Resources.Load<ChestCatalog>("ChestCatalog");
        pickups.Add(this);
    }
    private void OnDisable()
    {
        pickups.Remove(this);
        if (contents) contents.Close();
    }
    private void Start()
    {
        var board = FindObjectOfType<DigAdventureGameBoard>();
        if (board && !landingCenter.HasValue) board.SortPickup(GetComponent<SpriteRenderer>());
    }
}
