using System;
using System.Collections.Generic;
using UnityEngine;
using SceneElement = GameDataConfig.SceneElement;
using GeologyElement = GameDataConfig.GeologyElement;
using ItemQuality = GameDataConfig.ItemQuality;

public sealed class LevelData : ScriptableObject, ISerializationCallbackReceiver
{
    [SerializeField, Min(GameDataConfig.MinLevelGridSize)] private int width = GameDataConfig.DefaultLevelWidth;
    [SerializeField, Min(GameDataConfig.MinLevelGridSize)] private int height = GameDataConfig.DefaultLevelHeight;
    [SerializeField] private List<ElementPlacement> sceneElements = new List<ElementPlacement>();
    [SerializeField] private List<ManualOccupancy> manualOccupancy = new List<ManualOccupancy>();
    private Dictionary<Vector2Int, int> manualOccupancyIndices;
    // x、y 为左侧或上侧格，z 为 0 时连接右格，为 1 时连接下格。
    [SerializeField] private List<Vector3Int> blockedEdges = new List<Vector3Int>();
    private HashSet<Vector3Int> edgeIndex;
    public IReadOnlyList<Vector3Int> BlockedEdges => blockedEdges;

    private static Vector3Int EdgeKey(Vector2Int a, Vector2Int b) =>
        new Vector3Int(Math.Min(a.x, b.x), Math.Min(a.y, b.y), a.x == b.x ? 1 : 0);

    public bool HasPassage(Vector2Int a, Vector2Int b)
    {
        if (blockedEdges.Count == 0) return true;
        if (edgeIndex == null) edgeIndex = new HashSet<Vector3Int>(blockedEdges);
        return !edgeIndex.Contains(EdgeKey(a, b));
    }

    public void TogglePassage(Vector2Int a, Vector2Int b)
    {
        if (!ContainsCell(a) || !ContainsCell(b) || Math.Abs(a.x-b.x) + Math.Abs(a.y-b.y) != 1) return;
        var key = EdgeKey(a, b);
        if (!blockedEdges.Remove(key)) blockedEdges.Add(key);
        edgeIndex = null;
    }

    public int Width => width;
    [SerializeField, Min(0)] private int slimeCount = 1;
    [SerializeField, Min(0)] private int wolfCount = 1;
    [SerializeField] private int[] chestCounts = new int[(int)GameDataConfig.ItemQuality.Red + 1];
    [SerializeField] private List<ChestPlacement> chestPlacements = new List<ChestPlacement>();
    public IReadOnlyList<ChestPlacement> ChestPlacements => chestPlacements;
    [SerializeField] private bool keyOnGround;
    public bool KeyOnGround => keyOnGround;

    [Serializable]
    public struct ChestPlacement
    {
        [SerializeField] private Vector2Int cell;
        [SerializeField] private ItemQuality quality;
        [SerializeField] private int depth;

        [SerializeField] internal List<ChestCatalog.Loot> contents;
        [SerializeField] private Vector2Int capacity;
        public IReadOnlyList<ChestCatalog.Loot> Contents => contents;
        [SerializeField] private List<Vector2Int> capacityCells;
        public IReadOnlyList<Vector2Int> CapacityCells => capacityCells;
        public Vector2Int Capacity => capacity;
        internal ChestPlacement WithCell(Vector2Int newCell)
        {
            var copy = this;
            copy.cell = newCell;
            return copy;
        }

        public Vector2Int Cell => cell;
        public ItemQuality Quality => quality;
        public int Depth => Mathf.Max(1, depth);

        internal ChestPlacement(Vector2Int cell, ItemQuality quality, int depth, ChestCatalog catalog)
        {
            this.cell = cell;
            this.quality = quality;
            this.depth = depth;
            capacity = catalog.Get(quality).Capacity;
            capacityCells = catalog.Get(quality).CapacityCells;
#if UNITY_EDITOR
            contents = catalog.GenerateContents(catalog.Get(quality));
#else
            contents = new List<ChestCatalog.Loot>();
#endif
        }
    }

