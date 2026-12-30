using System.Collections.Generic;
using UnityEngine;

// 在角色 Update 移动后、世界提示的 LateUpdate 换算屏幕坐标前更新镜头。
[DefaultExecutionOrder(-50)]
public class DigAdventureGameBoard : MonoBehaviour
{
    private const int MinSpawnDistance = 5;
    // 每行从后向前依次为物品、怪物、冒险者、场景元素；所有行都在 UI 下方。
    private const int RowStride = 4;
    private const int GeologySortingOrder = -RowStride * GameDataConfig.MaxLevelGridSize - 4;
    private const int DigSortingOrder = GeologySortingOrder + 3;
    private const int ScanMaskSortingOrder = DigSortingOrder + 1;
    [SerializeField, Tooltip("按挖掘深度 1～5 格依次排列，超过 5 格沿用最后一张。")]
    private Sprite[] digSprites;
    private readonly Dictionary<Vector2Int, SpriteRenderer> digMarks = new Dictionary<Vector2Int, SpriteRenderer>();
    [SerializeField, Range(0f, 1f)] private float occludedSceneryAlpha = 0.4f;
    private readonly List<SpriteRenderer> actors = new List<SpriteRenderer>();
    private readonly List<SpriteRenderer> scenery = new List<SpriteRenderer>();
    private readonly List<(Bounds bounds, int order)> activeActors = new List<(Bounds, int)>();
    private static readonly Vector2Int[] NeighborOffsets =
        { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };

    private LevelData level;
    internal LevelData Level => level;
    internal SurvivalChallengeConfig SurvivalConfig { get; private set; }
    internal bool IsSurvival => SurvivalConfig != null;
    private SpriteRenderer exitRenderer;
    [SerializeField, Range(0f, 1f), Tooltip("地图中心的水平屏幕比例，从左向右。")]
    private float screenX = 0.5f;
    [SerializeField, Range(0f, 1f), Tooltip("地图中心的垂直屏幕比例，从下向上。")]
    private float screenY = 0.5f;
    [SerializeField, Min(1), Tooltip("大地图竖屏横向可见的格子数。数值越大，同屏显示越多，格子越小。")]
    private int visibleColumns = 11;
    [Header("镜头跟随")]
    [SerializeField, InspectorName("自由活动区（格）"), Tooltip("活动区的完整宽度和高度。角色在区域内移动时不推动镜头，超过边缘后才跟随。最大限制在实际可见游戏区域内。")]
    private Vector2 cameraDeadZoneCells = new Vector2(5f, 5f);
    [SerializeField, InspectorName("跟随缓动时间（秒）"), Min(0f), Tooltip("镜头接近目标位置的缓动时间，0 表示立即跟随。")]
    private float cameraSmoothTime = 0.2f;
    [Header("战斗背景")]
    [SerializeField, Tooltip("固定在地图中心、绘制于地表下方的战斗背景。")]
    private Sprite fightBackground;
    [SerializeField, Range(0.01f, 1f), Tooltip("整张地图占背景宽度的比例。0.6 表示左右各留 20%。")]
    private float mapWidthRatio = 0.6f;
    [SerializeField, Range(0.01f, 1f), Tooltip("整张地图占背景高度的比例。背景至少覆盖镜头可见范围。")]
    private float mapHeightRatio = 0.6f;
    private Sprite levelBackground;
    private Transform backgroundTransform;
    private Vector2 backgroundSize;
    private Rect backgroundGridRect;
    private bool hasBackgroundLayout;
    private Camera levelCamera;
    private Vector3 originalCameraPosition;
    private float originalCameraSize;
    private float originalCameraAspect;
    private Vector3 cameraTarget;
    private Vector3 cameraVelocity;
    private bool cameraFollowInitialized;
    [SerializeField, Tooltip("以关卡元素编号为索引，编辑器和游戏共用。")] private Sprite[] elementSprites;
    public IReadOnlyList<Sprite> ElementSprites => elementSprites;
    [SerializeField] private Transform geologyRoot;
    [SerializeField] private GameObject geologyTilePrefab;
    [SerializeField] private Transform sceneryRoot;
    [SerializeField] private Transform monsterRoot;
    [SerializeField] private SlimeView slimePrefab;
    [SerializeField] private WolfView wolfPrefab;
    [SerializeField] private BoarView boarPrefab;
    [SerializeField] private AdventurerView adventurerPrefab;
    [SerializeField, Tooltip("按白、绿、蓝、紫、红品质排列")] private GameObject[] chestPrefabs;
    public AdventurerView Adventurer { get; private set; }
    internal PanelManager Panels { get; set; }
    public bool IsExitCell(Vector2Int cell) => level && cell == level.Exit;
    private readonly Dictionary<Vector2Int, (SpriteRenderer tile, GameObject mask)> geologyTiles =
        new Dictionary<Vector2Int, (SpriteRenderer, GameObject)>();
    private readonly List<GameObject> activeScanMasks = new List<GameObject>();
    private Vector2 gridCenter;
    // 关卡行号由上向下递增，与世界 Y 方向相反。
    private int RowOrder(int row) => 990 - (level.Height - 1 - row) * RowStride;

    private void RegisterScenery(SpriteRenderer renderer, Vector2Int cell)
    {
        renderer.sortingOrder = RowOrder(cell.y) + 3;
        scenery.Add(renderer);
    }

