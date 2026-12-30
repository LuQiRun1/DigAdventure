using System;
using System.Collections.Generic;
using UnityEngine;
using SceneElement = GameDataConfig.SceneElement;
using GeologyElement = GameDataConfig.GeologyElement;
using ItemQuality = GameDataConfig.ItemQuality;

public sealed class LevelData : ScriptableObject, ISerializationCallbackReceiver
{
    [SerializeField] private string backgroundKey = "";
    public string BackgroundKey => backgroundKey;
#if UNITY_EDITOR
    public void SetBackgroundKey(string key) => backgroundKey = key ?? "";
#endif
    [SerializeField, Min(GameDataConfig.MinLevelGridSize)] private int width = GameDataConfig.DefaultLevelWidth;
    [SerializeField, Min(GameDataConfig.MinLevelGridSize)] private int height = GameDataConfig.DefaultLevelHeight;
    // 按行存储被挖空的格子，每 32 格一个整数。旧关卡没有此字段，默认是完整矩形。
    [SerializeField, HideInInspector] private int[] missingCellBits = Array.Empty<int>();
    private int? cellCount;
    public int CellCount => cellCount ??= CountCells();
    [SerializeField] private List<ElementPlacement> sceneElements = new List<ElementPlacement>();
    [SerializeField] private List<ManualOccupancy> manualOccupancy = new List<ManualOccupancy>();
    private Dictionary<Vector2Int, int> manualOccupancyIndices;
    // x、y 为左侧或上侧格，z 为 0 时连接右格，为 1 时连接下格。
    [SerializeField] private List<Vector3Int> blockedEdges = new List<Vector3Int>();
    private HashSet<Vector3Int> edgeIndex;
    [SerializeField] private List<Vector3Int> sightEdges = new List<Vector3Int>();
    public bool EdgeBlocksSight(Vector3Int edge) => sightEdges.Contains(edge);
    public bool EdgeBlocksSight(Vector2Int a, Vector2Int b) => sightEdges.Contains(EdgeKey(a,b));
    public bool SetEdge(Vector2Int a, Vector2Int b, bool blocked, bool sight)
    {
        if (!ContainsCell(a) || !ContainsCell(b) || Math.Abs(a.x-b.x)+Math.Abs(a.y-b.y)!=1) return false;
        var key=EdgeKey(a,b);
        if (blockedEdges.Contains(key)==blocked && sightEdges.Contains(key)==(blocked && sight)) return false;
        blockedEdges.Remove(key); sightEdges.Remove(key);
        if(blocked) blockedEdges.Add(key);
        if(blocked && sight) sightEdges.Add(key);
        edgeIndex=null;
        return true;
    }
    public bool RemoveDecoration(int index)
    {
        if(index<0 || index>=sceneElements.Count || sceneElements[index].IsGeology) return false;
        sceneElements.RemoveAt(index);
        return true;
    }
    public IReadOnlyList<Vector3Int> BlockedEdges => blockedEdges;

    private static Vector3Int EdgeKey(Vector2Int a, Vector2Int b) =>
        new Vector3Int(Math.Min(a.x, b.x), Math.Min(a.y, b.y), a.x == b.x ? 1 : 0);

