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
    private string droppedLabel;
    public ChestCatalog.Item Settings => droppedItem ?? (catalog ? catalog.GetItem(type, quality) : null);
    public ChestCatalog.Item ItemForPickup => Settings is ChestCatalog.Chest chest
        ? chest.WithContents(savedLoot, savedCapacityCells, savedCapacity) : Settings;
    public void SetDroppedItem(ChestCatalog.Item item, string label)
    {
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
    public bool CanView => opened;
    public bool CanPickup => !opened && Settings?.AllowPickup == true;
    public bool CanDestroy => !ContainsKey && (opened || Settings?.AllowDestroy == true);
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
    public bool CanInteract => !opened && Settings?.AllowInteraction == true;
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
    private BackpackPanel contents;
    public void ShowContents(BackpackPanel template, BackpackPanel backpack, AdventurerView player)
    {
        if (!opened || !(Settings is ChestCatalog.Chest chest)) return;
        if (contents) contents.Open(null, player);
        else
        {
            contents = Instantiate(template, template.transform.parent, false);
            contents.InitializeChest(savedCapacity.x > 0 ? savedCapacity : chest.Capacity, savedLoot, savedCapacityCells ?? chest.CapacityCells, backpack, player);
        }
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
        type == GameDataConfig.ItemType.TreasureChest ? "宝箱（" + quality + "）" :
        type == GameDataConfig.ItemType.SpeedPotion ? "急速药水" : "急速生长草丛种子");
    public Vector3 Center => landingCenter ?? GetComponent<SpriteRenderer>().bounds.center;
    private void OnEnable()
    {
        if (!catalog) catalog = Resources.Load<ChestCatalog>("ChestCatalog");
        pickups.Add(this);
    }
    private void OnDisable() => pickups.Remove(this);
    private void Start()
    {
        var board = FindObjectOfType<DigAdventureGameBoard>();
        if (board && !landingCenter.HasValue) board.SortPickup(GetComponent<SpriteRenderer>());
    }
}