    private void LateUpdate()
    {
        UpdateCamera();
        activeActors.Clear();
        foreach (var actor in actors)
        {
            if (!actor || !actor.enabled || !actor.gameObject.activeInHierarchy) continue;
            var local = monsterRoot.InverseTransformPoint(actor.transform.position);
            int row = Mathf.RoundToInt(gridCenter.y - local.y);
            actor.sortingOrder = RowOrder(row) + (Adventurer && actor.transform == Adventurer.transform ? 2 : 1);
            activeActors.Add((actor.bounds, actor.sortingOrder));
        }

        foreach (var element in scenery)
        {
            if (!element) continue;
            var bounds = element.bounds;
            bool covered = false;
            foreach (var (other, order) in activeActors)
            {
                if (order >= element.sortingOrder) continue;
                float width = Mathf.Min(bounds.max.x, other.max.x) - Mathf.Max(bounds.min.x, other.min.x);
                float height = Mathf.Min(bounds.max.y, other.max.y) - Mathf.Max(bounds.min.y, other.min.y);
                if (width <= 0f || height <= 0f || width * height <= other.size.x * other.size.y * 0.5f)
                    continue;
                covered = true;
                break;
            }
            var color = element.color;
            float alpha = covered ? occludedSceneryAlpha : 1f;
            if (color.a == alpha) continue;
            color.a = alpha;
            element.color = color;
        }
    }
    internal bool TryStartLevel(TextAsset json, SurvivalChallengeConfig survival = null)
    {
        if (!json || level) return false;
        SurvivalConfig = survival;
        level = LevelData.FromJson(json.text, json.name);
        var camera = Camera.main;
        if (camera == null || level == null)
        {
            Debug.LogWarning("生成地图需要主摄像机和关卡数据。", this);
            return false;
        }

        hasBackgroundLayout = false;
        levelBackground = fightBackground;
        if (!string.IsNullOrEmpty(level.BackgroundKey))
        {
            var layouts = Resources.Load<BackgroundLayoutCatalog>("BackgroundLayoutCatalog");
            var entry = layouts ? layouts.FindByKey(level.BackgroundKey) : null;
            if (entry == null || !entry.sprite || !layouts.TryFit(entry.sprite, level.Width, level.Height, out backgroundGridRect))
            {
                Debug.LogError("关卡背景轮廓无效，无法在背景中放置网格。", this);
                return false;
            }
            levelBackground = entry.sprite;
            hasBackgroundLayout = true;
        }
        if (!FitGrid(camera)) return false;
        CreateFightBackground();
        if (level.BoarCount > 0 && !boarPrefab)
        {
            Debug.LogError("关卡配置了野猪，请在 GameBoard 上绑定 Boar 预制体。", this);
            return false;
        }
        if (!geologyRoot || !sceneryRoot || !monsterRoot || !slimePrefab || !wolfPrefab || !adventurerPrefab ||
            !geologyTilePrefab)
        {
            Debug.LogError("请绑定 BoardRoot 下的三个容器、Tile、Slime、Wolf 和 Adventurer 预制体。", this);
            return false;
        }
        var tileNode = geologyTilePrefab.transform.Find("tile");
        var maskNode = geologyTilePrefab.transform.Find("mesk");
        if (!tileNode || !tileNode.GetComponent<SpriteRenderer>() ||
            !maskNode || !maskNode.GetComponent<SpriteRenderer>())
        {
            Debug.LogError("Tile 预制体的 tile 和 mesk 子节点都需要 SpriteRenderer。", this);
            return false;
        }

        gridCenter = new Vector2(level.Width - 1, level.Height - 1) * 0.5f;
        for (int i = 0; i < level.SceneElements.Count; i++)
        {
            var element = level.SceneElements[i];
            if (element.IsGeology && !level.ContainsCell(element.Cell)) continue;
            int index = element.ElementId;
            Sprite sprite = GameDataConfig.IsSeam(index)
                ? (seamDetails != null && index - GameDataConfig.SeamStart < seamDetails.Length ? seamDetails[index - GameDataConfig.SeamStart] : null)
                : (elementSprites != null && index >= 0 && index < elementSprites.Length ? elementSprites[index] : null);
            if (!sprite) continue;
            if (element.IsGeology)
            {
                var geologyTile = GetOrCreateGeologyTile(element.Cell).tile;
                FitGridSprite(geologyTile, sprite);
                geologyTile.transform.localRotation = Quaternion.identity;
                continue;
            }

            float size = element.BoundsInCells.width;
            float scale = size / Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
            var tile = new GameObject(GameDataConfig.GetElementName(index));
            tile.transform.SetParent(sceneryRoot, false);
            tile.transform.localScale = Vector3.one * scale;
            tile.transform.localPosition = new Vector3(element.Position.x - gridCenter.x, gridCenter.y - element.Position.y)
                - sprite.bounds.center * scale;
            var renderer = tile.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            RegisterScenery(renderer, element.Cell);
        }
        BuildForest();
        DrawDoor(level.Entrance, level.EntranceDoor, "入口");
        DrawDoor(level.Exit, level.ExitDoor, "出口");
        SpawnCharacters(gridCenter);
        UpdateCamera();
        var catalog = Resources.Load<ChestCatalog>("ChestCatalog");
        if (catalog && !IsSurvival)
        {
            level.ApplyLootSources(catalog);
            if (level.KeyOnGround) DropItem(catalog.GetItem(GameDataConfig.ItemType.Key), "钥匙", level.Entrance);
        }
        return Adventurer && Adventurer.isActiveAndEnabled;
    }