    public int GetChestCount(GameDataConfig.ItemQuality quality)
    {
        int index = (int)quality;
        return chestCounts != null && index >= 0 && index < chestCounts.Length
            ? Mathf.Max(0, chestCounts[index]) : 0;
    }
    public int SlimeCount => Mathf.Max(0, slimeCount);
    public int WolfCount => Mathf.Max(0, wolfCount);
    [SerializeField, Min(0)] private int boarCount;
    public int BoarCount => Mathf.Max(0, boarCount);
    public int Height => height;
    [SerializeField] private Vector2Int entrance;
    [SerializeField] private Vector2Int exit = new Vector2Int(-1, -1);
    [SerializeField] private GeologyElement entranceDoor = GeologyElement.DoorHorizontal;
    [SerializeField] private GeologyElement exitDoor = GeologyElement.DoorVertical;
    private Vector2Int LastCell => new Vector2Int(width - 1, height - 1);
    public Vector2Int Entrance => Vector2Int.Min(Vector2Int.Max(entrance, Vector2Int.zero), LastCell);
    public Vector2Int Exit
    {
        get
        {
            var candidate = ContainsCell(exit) ? exit : LastCell;
            return candidate != Entrance ? candidate : Entrance == Vector2Int.zero ? LastCell : Vector2Int.zero;
        }
    }
    public GeologyElement EntranceDoor => entranceDoor;
    public GeologyElement ExitDoor => exitDoor;
    [SerializeField] private float entranceScale = 1f;
    [SerializeField] private float exitScale = 1f;
    public float DoorScale(bool isExit)
    {
        float value = isExit ? exitScale : entranceScale;
        return value > 0f ? value : 1f;
    }
    public void SetDoorScale(bool isExit, float value)
    {
        if (isExit) exitScale = value;
        else entranceScale = value;
    }

    public bool PlaceDoor(bool isExit, Vector2Int cell, GeologyElement door)
    {
        if (!ContainsCell(cell) || !GameDataConfig.IsDoor((int)door) || cell == (isExit ? Entrance : Exit)) return false;
        var other = isExit ? Entrance : Exit;
        if (isExit) { entrance = other; exit = cell; exitDoor = door; }
        else { exit = other; entrance = cell; entranceDoor = door; }
        return true;
    }
    public IReadOnlyList<ElementPlacement> SceneElements => sceneElements;

    public static LevelData FromJson(string json, string levelName)
    {
        var data = CreateInstance<LevelData>();
        try
        {
            JsonUtility.FromJsonOverwrite(json, data);
            data.name = levelName;
            data.OnValidate();
            return data;
        }
        catch
        {
            DestroyImmediate(data);
            throw;
        }
    }

    // 关卡 JSON 已烘焙掉落。只过滤本局副本，重新勾选来源后原布局仍可用。
    internal void ApplyLootSources(ChestCatalog catalog)
    {
        foreach (var chest in chestPlacements)
            chest.contents?.RemoveAll(item => item.Resolve(catalog)?.FromChest != true);
        if (!catalog.GetItem(GameDataConfig.ItemType.Key).FromChest) keyOnGround = true;
    }

#if UNITY_EDITOR
    public bool GenerateMissingChestContents(ChestCatalog catalog)
    {
        bool changed = false;
        for (int i = 0; i < chestPlacements.Count; i++)
        {
            var placement = chestPlacements[i];
            var expected = catalog.Get(placement.Quality).CapacityCells;
            bool same = placement.CapacityCells != null && placement.CapacityCells.Count == expected.Count;
            for (int j = 0; same && j < expected.Count; j++) same = placement.CapacityCells[j] == expected[j];
            if (placement.Contents != null && same) continue;
            chestPlacements[i] = new ChestPlacement(placement.Cell, placement.Quality, placement.Depth, catalog);
            changed = true;
        }
        return EnsureSingleKey(catalog) || changed;
    }

    private bool EnsureSingleKey(ChestCatalog catalog)
    {
        int total = 0;
        foreach (var chest in chestPlacements)
            foreach (var item in chest.Contents)
                if (item.type == GameDataConfig.ItemType.Key) total += item.quantity;
        if (total == 1 && !keyOnGround || total == 0 && keyOnGround) return false;
        foreach (var chest in chestPlacements) chest.contents.RemoveAll(item => item.type == GameDataConfig.ItemType.Key);
        keyOnGround = true;
        var candidates = new List<int>();
        for (int i = 0; i < chestPlacements.Count; i++) candidates.Add(i);
        while (candidates.Count > 0)
        {
            int slot = UnityEngine.Random.Range(0, candidates.Count);
            var chest = chestPlacements[candidates[slot]];
            if (catalog.PlaceLevelKey(chest.contents, chest.CapacityCells))
            {
                keyOnGround = false;
                break;
            }
            candidates.RemoveAt(slot);
        }
        return true;
    }