    public bool HasPassage(Vector2Int a, Vector2Int b)
    {
        if (!ContainsCell(a) || !ContainsCell(b)) return false;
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
    public Vector2Int Entrance => entrance;
    public Vector2Int Exit => exit == new Vector2Int(-1, -1) ? LastCell : exit;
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
        var candidates = new List<Vector2Int>();
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            var cell = new Vector2Int(x, y);
            if (ContainsCell(cell) && !blocked.Contains(cell))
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
        [SerializeField] private Vector2 positionOffset;
        [SerializeField] private int geologyQuarterTurns;
        public int GeologyQuarterTurns => geologyQuarterTurns;
        [SerializeField] internal bool autoSeam;
        public bool AutoSeam => autoSeam;
        public Vector2 Position => (Vector2)cell + positionOffset;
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
                Vector2 center = Position + Vector2.one * 0.5f;
                return new Rect(center - size * 0.5f, size);
            }
        }

        internal ElementPlacement(Vector2Int cell, int element, float scale, Vector2Int[] occupiedCells)
        {
            this.cell = cell;
            this.element = element;
            positionOffset = Vector2.zero;
            geologyQuarterTurns = 0;
            autoSeam = false;
            this.scale = scale;
            hasBakedOccupancy = occupiedCells != null;
            this.occupiedCells = occupiedCells;
        }

        internal ElementPlacement WithGeologyRotation(int turns)
        {
            var copy = this;
            copy.geologyQuarterTurns = turns;
            return copy;
        }

        internal ElementPlacement WithPosition(Vector2 position)
        {
            var copy = this;
            copy.cell = Vector2Int.FloorToInt(position + Vector2.one * 0.5f);
            copy.positionOffset = position - (Vector2)copy.cell;
            return copy;
        }
        internal ElementPlacement WithCell(Vector2Int newCell)
        {
            var moved = this;
            moved.cell = newCell;
            return moved;
        }
    }

    [SerializeField] private int seamMinimum = 0;
    [SerializeField] private int seamMaximum = 2;
    public int SeamMinimum => seamMinimum;
    public int SeamMaximum => seamMaximum;

    public void SetSeamRange(int minimum, int maximum)
    {
        seamMinimum = Mathf.Max(0, minimum);
        seamMaximum = Mathf.Max(seamMinimum, maximum);
        RebuildSeams();
    }

    private bool seamsPending;
    public void FlushSeams() { if (seamsPending) RebuildSeams(); }

    public void RebuildSeams()
    {
        seamsPending = false;
        sceneElements.RemoveAll(item => item.AutoSeam);
        var terrain = new Dictionary<Vector2Int, int>();
        foreach (var item in sceneElements)
        {
            if (!ContainsCell(item.Cell) || !item.IsGeology || GameDataConfig.IsDoor(item.ElementId)) continue;
            int type = (item.ElementId - (int)GeologyElement.GrassTile1) / 4;
            terrain[item.Cell] = type < 2 ? type : 5 - type;
        }
        foreach (var pair in terrain)
        for (int axis = 0; axis < 2; axis++)
        {
            var next = pair.Key + (axis == 0 ? Vector2Int.right : Vector2Int.up);
            if (!terrain.TryGetValue(next, out int otherType)) continue;
            int seed = unchecked(pair.Key.x * 73856093 ^ pair.Key.y * 19349663 ^ axis * 83492791 ^ pair.Value * 397 ^ otherType);
            var random = new System.Random(seed);
            int count = (int)(seamMinimum + random.NextDouble() * ((long)seamMaximum - seamMinimum + 1));
            for (int i = 0; i < count; i++)
            {
                int type = random.Next(2) == 0 ? pair.Value : otherType;
                int id = GameDataConfig.SeamStart + type * 4 + random.Next(4);
                float along = (i + 0.25f + (float)random.NextDouble() * 0.5f) / count - 0.5f;
                Vector2 position = (Vector2)pair.Key + (axis == 0 ? new Vector2(0.5f, along) : new Vector2(along, 0.5f));
                var decoration = new ElementPlacement(pair.Key, id, 0.3f, Array.Empty<Vector2Int>()).WithPosition(position);
                decoration.autoSeam = true;
                sceneElements.Add(decoration);
            }
        }
    }

    private int CountCells()
    {
        int count = width * height;
        foreach (int word in missingCellBits)
            for (uint bits = (uint)word; bits != 0; bits &= bits - 1)
                count--;
        return count;
    }

    public bool ContainsCell(Vector2Int cell)
    {
        if (cell.x < 0 || cell.x >= width || cell.y < 0 || cell.y >= height) return false;
        int index = cell.y * width + cell.x;
        return missingCellBits.Length == 0 || (missingCellBits[index / 32] & (1 << (index % 32))) == 0;
    }

    // 同一段笔画只清理一次被删除的格子。出入口始终需要两个不同的位置。
    public bool SetCellsPresent(IReadOnlyList<Vector2Int> cells, bool present)
    {
        int previousCount = CellCount;
        int count = previousCount;
        foreach (var cell in cells)
        {
            if (!present && count <= 2) break;
            if (cell.x < 0 || cell.x >= width || cell.y < 0 || cell.y >= height || ContainsCell(cell) == present)
                continue;

            if (missingCellBits.Length == 0) missingCellBits = new int[(width * height + 31) / 32];
            int index = cell.y * width + cell.x;
            missingCellBits[index / 32] ^= 1 << (index % 32);
            count += present ? 1 : -1;
        }
        if (count == previousCount) return false;
        cellCount = count;
        if (count == width * height) missingCellBits = Array.Empty<int>();
        if (!present) CleanGrid();
        return true;
    }

    public void FillGrid()
    {
        missingCellBits = Array.Empty<int>();
        cellCount = width * height;
    }

    public void KeepOnlyDoors()
    {
        var start = Entrance;
        var end = Exit;
        int size = width * height;
        missingCellBits = new int[(size + 31) / 32];
        for (int i = 0; i < size; i++)
            missingCellBits[i / 32] |= 1 << (i % 32);
        cellCount = 0;
        SetCellsPresent(new[] { start, end }, true);
        CleanGrid();
    }

    public bool ExpandGrid(Vector2Int direction) => ResizeGridEdge(direction, 1);
    public bool ShrinkGrid(Vector2Int direction) => ResizeGridEdge(direction, -1);

    private bool ResizeGridEdge(Vector2Int direction, int change)
    {
        if (Math.Abs(direction.x) + Math.Abs(direction.y) != 1) return false;
        var shift = new Vector2Int(direction.x < 0 ? change : 0, direction.y < 0 ? change : 0);
        return ResizeGrid(width + (direction.x != 0 ? change : 0), height + (direction.y != 0 ? change : 0), shift);
    }

    public bool ResizeGrid(int newWidth, int newHeight) => ResizeGrid(newWidth, newHeight, Vector2Int.zero);

    private bool ResizeGrid(int newWidth, int newHeight, Vector2Int shift)
    {
        if (newWidth < GameDataConfig.MinLevelGridSize || newWidth > GameDataConfig.MaxLevelGridSize ||
            newHeight < GameDataConfig.MinLevelGridSize || newHeight > GameDataConfig.MaxLevelGridSize ||
            (width == newWidth && height == newHeight))
            return false;

        // 宽高输入和四向增减使用相同的裁切规则。新增行列有效，原有的空洞跟随内容平移。
        int count = newWidth * newHeight;
        int[] mask = Array.Empty<int>();
        if (missingCellBits.Length > 0)
        {
            mask = new int[(count + 31) / 32];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var cell = new Vector2Int(x, y);
                if (ContainsCell(cell)) continue;
                cell += shift;
                if (cell.x < 0 || cell.x >= newWidth || cell.y < 0 || cell.y >= newHeight) continue;
                int index = cell.y * newWidth + cell.x;
                mask[index / 32] |= 1 << (index % 32);
                count--;
            }
        }
        if (count < 2) return false;

        if (shift != Vector2Int.zero)
        {
            for (int i = 0; i < sceneElements.Count; i++)
                sceneElements[i] = sceneElements[i].WithCell(sceneElements[i].Cell + shift);
            for (int i = 0; i < chestPlacements.Count; i++)
                chestPlacements[i] = chestPlacements[i].WithCell(chestPlacements[i].Cell + shift);
            for (int i = 0; i < manualOccupancy.Count; i++)
            {
                var mark = manualOccupancy[i];
                mark.cell += shift;
                manualOccupancy[i] = mark;
            }
            for (int i = 0; i < sightEdges.Count; i++) sightEdges[i] += new Vector3Int(shift.x, shift.y, 0);
            for (int i = 0; i < blockedEdges.Count; i++)
                blockedEdges[i] += new Vector3Int(shift.x, shift.y, 0);
        }
        entrance = Entrance + shift;
        exit = Exit + shift;
        width = newWidth;
        height = newHeight;
        missingCellBits = count == width * height ? Array.Empty<int>() : mask;
        cellCount = count;
        CleanGrid();
        return true;
    }

    private void CleanGrid()
    {
        sceneElements.RemoveAll(item => item.IsGeology && !ContainsCell(item.Cell));
        chestPlacements.RemoveAll(chest => !ContainsCell(chest.Cell));
        manualOccupancy.RemoveAll(mark => !ContainsCell(mark.cell));
        manualOccupancyIndices = null;
        blockedEdges.RemoveAll(edge =>
        {
            var from = new Vector2Int(edge.x, edge.y);
            return !ContainsCell(from) || !ContainsCell(from + (edge.z == 0 ? Vector2Int.right : Vector2Int.up));
        });
        sightEdges.RemoveAll(edge => !blockedEdges.Contains(edge));
        edgeIndex = null;
        RebuildSeams();

        var end = Exit;
        if (!ContainsCell(entrance)) entrance = NearestCell(entrance, end);
        if (!ContainsCell(end) || end == entrance) exit = NearestCell(end, entrance);
    }

    private Vector2Int NearestCell(Vector2Int origin, Vector2Int otherDoor)
    {
        origin = Vector2Int.Min(Vector2Int.Max(origin, Vector2Int.zero), LastCell);
        // 按曼哈顿距离由近到远搜索，避免每删一格都遍历整张地图。
        for (int distance = 0; distance < width + height; distance++)
        for (int dx = -distance; dx <= distance; dx++)
        {
            int dy = distance - Math.Abs(dx);
            var cell = new Vector2Int(origin.x + dx, origin.y - dy);
            if (cell != otherDoor && ContainsCell(cell)) return cell;
            cell.y += 2 * dy;
            if (cell != otherDoor && ContainsCell(cell)) return cell;
        }
        throw new InvalidOperationException("关卡至少需要两个有效格子。");
    }

    public bool SetSceneElement(Vector2Int cell, SceneElement element, float scale = 1f, Vector2Int[] occupiedCells = null)
    {
        if (!ContainsCell(cell))
            return false;

        if (element == SceneElement.None)
            return RemoveTopElement(cell);

        if (!GameDataConfig.IsSeam((int)element) && !Enum.IsDefined(typeof(SceneElement), element))
            return false;

        sceneElements.Add(new ElementPlacement(cell, (int)element, scale, occupiedCells));
        return true;
    }

    public bool SetGeologyElement(Vector2Int cell, GeologyElement geology, int quarterTurns = 0)
    {
        if (!ContainsCell(cell) || !GameDataConfig.IsGeology((int)geology))
            return false;

        int index = FindPlacement(cell, true);
        if (index >= 0 && sceneElements[index].Geology == geology && sceneElements[index].GeologyQuarterTurns == quarterTurns)
            return false;

        var placement = new ElementPlacement(cell, (int)geology, 1f, null).WithGeologyRotation(quarterTurns);
        if (index < 0)
            sceneElements.Add(placement);
        else
            sceneElements[index] = placement;

        seamsPending = true;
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

        sceneElements[placementIndex] = new ElementPlacement(existing.Cell, existing.ElementId, scale, occupiedCells).WithPosition(existing.Position);
        return true;
    }

    public bool MoveDecoration(int index, Vector2 position)
    {
        if (index < 0 || index >= sceneElements.Count || sceneElements[index].IsGeology) return false;
        var decoration = sceneElements[index].WithPosition(position);
        decoration.autoSeam = false;
        sceneElements[index] = decoration;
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

    public IEnumerable<Vector2Int> GetOccupiedCells(ElementPlacement placement)
    {
        yield break;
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
        return false;
    }

    public bool BlocksSmell(Vector2Int cell) =>
        !ContainsCell(cell);

    public bool BlocksHearing(Vector2Int cell) =>
        !ContainsCell(cell);

    public bool SetManualOccupancy(Vector2Int cell, bool blocked)
    {
        var type = blocked ? CellType.BlockMovement : CellType.Open;
        return SetCellType(cell, BlocksSight(cell) ? type | CellType.BlockSight : type);
    }

    public bool ClearCellType(Vector2Int cell)
    {
        if (!ContainsCell(cell)) return false;
        int removed = manualOccupancy.RemoveAll(mark => mark.cell == cell);
        if (removed == 0) return false;
        manualOccupancyIndices = null;
        return true;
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
        if (!ContainsCell(cell))
            return false;
        if (cell == Entrance || cell == Exit) return true;

        if (TryGetManualOccupancy(cell, out bool blocked))
            return !blocked;

        return true;
    }

    public bool CanMonsterEnter(Vector2Int cell, bool allowPassableElements)
    {
        return IsCellWalkable(cell);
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

        bool geology = sceneElements[index].IsGeology;
        sceneElements.RemoveAt(index);
        if (geology) seamsPending = true;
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
        width = Mathf.Clamp(width, GameDataConfig.MinLevelGridSize, GameDataConfig.MaxLevelGridSize);
        height = Mathf.Clamp(height, GameDataConfig.MinLevelGridSize, GameDataConfig.MaxLevelGridSize);
        if (width == 1 && height == 1) width = 2;
        cellCount = null;
        int size = width * height;
        if (missingCellBits == null || missingCellBits.Length != (size + 31) / 32)
            FillGrid();
        else
        {
            if (size % 32 != 0) missingCellBits[missingCellBits.Length - 1] &= (int)((1u << (size % 32)) - 1u);
            if (CellCount < 2) FillGrid();
        }
        CleanGrid();
    }

    void ISerializationCallbackReceiver.OnBeforeSerialize()
    {
    }

    void ISerializationCallbackReceiver.OnAfterDeserialize()
    {
        cellCount = null;
        edgeIndex = null;
        manualOccupancyIndices = null;
    }
}