    private void DrawDoor(Vector2Int cell, GameDataConfig.GeologyElement door, string label)
    {
        var obj = new GameObject(label);
        obj.transform.SetParent(sceneryRoot, false);
        obj.transform.localPosition = new Vector3(cell.x - gridCenter.x, gridCenter.y - cell.y);
        var sprite = elementSprites[(int)door];
        var renderer = obj.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        float scale = level.DoorScale(cell == level.Exit) / Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
        obj.transform.localScale = Vector3.one * scale;
        obj.transform.localPosition -= sprite.bounds.center * scale;
        RegisterScenery(renderer, cell);
        if (label == "出口" && IsSurvival)
        {
            exitRenderer = renderer;
            exitRenderer.color = new Color(0.45f, 0.45f, 0.45f, 1f);
        }
    }

    internal void OpenSurvivalExit()
    {
        if (exitRenderer) exitRenderer.color = Color.white;
    }

    private (SpriteRenderer tile, GameObject mask) GetOrCreateGeologyTile(Vector2Int cell)
    {
        if (geologyTiles.TryGetValue(cell, out var existing))
            return existing;

        var root = Instantiate(geologyTilePrefab, geologyRoot, false).transform;
        root.localPosition = new Vector3(cell.x - gridCenter.x, gridCenter.y - cell.y);
        var tile = root.Find("tile").GetComponent<SpriteRenderer>();
        var mask = root.Find("mesk").GetComponent<SpriteRenderer>();
        tile.sprite = null;
        tile.sortingOrder = GeologySortingOrder;
        mask.sortingOrder = ScanMaskSortingOrder;
        if (mask.sprite) FitGridSprite(mask, mask.sprite);
        mask.gameObject.SetActive(false);

        var created = (tile, mask.gameObject);
        geologyTiles.Add(cell, created);
        return created;
    }

    private static void FitGridSprite(SpriteRenderer renderer, Sprite sprite)
    {
        renderer.sprite = sprite;
        if (renderer.drawMode != SpriteDrawMode.Simple)
        {
            renderer.size = Vector2.one;
            renderer.transform.localScale = Vector3.one;
            renderer.transform.localPosition = Vector3.zero;
            return;
        }

        float scale = 1f / Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
        renderer.transform.localScale = Vector3.one * scale;
        renderer.transform.localPosition = -sprite.bounds.center * scale;
    }

    public void ShowScanArea(Vector2Int origin, int radius)
    {
        ClearScanArea();
        if (!level || !level.ContainsCell(origin)) return;
        radius = Mathf.Clamp(radius, 0, level.Width + level.Height);
        int firstRow = Mathf.Max(0, origin.y - radius);
        int lastRow = Mathf.Min(level.Height - 1, origin.y + radius);
        for (int y = firstRow; y <= lastRow; y++)
        {
            int horizontalReach = radius - Mathf.Abs(y - origin.y);
            int firstColumn = Mathf.Max(0, origin.x - horizontalReach);
            int lastColumn = Mathf.Min(level.Width - 1, origin.x + horizontalReach);
            for (int x = firstColumn; x <= lastColumn; x++)
            {
                // 有效但未铺地质的格子也显示遮罩，裁掉的格子不创建 Tile。
                var cell = new Vector2Int(x, y);
                if (!level.ContainsCell(cell)) continue;
                var mask = GetOrCreateGeologyTile(cell).mask;
                mask.SetActive(true);
                activeScanMasks.Add(mask);
            }
        }
    }

    public void ClearScanArea()
    {
        foreach (var mask in activeScanMasks)
            if (mask) mask.SetActive(false);
        activeScanMasks.Clear();
    }

    // 仅释放本局生成的内容，保留场景中的 GameBoard 和三个预设容器。
    internal void EndLevel()
    {
        gameObject.SetActive(false);
        StopAllCoroutines();
        ClearChildren(monsterRoot);
        ClearChildren(sceneryRoot);
        ClearChildren(geologyRoot);
        if (corners) Destroy(corners.gameObject);
        if (backgroundTransform) Destroy(backgroundTransform.gameObject);
        corners = null;
        backgroundTransform = null;
        levelBackground = null;
        backgroundSize = Vector2.zero;
        hasBackgroundLayout = false;
        SurvivalConfig = null;
        exitRenderer = null;
        levelCamera = null;
        Adventurer = null;
        Panels = null;
        actors.Clear();
        scenery.Clear();
        activeActors.Clear();
        digMarks.Clear();
        geologyTiles.Clear();
        activeScanMasks.Clear();
        detailsByCell.Clear();
        if (level) Destroy(level);
        level = null;
    }