    public bool TryGenerateChestPlacements(ChestCatalog catalog, out long requestedCount, out int availableCount)
    {
        requestedCount = 0;
        for (int quality = 0; quality <= (int)ItemQuality.Red; quality++)
            requestedCount += GetChestCount((ItemQuality)quality);

        var blocked = new HashSet<Vector2Int>(GetManuallyBlockedCells());
        var rules = SceneElementRules.Shared;
        foreach (var placement in sceneElements)
        {
            if (!CanOccupyCells(placement) ||
                (rules && (rules.Get(placement.Element) & SceneElementRules.Traits.Passable) != 0))
                continue;

            // 即使格子被手动标记为可通行，宝箱也避开不可穿过元素的完整占格。
            foreach (Vector2Int offset in placement.OccupiedCellsFromAnchor)
                blocked.Add(placement.Cell + offset);
        }

        var candidates = new List<Vector2Int>();
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            var cell = new Vector2Int(x, y);
            if (!blocked.Contains(cell))
                candidates.Add(cell);
        }

        availableCount = candidates.Count;
        if (requestedCount > availableCount)
            return false;

        var generated = new List<ChestPlacement>((int)requestedCount);
        for (int quality = 0; quality <= (int)ItemQuality.Red; quality++)
        {
            int count = GetChestCount((ItemQuality)quality);
            if (count == 0) continue;
            var tier = catalog.Get((ItemQuality)quality);
            for (int i = 0; i < count; i++)
            {
                int next = generated.Count;
                int chosen = UnityEngine.Random.Range(next, availableCount);
                generated.Add(new ChestPlacement(candidates[chosen], (ItemQuality)quality, tier.RollDepth(), catalog));
                candidates[chosen] = candidates[next];
            }
        }

        chestPlacements = generated;
        keyOnGround = false;
        EnsureSingleKey(catalog);
        return true;
    }