    private static void ClearChildren(Transform root)
    {
        if (!root) return;
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            var child = root.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }
    }

    private void OnDestroy()
    {
        if (level) Destroy(level);
    }

    #region 森林装饰
    [SerializeField, Tooltip("森林摆件，按图集从左上到右下排列。")]
    private Sprite[] forestProps;
    [SerializeField, Tooltip("格内花草、石块和水晶，每行四种。")]
    private Sprite[] cellDetails;
    [SerializeField, Tooltip("草地、浅土、深土和石路的接缝，每行四种。")]
    private Sprite[] seamDetails;
    public IReadOnlyList<Sprite> SeamDetails => seamDetails;
    [SerializeField, Tooltip("屏幕左上、右上、左下、右下的前景。")]
    private Sprite[] cornerSprites;
    [SerializeField, Range(0.01f, 1f), Tooltip("同一排左右前景切片合计占屏幕宽度的比例，含透明边。0.5 表示每侧各占 25%。")]
    private float cornerWidthRatio = 0.5f;
    private readonly Dictionary<Vector2Int, GameObject> detailsByCell = new Dictionary<Vector2Int, GameObject>();
    private Transform corners;

    private static SpriteRenderer AddDecoration(Transform parent, Sprite sprite, Vector2 point, float size, int order)
    {
        var renderer = new GameObject(sprite.name).AddComponent<SpriteRenderer>();
        renderer.transform.SetParent(parent, false);
        renderer.sprite = sprite;
        renderer.sortingOrder = order;
        renderer.transform.localPosition = point;
        renderer.transform.localScale = Vector3.one * (size / sprite.bounds.size.x);
        return renderer;
    }

    private void BuildForest()
    {
        // 使用关卡名固定布局，不消耗怪物和掉落使用的随机序列。
        int seed = 17;
        foreach (char c in level.name) seed = unchecked(seed * 31 + c);
        var random = new System.Random(seed);
        bool irregular = level.CellCount != level.Width * level.Height;
        var occupied = new HashSet<Vector2Int> { level.Entrance, level.Exit };
        foreach (var item in level.SceneElements)
        {
            if (item.IsGeology || !level.ContainsCell(item.Cell)) continue;
            occupied.Add(item.Cell);
            foreach (var offset in item.OccupiedCellsFromAnchor) occupied.Add(item.Cell + offset);
        }

        foreach (var item in level.SceneElements)
        {
            var cell = item.Cell;
            if (!item.IsGeology || GameDataConfig.IsDoor(item.ElementId) || occupied.Contains(cell) ||
                !geologyTiles.TryGetValue(cell, out var geology)) continue;
            int terrain = (item.ElementId - (int)GameDataConfig.GeologyElement.GrassTile1) / 4;
            int row = terrain < 2 ? terrain : 5 - terrain;
            var root = geology.tile.transform.parent;
            // 石路只保留接缝，主通道的摆件由关卡作者控制。
            if (row == 3 || cellDetails?.Length != 16 || random.Next(100) >= (row == 0 ? 13 : 6)) continue;
            int index = row == 0 ? random.Next(8) : row == 1 ? random.Next(4, 11) : random.Next(8, 16);
            var detail = AddDecoration(root, cellDetails[index], Vector2.down * 0.08f, 0.72f, GeologySortingOrder + 2);
            detailsByCell.Add(cell, detail.gameObject);
        }

        if (cornerSprites?.Length != 4) return;
        corners = new GameObject("四角前景").transform;
        corners.SetParent(transform, false);
        // 场景元素最高为 993，前景位于其上，同时低于 GameUI 的 1000。
        foreach (var sprite in cornerSprites)
            AddDecoration(corners, sprite, Vector2.zero, 1f, 999);
    }

    private void FitCorners(Vector3 cameraPosition, float halfWidth, float halfHeight)
    {
        if (!corners) return;
        var center = transform.InverseTransformPoint(cameraPosition);
        corners.localPosition = new Vector3(center.x, center.y);
        // 两侧平分总宽度，单张切片宽度 = 屏幕半宽 × 合计占比。
        float size = halfWidth * Mathf.Clamp(cornerWidthRatio, 0.01f, 1f);
        corners.localScale = Vector3.one * (size / transform.lossyScale.x);
        for (int i = 0; i < 4; i++)
            corners.GetChild(i).localPosition = new Vector3(
                (i % 2 == 0 ? -1 : 1) * (halfWidth / size - 0.5f),
                (i < 2 ? 1 : -1) * (halfHeight / size - 0.5f));
    }

    private void ClearCellDetail(Vector2Int cell)
    {
        if (!detailsByCell.TryGetValue(cell, out var detail)) return;
        detailsByCell.Remove(cell);
        Destroy(detail);
    }
    #endregion

    #region 战斗场景背景
    private void CreateFightBackground()
    {
        if (!levelBackground) return;
        var renderer = new GameObject("FightBackground").AddComponent<SpriteRenderer>();
        backgroundTransform = renderer.transform;
        backgroundTransform.SetParent(transform, false);
        renderer.sprite = levelBackground;
        renderer.sortingOrder = GeologySortingOrder - 3;
    }

    private void FitFightBackground(float viewWidth, float minimumHeight)
    {
        if (!backgroundTransform) return;
        if (hasBackgroundLayout)
        {
            // 轮廓和网格使用同一坐标变换，镜头变化不会改变它们的相对位置。
            float w = level.Width / backgroundGridRect.width;
            float h = level.Height / backgroundGridRect.height;
            var imageBounds = levelBackground.bounds;
            var imageScale = new Vector3(w / imageBounds.size.x, h / imageBounds.size.y, 1f);
            backgroundTransform.localScale = imageScale;
            backgroundTransform.localPosition = new Vector3(
                (0.5f - backgroundGridRect.center.x) * w,
                (backgroundGridRect.center.y - 0.5f) * h, 0f) - Vector3.Scale(imageBounds.center, imageScale);
            return;
        }
        // 按完整地图的格数反推背景尺寸，镜头范围只用于防止露底。
        float width = Mathf.Max(viewWidth, level.Width / Mathf.Clamp(mapWidthRatio, 0.01f, 1f));
        float height = Mathf.Max(minimumHeight, level.Height / Mathf.Clamp(mapHeightRatio, 0.01f, 1f));
        var size = new Vector2(width, height);
        if (backgroundSize == size) return;
        backgroundSize = size;
        var bounds = levelBackground.bounds;
        var scale = new Vector3(width / bounds.size.x, height / bounds.size.y, 1f);
        backgroundTransform.localScale = scale;
        backgroundTransform.localPosition = -Vector3.Scale(bounds.center, scale);
    }
    #endregion

    #region 地图适配与镜头跟随
    private bool FitGrid(Camera camera)
    {
        var plane = new Plane(Vector3.forward, transform.position);
        Ray bottomLeft = camera.ViewportPointToRay(Vector3.zero);
        Ray topRight = camera.ViewportPointToRay(Vector3.one);
        if (!plane.Raycast(bottomLeft, out float near) || !plane.Raycast(topRight, out float far))
        {
            Debug.LogWarning("摄像机没有朝向地图平面。", this);
            return false;
        }
        Vector3 min = bottomLeft.GetPoint(near);
        Vector3 max = topRight.GetPoint(far);
        float width = max.x - min.x;
        float height = max.y - min.y;
        // 在目标中心两侧各留出半张地图；端点比例则贴边显示一个完整网格。
        float cellSize = Mathf.Min(width / level.Width, height / level.Height);
        if (!hasBackgroundLayout && screenX > 0f && screenX < 1f)
            cellSize = Mathf.Min(cellSize, 2f * width * Mathf.Min(screenX, 1f - screenX) / level.Width);
        if (!hasBackgroundLayout && screenY > 0f && screenY < 1f)
            cellSize = Mathf.Min(cellSize, 2f * height * Mathf.Min(screenY, 1f - screenY) / level.Height);
        if (camera.orthographic)
        {
            levelCamera = camera;
            originalCameraPosition = camera.transform.position;
            originalCameraSize = camera.orthographicSize;
            originalCameraAspect = camera.aspect;
            cameraFollowInitialized = false;
            cameraVelocity = Vector3.zero;
            cellSize = Mathf.Max(cellSize, Mathf.Min(width, height) / Mathf.Max(1, visibleColumns));
        }
        float halfWidth = Mathf.Min(width, level.Width * cellSize) * 0.5f;
        float halfHeight = Mathf.Min(height, level.Height * cellSize) * 0.5f;
        transform.position = hasBackgroundLayout ? new Vector3((min.x + max.x) * 0.5f,
            (min.y + max.y) * 0.5f, transform.position.z) : new Vector3(
            Mathf.Clamp(Mathf.Lerp(min.x, max.x, screenX), min.x + halfWidth, max.x - halfWidth),
            Mathf.Clamp(Mathf.Lerp(min.y, max.y, screenY), min.y + halfHeight, max.y - halfHeight),
            transform.position.z);
        transform.localScale = Vector3.one * cellSize;
        return true;
    }

    private void UpdateCamera()
    {
        if (!levelCamera || !Adventurer) return;
        float aspect = levelCamera.aspect;
        if (aspect <= 0f) return;
        // 角色和怪物已经记录了世界格距，窗口变化时只改变镜头。
        float halfHeight = originalCameraSize * Mathf.Min(originalCameraAspect, 1f) / Mathf.Min(aspect, 1f);
        if (!Mathf.Approximately(levelCamera.orthographicSize, halfHeight))
            levelCamera.orthographicSize = halfHeight;
        float halfWidth = halfHeight * aspect;
        float cell = monsterRoot.lossyScale.x;
        Vector3 center = monsterRoot.position;
        Vector3 player = Adventurer.transform.position;
        Vector2 limits = Panels != null ? Panels.Hub.PlayAreaY : new Vector2(0f, 1f);
        float playHeight = 2f * halfHeight * Mathf.Max(0f, limits.y - limits.x);
        // 自由活动区位于上下控件之间，至少在边缘留出半格角色空间。
        float offsetY = halfHeight * (limits.x + limits.y - 1f);
        float deadX = Mathf.Min(Mathf.Max(0f, cameraDeadZoneCells.x) * cell * 0.5f,
            Mathf.Max(0f, halfWidth - cell * 0.5f));
        float deadY = Mathf.Min(Mathf.Max(0f, cameraDeadZoneCells.y) * cell * 0.5f,
            Mathf.Max(0f, (playHeight - cell) * 0.5f));
        Vector3 position = originalCameraPosition;
        float verticalTravel = Mathf.Abs(position.y - center.y);
        float rangeX = level.Width * cell * 0.5f - halfWidth;
        float rangeY = level.Height * cell * 0.5f - halfHeight;
        float minY = position.y, maxY = position.y;
        // 大地图在边缘多露出一格森林，给前景枝叶和出入口留出空间。
        if (rangeX > 0.0001f)
        {
            rangeX += cell;
            float targetX = cameraFollowInitialized
                ? Mathf.Clamp(cameraTarget.x, player.x - deadX, player.x + deadX) : player.x;
            position.x = Mathf.Clamp(targetX, center.x - rangeX, center.x + rangeX);
        }
        if (rangeX > 0.0001f || rangeY > 0.0001f || level.Height > visibleColumns)
        {
            // 长屏有时能显示整张地图，但上下两排控件仍会挡住边缘格。
            float bottom = center.y - rangeY - 2f * halfHeight * limits.x;
            float top = center.y + rangeY + 2f * halfHeight * (1f - limits.y);
            minY = Mathf.Min(bottom, top);
            maxY = Mathf.Max(bottom, top);
            float targetY = cameraFollowInitialized
                ? Mathf.Clamp(cameraTarget.y, player.y - offsetY - deadY, player.y - offsetY + deadY)
                : player.y - offsetY;
            position.y = top > bottom
                ? Mathf.Clamp(targetY, bottom, top)
                : Mathf.Clamp(position.y, top, bottom);
            verticalTravel = top > bottom ? Mathf.Max(top - center.y, center.y - bottom) : Mathf.Abs(position.y - center.y);
        }
        float horizontalTravel = rangeX > 0.0001f ? rangeX : Mathf.Abs(position.x - center.x);
        FitFightBackground(2f * (halfWidth + horizontalTravel) / cell,
            2f * (halfHeight + verticalTravel) / cell);
        cameraTarget = position;
        if (!cameraFollowInitialized || cameraSmoothTime <= 0f)
        {
            cameraFollowInitialized = true;
            cameraVelocity = Vector3.zero;
        }
        else
        {
            // 使用游戏时间，暂停和失败面板显示期间镜头也保持静止。
            position = Time.deltaTime > 0f
                ? Vector3.SmoothDamp(levelCamera.transform.position, cameraTarget, ref cameraVelocity,
                    cameraSmoothTime, Mathf.Infinity, Time.deltaTime)
                : levelCamera.transform.position;
            position.x = rangeX > 0.0001f
                ? Mathf.Clamp(position.x, center.x - rangeX, center.x + rangeX) : cameraTarget.x;
            // 分辨率变化后立即收回超出地图的新边界。
            position.y = Mathf.Clamp(position.y, minY, maxY);
            position.z = cameraTarget.z;
        }
        FitCorners(position, halfWidth, halfHeight);
        if (levelCamera.transform.position != position)
            levelCamera.transform.position = position;
    }

    private void OnDisable()
    {
        cameraFollowInitialized = false;
        cameraVelocity = Vector3.zero;
        if (!levelCamera) return;
        levelCamera.transform.position = originalCameraPosition;
        levelCamera.orthographicSize = originalCameraSize;
    }
    #endregion

    private void SpawnCharacters(Vector2 center)
    {
        int count = level.CellCount;
        Vector2Int adventurerCell = level.Entrance;
        long requested = IsSurvival ? 0 : (long)level.SlimeCount + level.WolfCount + level.BoarCount;
        int needed = (int)System.Math.Min(count - 1, requested);
        var spawnCells = new List<Vector2Int>();
        if (needed > 0)
            FindMonsterSpawns(adventurerCell, needed, new Queue<(Vector2Int, int)>(), new HashSet<Vector2Int>(), spawnCells);

        var origin = monsterRoot.TransformPoint(new Vector3(-center.x, center.y));
        var adventurer = Instantiate(adventurerPrefab, SpawnPosition(adventurerCell, center),
            monsterRoot.rotation, monsterRoot);
        adventurer.Initialize(level, origin, monsterRoot.lossyScale.x, this);
        Adventurer = adventurer;
        actors.Add(adventurer.GetComponent<SpriteRenderer>());

        for (int i = 0; i < spawnCells.Count; i++)
        {
            MonsterPatrolView prefab = i < level.SlimeCount ? (MonsterPatrolView)slimePrefab :
                i - level.SlimeCount < level.WolfCount ? (MonsterPatrolView)wolfPrefab : boarPrefab;
            var monster = Instantiate(prefab, SpawnPosition(spawnCells[i], center), monsterRoot.rotation, monsterRoot);
            monster.Initialize(level, origin, monsterRoot.lossyScale.x, adventurer);
            actors.Add(monster.GetComponent<SpriteRenderer>());
        }
        if (spawnCells.Count < requested)
            Debug.LogWarning($"怪物出生格不足：配置 {requested} 只，实际生成 {spawnCells.Count} 只。", this);
    }

    private void FindMonsterSpawns(Vector2Int start, int needed,
        Queue<(Vector2Int cell, int distance)> frontier, HashSet<Vector2Int> visited, List<Vector2Int> result)
    {
        result.Clear();
        frontier.Clear();
        visited.Clear();
        frontier.Enqueue((start, 0));
        visited.Add(start);

        while (frontier.Count > 0)
        {
            var (cell, distance) = frontier.Dequeue();
            if (distance > MinSpawnDistance && Mathf.Abs(cell.x - start.x) + Mathf.Abs(cell.y - start.y) > MinSpawnDistance && cell != level.Exit)
            {
                result.Add(cell);
                if (result.Count == needed) return;
            }

            foreach (Vector2Int offset in NeighborOffsets)
            {
                Vector2Int next = cell + offset;
                if (level.HasPassage(cell, next) && visited.Add(next) && level.IsCellWalkable(next))
                    frontier.Enqueue((next, distance + 1));
            }
        }

    }

    public bool PlantGrass(Vector2Int cell)
    {
        int index = (int)GameDataConfig.SceneElement.Grass;
        if (elementSprites == null || index >= elementSprites.Length || !elementSprites[index]) return false;
        if (level.TryGetSceneElement(cell, out var existing) && existing.ElementId == index) return false;
        float initial = SceneElementRules.DefaultScale(index);
        if (!level.SetSceneElement(cell, GameDataConfig.SceneElement.Grass, initial, new[] { Vector2Int.zero })) return false;
        ClearCellDetail(cell);
        var sprite = elementSprites[index];
        var renderer = new GameObject("草丛").AddComponent<SpriteRenderer>();
        renderer.transform.SetParent(sceneryRoot, false);
        float scale = GameDataConfig.SceneElementDefaultSizeInCells * initial / Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
        renderer.transform.localScale = Vector3.one * scale;
        renderer.transform.localPosition = new Vector3(cell.x - gridCenter.x, gridCenter.y - cell.y) - sprite.bounds.center * scale;
        renderer.sprite = sprite;
        RegisterScenery(renderer, cell);
        return true;
    }

    internal bool TryPlaceStone(Vector2Int from, Vector2Int facing, Sprite sprite)
    {
        if (!IsSurvival || facing == Vector2Int.zero || !level.HasPassage(from, from + facing)) return false;
        Vector2Int target = from + facing;
        var occupied = new HashSet<Vector2Int>();
        if (Adventurer) occupied.Add(Adventurer.StepTarget);
        foreach (var monster in monsterRoot.GetComponentsInChildren<MonsterPatrolView>())
        {
            occupied.Add(monster.CurrentCell);
            occupied.Add(monster.TargetCell);
        }
        foreach (var pickup in WorldPickup.Active)
            if (pickup && pickup.isActiveAndEnabled && Adventurer)
                occupied.Add(Adventurer.WorldCell(pickup.Center));
        if (SurvivalObstacleRules.Check(level, target, from, occupied) != SurvivalObstacleRules.Result.Allowed)
            return false;
        if (!level.SetCellType(target, LevelData.CellType.BlockBoth)) return false;
        ClearCellDetail(target);
        if (!sprite && elementSprites.Length > (int)GameDataConfig.SceneElement.MossyBoulder)
            sprite = elementSprites[(int)GameDataConfig.SceneElement.MossyBoulder];
        if (sprite)
        {
            var renderer = new GameObject("障碍石块", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            renderer.transform.SetParent(sceneryRoot, false);
            renderer.sprite = sprite;
            float scale = 0.9f / Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
            renderer.transform.localScale = Vector3.one * scale;
            renderer.transform.localPosition = new Vector3(target.x - gridCenter.x, gridCenter.y - target.y) - sprite.bounds.center * scale;
            RegisterScenery(renderer, target);
        }
        return true;
    }

    internal MonsterPatrolView SpawnSurvivalMonster(GameDataConfig.MonsterType type, Vector2Int cell)
    {
        if (!IsSurvival || !level.IsCellWalkable(cell)) return null;
        MonsterPatrolView prefab = type == GameDataConfig.MonsterType.Wolf ? wolfPrefab :
            type == GameDataConfig.MonsterType.Boar ? (MonsterPatrolView)boarPrefab : slimePrefab;
        if (!prefab) return null;
        var monster = Instantiate(prefab, SpawnPosition(cell, gridCenter), monsterRoot.rotation, monsterRoot);
        var origin = monsterRoot.TransformPoint(new Vector3(-gridCenter.x, gridCenter.y));
        monster.Initialize(level, origin, monsterRoot.lossyScale.x, Adventurer);
        actors.Add(monster.GetComponent<SpriteRenderer>());
        Panels?.Hub.RegisterMonster(monster);
        return monster;
    }

    public bool DropItem(ChestCatalog.Item item, string label, Vector2Int cell,
        bool startingItems = false, bool alreadyCollected = false)
        => CreatePickup(item, label, cell, startingItems, alreadyCollected) != null;

    internal WorldPickup CreatePickup(ChestCatalog.Item item, string label, Vector2Int cell,
        bool startingItems = false, bool alreadyCollected = false)
    {
        if (item == null || !level || !level.ContainsCell(cell)) return null;
        var prefab = item.WorldPrefab;
        if (item is ChestCatalog.Chest && chestPrefabs != null && (int)item.Quality < chestPrefabs.Length)
            prefab = chestPrefabs[(int)item.Quality];
        var drop = prefab ? Instantiate(prefab, sceneryRoot, false) : new GameObject(label);
        drop.transform.SetParent(sceneryRoot, false);
        if (!drop.TryGetComponent<SpriteRenderer>(out var renderer))
            renderer = drop.AddComponent<SpriteRenderer>();
        if (!renderer.sprite) renderer.sprite = item.PreviewSprite;
        if (item is ChestCatalog.Chest && drop.TryGetComponent<Animator>(out var animator)) animator.enabled = false;
        Bounds bounds;
        if (renderer.sprite) bounds = renderer.sprite.bounds;
        else
        {
            var caption = new GameObject(label).AddComponent<TextMesh>();
            caption.transform.SetParent(drop.transform, false);
            var font = Resources.Load<Font>("Fonts/MicrosoftYaHei");
            if (font)
            {
                caption.font = font;
                caption.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }
            caption.anchor = TextAnchor.MiddleCenter;
            caption.text = label;
            var mesh = caption.GetComponent<MeshRenderer>();
            mesh.sortingOrder = RowOrder(cell.y);
            bounds = mesh.localBounds;
        }
        // 场景道具统一适配一个格子，预制体自身的图片尺寸和缩放不再影响占用范围。
        float scale = 0.8f / Mathf.Max(0.001f, bounds.size.x, bounds.size.y);
        drop.transform.localScale = Vector3.one * scale;
        Vector3 centerOffset = drop.transform.localRotation * Vector3.Scale(bounds.center, drop.transform.localScale);
        drop.transform.localPosition = new Vector3(cell.x - gridCenter.x, gridCenter.y - cell.y) - centerOffset;
        if (!drop.TryGetComponent<WorldPickup>(out var pickup))
            pickup = drop.AddComponent<WorldPickup>();
        pickup.FitDroppedSprite(new Vector3(cell.x - gridCenter.x, gridCenter.y - cell.y));
        pickup.SetDroppedItem(item, label, startingItems, alreadyCollected);
        if (item is ChestCatalog.Bait bait) pickup.PlaceBait(level, cell, bait, renderer);
        renderer.sortingOrder = RowOrder(cell.y);
        return pickup;
    }

    public void SortPickup(SpriteRenderer pickup)
    {
        var local = sceneryRoot.InverseTransformPoint(pickup.bounds.center);
        pickup.sortingOrder = RowOrder(Mathf.RoundToInt(gridCenter.y - local.y));
    }

    public void RevealChest(Vector2Int cell, GameDataConfig.ItemQuality quality)
    {
        if (!level || !level.ContainsCell(cell)) return;
        int index = (int)quality;
        if (chestPrefabs == null || index < 0 || index >= chestPrefabs.Length || !chestPrefabs[index])
        {
            Debug.LogWarning($"缺少 {quality} 宝箱预制体。", this);
            return;
        }
        var chest = Instantiate(chestPrefabs[index], sceneryRoot, false);
        // 出土时保留预制体的闭合图像，开箱动画留给开箱交互。
        if (chest.TryGetComponent(out Animator animator)) animator.enabled = false;
        var renderer = chest.GetComponent<SpriteRenderer>();
        renderer.sortingOrder = RowOrder(cell.y);
        var bounds = renderer.sprite.bounds;
        float scale = 0.85f / Mathf.Max(bounds.size.x, bounds.size.y);
        var center = new Vector3(cell.x - gridCenter.x, gridCenter.y - cell.y);
        var pickup = chest.GetComponent<WorldPickup>() ?? chest.AddComponent<WorldPickup>();
        foreach (var placement in level.ChestPlacements)
            if (placement.Cell == cell)
            {
                pickup.InitializeChest(quality, sceneryRoot.TransformPoint(center), placement.Contents, placement.Capacity, placement.CapacityCells);
                break;
            }
        // 已挖出的宝箱及箱内物品也属于本局风险物品，之后拾取时不再重复登记。
        if (Panels != null) pickup.RecordDiscovery(Panels.Hub);
        StartCoroutine(PopChest(chest.transform, center - bounds.center * scale, scale));
    }

    public void ShowDigDepth(Vector2Int cell, int depth)
    {
        if (depth <= 0 || digSprites == null || digSprites.Length == 0 || !level || !level.ContainsCell(cell)) return;
        var sprite = digSprites[Mathf.Min(depth - 1, digSprites.Length - 1)];
        if (!sprite) return;
        if (!digMarks.TryGetValue(cell, out var mark))
        {
            mark = new GameObject("挖掘坑").AddComponent<SpriteRenderer>();
            mark.transform.SetParent(geologyRoot, false);
            ClearCellDetail(cell);
            mark.sortingOrder = DigSortingOrder;
            digMarks.Add(cell, mark);
        }
        FitGridSprite(mark, sprite);
        mark.transform.localPosition += new Vector3(cell.x - gridCenter.x, gridCenter.y - cell.y);
    }

    private static System.Collections.IEnumerator PopChest(Transform chest, Vector3 landing, float scale)
    {
        const float duration = 0.32f;
        for (float elapsed = 0; elapsed < duration; elapsed += Time.deltaTime)
        {
            if (!chest) yield break;
            float t = elapsed / duration;
            float arc = Mathf.Sin(t * Mathf.PI);
            chest.localPosition = landing + Vector3.up * (0.38f * arc - 0.12f * (1f - t));
            chest.localScale = Vector3.one * (scale * (Mathf.Lerp(0.35f, 1f, Mathf.SmoothStep(0f, 1f, t * 2f)) + 0.08f * arc));
            yield return null;
        }
        if (!chest) yield break;
        chest.localPosition = landing;
        chest.localScale = Vector3.one * scale;
    }

    private Vector3 SpawnPosition(Vector2Int cell, Vector2 center)
    {
        return monsterRoot.TransformPoint(new Vector3(cell.x - center.x, center.y - cell.y));
    }
}