#endif

    [Serializable]
    private struct ManualOccupancy
    {
        public Vector2Int cell;
        public bool blocked;
        public bool blocksSight;

        public ManualOccupancy(Vector2Int cell, bool blocked)
        {
            this.cell = cell;
            this.blocked = blocked;
            blocksSight = false;
        }
    }

    [Serializable]
    public struct ElementPlacement
    {
        [SerializeField] private Vector2Int cell;
        // Keep the original serialized field name and IDs used by existing levels.
        [SerializeField] private int element;
        [SerializeField] private float scale;
        [SerializeField] private bool hasBakedOccupancy;
        [SerializeField] private Vector2Int[] occupiedCells;

        public Vector2Int Cell => cell;
        public int ElementId => element;
        public SceneElement Element => IsGeology ? SceneElement.None : (SceneElement)element;
        public GeologyElement Geology => IsGeology ? (GeologyElement)element : GeologyElement.None;
        public bool IsGeology => GameDataConfig.IsGeology(element);
        // Older levels have no saved scale and use the original size.
        public float Scale => scale > 0f ? scale : 1f;
        public bool HasBakedOccupancy => hasBakedOccupancy;
        public IReadOnlyList<Vector2Int> OccupiedCellsFromAnchor => occupiedCells ?? Array.Empty<Vector2Int>();
        public Rect BoundsInCells
        {
            get
            {
                Vector2 size = Vector2.one * (GameDataConfig.SceneElementDefaultSizeInCells * Scale);
                Vector2 center = (Vector2)cell + Vector2.one * 0.5f;
                return new Rect(center - size * 0.5f, size);
            }
        }

        internal ElementPlacement(Vector2Int cell, int element, float scale, Vector2Int[] occupiedCells)
        {
            this.cell = cell;
            this.element = element;
            this.scale = scale;
            hasBakedOccupancy = occupiedCells != null;
            this.occupiedCells = occupiedCells;
        }

        internal ElementPlacement WithCell(Vector2Int newCell)
        {
            var moved = this;
            moved.cell = newCell;
            return moved;
        }
    }

    public bool ExpandGrid(Vector2Int direction)
    {
        return ResizeGridEdge(direction, 1);
    }

    public bool ShrinkGrid(Vector2Int direction)
    {
        return ResizeGridEdge(direction, -1);
    }

    private bool ResizeGridEdge(Vector2Int direction, int change)
    {
        bool horizontal = direction.y == 0 && (direction.x == -1 || direction.x == 1);
        bool vertical = direction.x == 0 && (direction.y == -1 || direction.y == 1);
        int size = horizontal ? width : height;
        int newSize = size + change;
        if (newSize == 1 && (horizontal ? height : width) == 1) return false;
        if ((!horizontal && !vertical) || newSize < GameDataConfig.MinLevelGridSize ||
            newSize > GameDataConfig.MaxLevelGridSize)
            return false;

        // Rows increase downwards. The top and left edges are at index zero.
        int edge = direction.x < 0 || direction.y < 0 ? 0 : Mathf.Min(size, newSize);
        if (change < 0)
            sceneElements.RemoveAll(placement => (horizontal ? placement.Cell.x : placement.Cell.y) == edge);

        var shift = horizontal ? new Vector2Int(change, 0) : new Vector2Int(0, change);
        for (int i = blockedEdges.Count - 1; i >= 0; i--)
        {
            var key = blockedEdges[i];
            int start = horizontal ? key.x : key.y;
            int end = start + ((horizontal && key.z == 0 || vertical && key.z == 1) ? 1 : 0);
            if (change < 0 && start <= edge && edge <= end) blockedEdges.RemoveAt(i);
            else if (start >= edge) blockedEdges[i] = key + new Vector3Int(shift.x, shift.y, 0);
        }
        edgeIndex = null;
        for (int i = 0; i < sceneElements.Count; i++)
        {
            ElementPlacement placement = sceneElements[i];
            int coordinate = horizontal ? placement.Cell.x : placement.Cell.y;
            if (coordinate >= edge)
                sceneElements[i] = placement.WithCell(placement.Cell + shift);
        }

        if (change < 0)
            manualOccupancy.RemoveAll(mark => (horizontal ? mark.cell.x : mark.cell.y) == edge);
        for (int i = 0; i < manualOccupancy.Count; i++)
        {
            ManualOccupancy mark = manualOccupancy[i];
            int coordinate = horizontal ? mark.cell.x : mark.cell.y;
            if (coordinate >= edge)
            {
                mark.cell += shift;
                manualOccupancy[i] = mark;
            }
        }
        manualOccupancyIndices = null;

        if (change < 0)
            chestPlacements.RemoveAll(placement => (horizontal ? placement.Cell.x : placement.Cell.y) == edge);
        for (int i = 0; i < chestPlacements.Count; i++)
        {
            ChestPlacement placement = chestPlacements[i];
            int coordinate = horizontal ? placement.Cell.x : placement.Cell.y;
            if (coordinate >= edge)
                chestPlacements[i] = placement.WithCell(placement.Cell + shift);
        }

        var oldEntrance = Entrance;
        var oldExit = Exit;
        entrance = oldEntrance + ((horizontal ? oldEntrance.x : oldEntrance.y) >= edge ? shift : Vector2Int.zero);
        exit = oldExit + ((horizontal ? oldExit.x : oldExit.y) >= edge ? shift : Vector2Int.zero);
        width += shift.x;
        height += shift.y;
        return true;
    }

    public bool SetSceneElement(Vector2Int cell, SceneElement element, float scale = 1f, Vector2Int[] occupiedCells = null)
    {
        if (!ContainsCell(cell))
            return false;

        if (element == SceneElement.None)
            return RemoveTopElement(cell);

        if (occupiedCells == null || !Enum.IsDefined(typeof(SceneElement), element))
            return false;

        sceneElements.Add(new ElementPlacement(cell, (int)element, scale, occupiedCells));
        return true;
    }

    public bool SetGeologyElement(Vector2Int cell, GeologyElement geology)
    {
        if (!ContainsCell(cell) || !GameDataConfig.IsGeology((int)geology))
            return false;

        int index = FindPlacement(cell, true);
        if (index >= 0 && sceneElements[index].Geology == geology)
            return false;

        var placement = new ElementPlacement(cell, (int)geology, 1f, null);
        if (index < 0)
            sceneElements.Add(placement);
        else
            sceneElements[index] = placement;

        return true;
    }

    public bool SetSceneElementTransform(int placementIndex, float scale, Vector2Int[] occupiedCells)
    {
        if (placementIndex < 0 || placementIndex >= sceneElements.Count)
            return false;

        ElementPlacement existing = sceneElements[placementIndex];
        if (existing.Element == SceneElement.None || occupiedCells == null ||
            (existing.HasBakedOccupancy && existing.Scale.Equals(scale)))
            return false;

        sceneElements[placementIndex] = new ElementPlacement(existing.Cell, existing.ElementId, scale, occupiedCells);
        return true;
    }

    public bool MoveSceneElement(int placementIndex, Vector2Int cell)
    {
        if (!ContainsCell(cell) || placementIndex < 0 || placementIndex >= sceneElements.Count)
            return false;

        ElementPlacement placement = sceneElements[placementIndex];
        if (!CanOccupyCells(placement) || placement.Cell == cell)
            return false;

        sceneElements[placementIndex] = placement.WithCell(cell);
        return true;
    }

    public bool TryGetSceneElement(Vector2Int cell, out ElementPlacement placement)
    {
        int index = FindPlacement(cell, false);
        placement = index >= 0 ? sceneElements[index] : default;
        return index >= 0;
    }

    public bool ContainsCell(Vector2Int cell)
    {
        return cell.x >= 0 && cell.x < width && cell.y >= 0 && cell.y < height;
    }

    public IEnumerable<Vector2Int> GetOccupiedCells(ElementPlacement placement)
    {
        if (!CanOccupyCells(placement))
            yield break;

        foreach (var relativeCell in placement.OccupiedCellsFromAnchor)
        {
            Vector2Int cell = placement.Cell + relativeCell;
            if (ContainsCell(cell) && (!TryGetManualOccupancy(cell, out bool blocked) || blocked))
                yield return cell;
        }
    }

    [Flags]
    public enum CellType { Open = 0, BlockMovement = 1, BlockSight = 2, BlockBoth = 3 }

    public CellType GetCellType(Vector2Int cell)
    {
        var type = IsCellWalkable(cell) ? CellType.Open : CellType.BlockMovement;
        return BlocksSight(cell) ? type | CellType.BlockSight : type;
    }

    public bool BlocksSight(Vector2Int cell)
    {
        if (!ContainsCell(cell)) return true;
        if (GetManualOccupancyIndices().TryGetValue(cell, out int index)) return manualOccupancy[index].blocksSight;
        return HasElementTrait(cell, SceneElementRules.Traits.BlocksSight);
    }

    public bool BlocksSmell(Vector2Int cell) =>
        !ContainsCell(cell) || HasElementTrait(cell, SceneElementRules.Traits.BlocksSmell);

    public bool BlocksHearing(Vector2Int cell) =>
        !ContainsCell(cell) || HasElementTrait(cell, SceneElementRules.Traits.BlocksHearing);

    public bool SetManualOccupancy(Vector2Int cell, bool blocked)
    {
        var type = blocked ? CellType.BlockMovement : CellType.Open;
        return SetCellType(cell, BlocksSight(cell) ? type | CellType.BlockSight : type);
    }

    public bool SetCellType(Vector2Int cell, CellType type)
    {
        if (!ContainsCell(cell))
            return false;

        var indices = GetManualOccupancyIndices();
        var mark = new ManualOccupancy(cell, (type & CellType.BlockMovement) != 0)
            { blocksSight = (type & CellType.BlockSight) != 0 };
        if (indices.TryGetValue(cell, out int index))
        {
            if (manualOccupancy[index].blocked == mark.blocked && manualOccupancy[index].blocksSight == mark.blocksSight)
                return false;

            manualOccupancy[index] = mark;
        }
        else
        {
            indices.Add(cell, manualOccupancy.Count);
            manualOccupancy.Add(mark);
        }

        return true;
    }

    public IEnumerable<Vector2Int> GetManuallyBlockedCells()
    {
        foreach (var mark in manualOccupancy)
        {
            if (mark.blocked && ContainsCell(mark.cell))
                yield return mark.cell;
        }
    }

    public IEnumerable<Vector2Int> GetSightBlockingCells()
    {
        foreach (var mark in manualOccupancy)
            if (mark.blocksSight && ContainsCell(mark.cell))
                yield return mark.cell;
    }

    public bool IsCellWalkable(Vector2Int cell)
    {
        return IsCellWalkableIgnoring(cell, SceneElement.None);
    }

    public bool IsCellWalkableIgnoring(Vector2Int cell, SceneElement ignoredElement)
    {
        if (cell == Entrance || cell == Exit) return true;
        if (!ContainsCell(cell))
            return false;

        if (TryGetManualOccupancy(cell, out bool blocked))
            return !blocked;

        return !HasElementTrait(cell, SceneElementRules.Traits.Passable, false, ignoredElement);
    }

    public bool CanMonsterEnter(Vector2Int cell, bool allowPassableElements)
    {
        return IsCellWalkable(cell) && (allowPassableElements || !HasElementTrait(cell, SceneElementRules.Traits.Passable));
    }

    private bool HasElementTrait(Vector2Int cell, SceneElementRules.Traits trait, bool expected = true,
        SceneElement ignoredElement = SceneElement.None)
    {
        var rules = SceneElementRules.Shared;
        foreach (var placement in sceneElements)
        {
            if (!CanOccupyCells(placement) || placement.Element == ignoredElement)
                continue;

            var traits = rules ? rules.Get(placement.Element) : SceneElementRules.Traits.None;
            bool hasTrait = (traits & trait) != 0;
            if (hasTrait != expected) continue;
            Vector2Int relativeCell = cell - placement.Cell;
            var occupiedCells = placement.OccupiedCellsFromAnchor;
            for (int i = 0; i < occupiedCells.Count; i++)
            {
                if (occupiedCells[i] == relativeCell)
                    return true;
            }
        }

        return false;
    }

    private bool TryGetManualOccupancy(Vector2Int cell, out bool blocked)
    {
        if (manualOccupancy.Count > 0 && GetManualOccupancyIndices().TryGetValue(cell, out int index))
        {
            blocked = manualOccupancy[index].blocked;
            return true;
        }

        blocked = false;
        return false;
    }

    private Dictionary<Vector2Int, int> GetManualOccupancyIndices()
    {
        if (manualOccupancyIndices == null)
        {
            manualOccupancyIndices = new Dictionary<Vector2Int, int>(manualOccupancy.Count);
            for (int i = 0; i < manualOccupancy.Count; i++)
                manualOccupancyIndices[manualOccupancy[i].cell] = i;
        }

        return manualOccupancyIndices;
    }

    private bool CanOccupyCells(ElementPlacement placement)
    {
        return placement.Element != SceneElement.None && ContainsCell(placement.Cell);
    }

    private bool RemoveTopElement(Vector2Int cell)
    {
        int index = FindPlacement(cell, false);
        if (index < 0)
            index = FindPlacement(cell, true);
        if (index < 0)
            return false;

        sceneElements.RemoveAt(index);
        return true;
    }

    private int FindPlacement(Vector2Int cell, bool geology)
    {
        for (int i = sceneElements.Count - 1; i >= 0; i--)
        {
            if (sceneElements[i].Cell == cell && sceneElements[i].IsGeology == geology)
                return i;
        }

        return -1;
    }

    private void OnValidate()
    {
        manualOccupancyIndices = null;
        width = Mathf.Clamp(width, GameDataConfig.MinLevelGridSize, GameDataConfig.MaxLevelGridSize);
        height = Mathf.Clamp(height, GameDataConfig.MinLevelGridSize, GameDataConfig.MaxLevelGridSize);
        if (width == 1 && height == 1) width = 2;
        blockedEdges.RemoveAll(e => e.x < 0 || e.y < 0 || e.x + (e.z == 0 ? 1 : 0) >= width ||
            e.y + (e.z == 1 ? 1 : 0) >= height);
        edgeIndex = null;
    }

    void ISerializationCallbackReceiver.OnBeforeSerialize()
    {
    }

    void ISerializationCallbackReceiver.OnAfterDeserialize()
    {
        edgeIndex = null;
        manualOccupancyIndices = null;
    }
}
