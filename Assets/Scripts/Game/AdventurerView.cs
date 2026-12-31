using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ItemQuality = GameDataConfig.ItemQuality;

[RequireComponent(typeof(Animator))]
public class AdventurerView : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float moveSpeed = 4f;
    [SerializeField, Min(0.05f)] private float holdDelay = 0.2f;
    [SerializeField] private ItemQuality equippedShovelQuality;
    [SerializeField, Tooltip("填写信息编辑器里的铲子编号。留空时使用对应品质的默认铲子。")]
    private string equippedShovelId;
    private ChestCatalog catalog;
    private ChestCatalog.Shovel shovel;
    private ShovelProgress shovelProgress;
    private bool scanning;
    private bool digging;
    private bool continueAutomaticDig;
    private bool manualSwingCompletesLayer;
    private int swingsBeforeCurrent;
    private float swingProgress;
    private int layerCompletedFrame = -1;
    private int queuedManualSwings;
    private int digAnimationCycle;
    private float actionEndsAt;
    private readonly List<RaycastResult> pointerHits = new List<RaycastResult>();
    public bool HasShovel => shovel != null && shovelProgress != null && isActiveAndEnabled;
    public ChestCatalog.Shovel EquippedShovel => shovel;
    public bool UsesManualDig => HasShovel && shovel.Mode == ChestCatalog.DigMode.Manual;
    public float ScanSecondsRemaining => !HasShovel ? 0f : scanning ? ActionSecondsRemaining : shovel.ScanSeconds;
    public float DigSecondsRemaining => !HasShovel ? 0f : digging ? ActionSecondsRemaining : shovel.DigSecondsPerLayer;
    public int DigClicksRemaining => !HasShovel || (digging && manualSwingCompletesLayer)
        ? 0 : shovel.ClicksPerLayer - shovelProgress.GetClicks(cell);
    private float ActionSecondsRemaining => Mathf.Max(0f, actionEndsAt - Time.time);
    private List<ShovelProgress.Detection> latestScan;
    public IReadOnlyList<ShovelProgress.Detection> LatestScan =>
        latestScan ?? (IReadOnlyList<ShovelProgress.Detection>)System.Array.Empty<ShovelProgress.Detection>();
    public ItemQuality? LastDugChest { get; private set; }
    private float pressedAt;
    private bool trackingPress;
    private bool following;
    private Vector2Int? pointerCell;

    private static readonly Vector2Int[] Directions =
        { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };

    private readonly Queue<Vector2Int> path = new Queue<Vector2Int>();
    private LevelData level;
    private DigAdventureGameBoard board;
    private Camera inputCamera;
    private Animator animator;
    private Vector2 gridOrigin;
    private Vector2Int cell;
    private Vector2Int stepCell;
    private float cellSize = 1f;
    private bool movingToStep;
    public Vector2Int CurrentCell => WorldToCell(transform.position);
    internal Vector2Int StepTarget => movingToStep ? stepCell : cell;
    internal Vector2Int WorldCell(Vector3 position) => WorldToCell(position);
    internal float GuideCellSize => cellSize;
    internal Vector3 GuideCellCenter(Vector2Int position) => CellCenter(position);
    private bool guideMovementLocked;
    private Vector2Int? guideStopCell;
    private readonly List<Vector2Int> guideRoute = new List<Vector2Int>();
    internal void SetGuideRoute(IReadOnlyList<Vector2Int> route)
    {
        guideRoute.Clear();
        if (route != null) for (int i = 0; i < route.Count; i++) guideRoute.Add(route[i]);
    }
    internal bool GuideIsDigging => digging || padDigging;
    internal bool GuideIsScanning => scanning;
    internal int GuideDigDepth => shovelProgress != null ? shovelProgress.GetDepth(CurrentCell) : 0;
    internal bool GuideIsMoving => movingToStep || path.Count > 0 || padDirection != Vector2Int.zero || following;

    #region 教程寻路
    internal bool TryGuidePath(Vector2Int from, Vector2Int destination, List<Vector2Int> pathResult)
    {
        pathResult.Clear();
        if (!level || !level.IsCellWalkable(from) || !level.IsCellWalkable(destination)) return false;
        var parents = new Dictionary<Vector2Int, Vector2Int> { { from, from } };
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(from);
        Vector2Int[] directions = { Vector2Int.down, Vector2Int.right, Vector2Int.left, Vector2Int.up };
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current == destination)
            {
                while (current != from) { pathResult.Add(current); current = parents[current]; }
                pathResult.Add(from);
                pathResult.Reverse();
                return true;
            }
            foreach (var direction in directions)
            {
                var next = current + direction;
                if (parents.ContainsKey(next) || !level.HasPassage(current, next) || !level.IsCellWalkable(next)) continue;
                parents.Add(next, current);
                queue.Enqueue(next);
            }
        }
        return false;
    }

    internal bool TryGuideTreasurePlan(Vector2Int from, out Vector2Int exploreCell, out Vector2Int chestCell)
    {
        exploreCell = from;
        chestCell = from;
        if (!HasShovel || !level.IsCellWalkable(from)) return false;
        var distance = new Dictionary<Vector2Int, int> { { from, 0 } };
        var queue = new Queue<Vector2Int>();
        var candidates = new List<Vector2Int>();
        queue.Enqueue(from);
        Vector2Int[] directions = { Vector2Int.down, Vector2Int.right, Vector2Int.left, Vector2Int.up };
        while (queue.Count > 0)
        {
            var cellToVisit = queue.Dequeue();
            if (distance[cellToVisit] == 3) candidates.Add(cellToVisit);
            foreach (var direction in directions)
            {
                var next = cellToVisit + direction;
                if (distance.ContainsKey(next) || !level.HasPassage(cellToVisit, next) || !level.IsCellWalkable(next)) continue;
                distance.Add(next, distance[cellToVisit] + 1);
                queue.Enqueue(next);
            }
        }
        var pathToChest = new List<Vector2Int>();
        int best = int.MaxValue;
        foreach (var chest in level.ChestPlacements)
        {
            if (chest.Depth < 2 || chest.Depth > shovel.ScanDepth || !level.IsCellWalkable(chest.Cell)) continue;
            foreach (var candidate in candidates)
            {
                if (candidate == chest.Cell || !TryGuidePath(candidate, chest.Cell, pathToChest)) continue;
                int horizontal = Mathf.Abs(candidate.x - chest.Cell.x) + Mathf.Abs(candidate.y - chest.Cell.y);
                int score = pathToChest.Count + (horizontal <= shovel.ScanRadius ? 0 : level.Width * level.Height);
                if (score >= best) continue;
                best = score;
                exploreCell = candidate;
                chestCell = chest.Cell;
            }
        }
        return best != int.MaxValue;
    }

    internal int? GuideDistanceAt(Vector2Int position) =>
        HasShovel ? shovelProgress.NearestBuriedChestDistance(position, true, shovel) : null;

    internal void SetGuideStopCell(Vector2Int? destination) => guideStopCell = destination;

    internal void SetGuideMovementLocked(bool locked)
    {
        guideMovementLocked = locked;
        if (!locked) return;
        padDirection = Vector2Int.zero;
        padInput = Vector2.zero;
        padRegionAxis = Vector2Int.zero;
        padInOuterRegion = false;
        path.Clear();
        moveTarget = null;
        digOnArrival = false;
        trackingPress = false;
        following = false;
        pointerCell = null;
    }

    internal bool TryGuideMovementTarget(Vector2Int from, int minimumSteps, out Vector2Int result)
    {
        result = from;
        if (!level || !level.IsCellWalkable(from)) return false;
        minimumSteps = Mathf.Max(1, minimumSteps);
        var targets = new HashSet<Vector2Int>();
        foreach (var chest in level.ChestPlacements)
            if (chest.Cell != from && level.IsCellWalkable(chest.Cell)) targets.Add(chest.Cell);
        var parents = new Dictionary<Vector2Int, Vector2Int> { { from, from } };
        var distances = new Dictionary<Vector2Int, int> { { from, 0 } };
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(from);
        Vector2Int[] directions = { Vector2Int.down, Vector2Int.right, Vector2Int.left, Vector2Int.up };
        Vector2Int candidate = from;
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            int distance = distances[current];
            if (candidate == from || (distances[candidate] < minimumSteps && distance > distances[candidate]))
                candidate = current;
            if (distance >= minimumSteps && targets.Contains(current))
            {
                while (distances[current] > minimumSteps) current = parents[current];
                result = current;
                return true;
            }
            foreach (var direction in directions)
            {
                var next = current + direction;
                if (parents.ContainsKey(next) || !level.HasPassage(current, next) || !level.IsCellWalkable(next)) continue;
                parents.Add(next, current);
                distances.Add(next, distance + 1);
                queue.Enqueue(next);
            }
        }
        result = candidate;
        return candidate != from;
    }

    internal bool TryGuideStep(Vector2Int from, Vector2Int? destination, out Vector2Int nextStep)
    {
        nextStep = from;
        if (!level || !level.IsCellWalkable(from)) return false;
        var targets = new HashSet<Vector2Int>();
        if (destination.HasValue) targets.Add(destination.Value);
        else
            foreach (var chest in level.ChestPlacements)
                if (chest.Cell != from && level.IsCellWalkable(chest.Cell)) targets.Add(chest.Cell);

        var firstStep = new Dictionary<Vector2Int, Vector2Int>();
        var queue = new Queue<Vector2Int>();
        firstStep.Add(from, from);
        queue.Enqueue(from);
        Vector2Int[] directions = { Vector2Int.down, Vector2Int.right, Vector2Int.left, Vector2Int.up };
        while (queue.Count > 0)
        {
            var cellToVisit = queue.Dequeue();
            if (cellToVisit != from && targets.Contains(cellToVisit))
            {
                nextStep = firstStep[cellToVisit];
                return true;
            }
            foreach (var direction in directions)
            {
                var next = cellToVisit + direction;
                if (firstStep.ContainsKey(next) || !level.HasPassage(cellToVisit, next) ||
                    !level.IsCellWalkable(next)) continue;
                firstStep.Add(next, cellToVisit == from ? next : firstStep[cellToVisit]);
                queue.Enqueue(next);
            }
        }
        // 自定义关卡没有可达宝箱时，仍选择一个可行走的相邻格作为移动练习。
        if (destination.HasValue) return false;
        foreach (var direction in directions)
        {
            var next = from + direction;
            if (!level.HasPassage(from, next) || !level.IsCellWalkable(next)) continue;
            nextStep = next;
            return true;
        }
        return false;
    }
    #endregion
    public int DigRevision { get; private set; }
    public int DigLayerRevision { get; private set; }
    public int ScanRevision { get; private set; }
    public int? LastScanDistance { get; private set; }
    public Vector3 LastDigPosition { get; private set; }
    private Vector2Int lastDigCell;
    public int? NearestChestFromLastDig(bool includeDepth) =>
        HasShovel ? shovelProgress.NearestBuriedChestDistance(lastDigCell, includeDepth, shovel) : null;
    public Vector2 CurrentCellTopOnScreen => inputCamera.WorldToScreenPoint(
        CellCenter(CurrentCell) + Vector3.up * (cellSize * 0.5f));
    private float bonusSpeed, boostEndsAt;

    public bool UseConsumable(ChestCatalog.Consumable item)
    {
        if (board && item == catalog.GetItem(GameDataConfig.ItemType.ObstacleStone))
            return board.TryPlaceStone(CurrentCell, facing, item.PreviewSprite);
        if (item is ChestCatalog.Bait) return DropItem(item, Langs.BaitMeat);
        if (item is ChestCatalog.SpeedBoost potion)
        {
            bonusSpeed = potion.BonusSpeed;
            boostEndsAt = Time.time + potion.Duration;
            return true;
        }
        return board && board.PlantGrass(CurrentCell);
    }

    public bool DropItem(ChestCatalog.Item item, string label, bool startingItems = false)
    {
        if (!board || !board.DropItem(item, label, CurrentCell, startingItems, true)) return false;
        if (item == shovel)
        {
            CancelShovelAction();
            shovel = null;
            latestScan = null;
        }
        return true;
    }

    public bool IsOnCell(Vector3 position) => WorldToCell(position) == CurrentCell;
    public bool IsMoving => movingToStep;
    public struct ScentMark
    {
        public Vector2Int cell;
        public float time;
    }
    public const float ScentLifetime = 3f;
    private readonly List<ScentMark> scentTrail = new List<ScentMark>();
    public IReadOnlyList<ScentMark> ScentTrail => scentTrail;

    private void LeaveScent(Vector2Int position)
    {
        float now = Time.time;
        int last = scentTrail.Count - 1;
        var mark = new ScentMark { cell = position, time = now };
        if (last >= 0 && scentTrail[last].cell == position)
            scentTrail[last] = mark;
        else
            scentTrail.Add(mark);
        while (scentTrail.Count > 0 && now - scentTrail[0].time >= ScentLifetime)
            scentTrail.RemoveAt(0);
    }
    private Vector2Int? moveTarget;
    private bool digOnArrival;
    private Vector2Int facing = Vector2Int.down;
    private Vector2Int animatedFacing;
    private string animatedAction;
    private int animatedState;

    public void Initialize(LevelData boardLevel, Vector2 worldGridOrigin, float worldCellSize = 1f,
        DigAdventureGameBoard gameBoard = null)
    {
        level = boardLevel;
        board = gameBoard;
        gridOrigin = worldGridOrigin;
        cellSize = worldCellSize;
        inputCamera = Camera.main;
        catalog = Resources.Load<ChestCatalog>("ChestCatalog");
        // 正式关卡只装备本次从仓库带入的铲子，独立测试场景仍可使用预设。
        shovel = gameBoard ? null : catalog ? catalog.GetShovel(equippedShovelId) ?? catalog.GetShovel(equippedShovelQuality)
            : new ChestCatalog.Shovel();
        shovelProgress = new ShovelProgress(level);
    }

    private void Start()
    {
        animator = GetComponent<Animator>();
        if (inputCamera == null)
            inputCamera = Camera.main;

        cell = WorldToCell(transform.position);
        if (level == null || !level.IsCellWalkable(cell))
        {
            Debug.LogWarning("Adventurer 需要有效关卡，且出生位置必须位于可通行格内。", this);
            enabled = false;
            return;
        }

        transform.position = CellCenter(cell);
        LeaveScent(cell);
        PlayAnimation("Idle");
    }

    private void Update()
    {
        UpdatePadInput();
        if (scanning && Time.time >= actionEndsAt)
        {
            StopScan();
            latestScan = shovelProgress.Scan(cell, shovel);
            LastScanDistance = shovelProgress.NearestBuriedChestDistance(cell, true, shovel);
            ScanRevision++;
        }
        if (digging) UpdateDigging();

        UpdatePointerMovement();
        LeaveScent(WorldToCell(transform.position));

        if (!IsPopupOpen && Input.GetKeyDown(KeyCode.Q))
            TryStartScan();

        if (digging || (scanning && (!digOnArrival || moveTarget != cell || trackingPress))) return;

        MoveAlongPath();
        if (movingToStep || path.Count > 0)
        {
            PlayAnimation("Move");
            return;
        }

        // 只在真正到达点击格时挖掘，最近可达格仍然只是移动的备选终点。
        bool shouldDig = digOnArrival && moveTarget == cell;
        if (shouldDig && trackingPress && !following)
        {
            PlayAnimation("Idle");
            return;
        }
        moveTarget = null;
        digOnArrival = false;
        if (shouldDig && TryStartDig())
            return;
        if (responsivePadTurning && padDirection != Vector2Int.zero && !IsPopupOpen)
        {
            facing = padDirection;
            PlayAnimation("Move");
        }
        else PlayAnimation("Idle");
    }

    public bool TryEquipShovel(ItemQuality quality)
    {
        if (!catalog || (uint)quality > (uint)ItemQuality.Red)
            return false;
        return TryEquipShovel(catalog.GetShovel(quality));
    }

    public bool TryEquipShovel(string id) => catalog && TryEquipShovel(catalog.GetShovel(id));

    internal bool TryEquipShovel(ChestCatalog.Shovel item)
    {
        if (item == null || shovelProgress == null || !isActiveAndEnabled) return false;
        if (ReferenceEquals(shovel, item)) return true;

        CancelShovelAction();
        equippedShovelQuality = item.Quality;
        equippedShovelId = item.Id;
        shovel = item;
        latestScan = null;
        return true;
    }

    public bool TryStartScan()
    {
        if (!CanUseShovel() || scanning)
            return false;

        CancelShovelAction();
        scanning = true;
        bool inGuide = board && board.Panels != null && board.Panels.IsTreasureGuideActive();
        actionEndsAt = Time.time + (inGuide ? Mathf.Min(shovel.ScanSeconds, 0.25f) : shovel.ScanSeconds);
        if (board && (board.Panels == null || !board.Panels.IsTreasureGuideActive())) board.ShowScanArea(cell, shovel.ScanRadius);
        return true;
    }

    private bool CanUseShovel() => HasShovel && !(board && board.IsSurvival) &&
        !movingToStep && path.Count == 0;

    public void CancelShovelAction()
    {
        if (shovelProgress == null) return;

        StopScan();
        digging = false;
        continueAutomaticDig = false;
        manualSwingCompletesLayer = false;
        queuedManualSwings = 0;
        actionEndsAt = 0f;
        digOnArrival = false;
        shovelProgress.ClearClicks();
        if (animatedAction == "Dig") PlayAnimation("Idle");
    }

    private void OnDisable() => StopScan();

    private void StopScan()
    {
        if (!scanning) return;

        scanning = false;
        if (board) board.ClearScanArea();
    }

    public bool TryDigCurrentCell()
    {
        if (!CanUseShovel()) return false;
        if (!digging) return TryStartDig(continuous: true);

        if (UsesManualDig)
        {
            if (queuedManualSwings == int.MaxValue) return false;
            queuedManualSwings++;
        }
        else
        {
            CancelShovelAction();
        }
        return true;
    }

    private bool TryStartDig(bool continuous = false)
    {
        if (board && board.IsSurvival) return false;
        if (board && board.Panels != null && board.Panels.BlockGuideDig()) return false;
        if (!shovelProgress.CanDig(cell))
            return false;

        if (scanning) CancelShovelAction();
        digging = true;
        if (UsesManualDig)
        {
            StartManualSwing();
        }
        else
        {
            continueAutomaticDig = continuous;
            actionEndsAt = Time.time + shovel.DigSecondsPerLayer;
            PlayAnimation("Dig");
        }
        return true;
    }

    private void StartManualSwing()
    {
        // 最后一铲登记时会清空点击计数，动画结束前仍要保留这一层的起点。
        swingsBeforeCurrent = shovelProgress.GetClicks(cell);
        swingProgress = 0f;
        manualSwingCompletesLayer = shovelProgress.RegisterClick(cell, shovel.ClicksPerLayer);
        PlayAnimation("Dig");
    }

    private void UpdateDigging()
    {
        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
        bool hasDigAnimation = animator.HasState(0, animatedState);
        bool swingFinished = state.fullPathHash == animatedState && state.normalizedTime >= 1f;
        if (UsesManualDig)
        {
            if (state.fullPathHash == animatedState)
                swingProgress = Mathf.Clamp01(state.normalizedTime);
            if (hasDigAnimation && !swingFinished) return;

            if (manualSwingCompletesLayer)
                CompleteDigLayer();

            if ((queuedManualSwings > 0 || padDigging) && shovelProgress.CanDig(cell))
            {
                if (queuedManualSwings > 0) queuedManualSwings--;
                StartManualSwing();
                return;
            }
            queuedManualSwings = 0;
            manualSwingCompletesLayer = false;
        }
        else
        {
            if (Time.time >= actionEndsAt)
            {
                CompleteDigLayer();
                if (!continueAutomaticDig || !shovelProgress.CanDig(cell))
                {
                    digging = false;
                    return;
                }
                actionEndsAt = Time.time + shovel.DigSecondsPerLayer;
            }

            if (hasDigAnimation && swingFinished && !state.loop)
                PlayAnimation("Dig");
            else if (hasDigAnimation && state.fullPathHash == animatedState && state.loop &&
                Mathf.FloorToInt(state.normalizedTime) > digAnimationCycle)
            {
                digAnimationCycle = Mathf.FloorToInt(state.normalizedTime);
                NotifyDigAction();
            }
            return;
        }

        digging = false;
    }

    private void CompleteDigLayer()
    {
        LastDugChest = shovelProgress.DigLayer(cell);
        DigLayerRevision++;
        layerCompletedFrame = Time.frameCount;
        if (LastDugChest.HasValue) latestScan = null;
        if (board) board.ShowDigDepth(cell, shovelProgress.GetDepth(cell));
        if (LastDugChest.HasValue && board)
            board.RevealChest(cell, LastDugChest.Value);
    }

    private bool IsPopupOpen => board && board.Panels != null && board.Panels.HasPopup;

    #region 轮盘操作
    [SerializeField, Tooltip("启用摇杆灵敏转向和遇障碍时的备用方向。")] private bool responsivePadTurning = true;
    [SerializeField, Range(1f, 44f), Tooltip("主方向两侧的直行区域角度。")] private float padTurnAngle = 20f;
    private Vector2Int padDirection;
    private Vector2 padInput;
    private Vector2Int padRegionAxis;
    private bool padInOuterRegion;
    private bool padDigging;

    internal float PadDigProgress
    {
        get
        {
            if (!padDigging || !HasShovel) return 0f;
            // 连挖会在同帧开始下一层，结算帧先显示上一层的满圈。
            if (layerCompletedFrame == Time.frameCount) return 1f;
            if (!digging) return 0f;
            return UsesManualDig
                ? (swingsBeforeCurrent + swingProgress) / shovel.ClicksPerLayer
                : Mathf.Clamp01(1f - ActionSecondsRemaining / shovel.DigSecondsPerLayer);
        }
    }

    private static Vector2Int PadGridDirection(Vector2 direction) =>
        Mathf.Abs(direction.x) >= Mathf.Abs(direction.y)
            ? new Vector2Int(direction.x > 0 ? 1 : -1, 0)
            : new Vector2Int(0, direction.y > 0 ? -1 : 1);

    internal void StepWithPad(Vector2 direction)
    {
        if (IsPopupOpen || guideMovementLocked || direction == Vector2.zero) return;
        EndPadDig();
        CancelShovelAction();
        // 接管地图寻路，保留正在走的一格和之前连点的单步。
        if (moveTarget.HasValue) path.Clear();
        moveTarget = null;
        Vector2Int from = movingToStep ? stepCell : cell;
        foreach (var pending in path) from = pending;
        QueuePadStep(from, PadGridDirection(direction));
    }

    private void QueuePadStep(Vector2Int from, Vector2Int direction)
    {
        Vector2Int next = from + direction;
        if (level.HasPassage(from, next) && level.IsCellWalkable(next)) path.Enqueue(next);
    }

    internal void SetPadDirection(Vector2 direction)
    {
        if (guideMovementLocked && direction.sqrMagnitude >= 0.01f) return;
        if (direction.sqrMagnitude < 0.01f)
        {
            padDirection = Vector2Int.zero;
            padInput = Vector2.zero;
            padRegionAxis = Vector2Int.zero;
            padInOuterRegion = false;
            path.Clear();
            moveTarget = null;
            return;
        }
        EndPadDig();
        padInput = direction;
        var next = responsivePadTurning ? ResolvePadDirection(direction, movingToStep ? stepCell : cell) : PadGridDirection(direction);
        if (next == padDirection) return;
        padDirection = next;
        path.Clear();
        moveTarget = null;
        digOnArrival = false;
        CancelShovelAction();
    }

    private bool PadCanMove(Vector2Int from, Vector2Int direction) =>
        direction != Vector2Int.zero && level.HasPassage(from, from + direction) && level.IsCellWalkable(from + direction);

    private Vector2Int ResolvePadDirection(Vector2 input, Vector2Int from)
    {
        Vector2Int primary = PadGridDirection(input);
        Vector2Int secondary = primary.x != 0
            ? new Vector2Int(0, input.y > 0 ? -1 : input.y < 0 ? 1 : 0)
            : new Vector2Int(input.x > 0 ? 1 : input.x < 0 ? -1 : 0, 0);
        float angle = Vector2.Angle(input, new Vector2(primary.x, -primary.y));
        bool outer = angle > Mathf.Clamp(padTurnAngle, 1f, 44f) && secondary != Vector2Int.zero;
        Vector2Int result;
        if (!outer)
            result = primary;
        else if (!padInOuterRegion && padRegionAxis == primary && padDirection == primary)
            result = secondary;
        else if (padDirection == primary || padDirection == secondary)
            result = padDirection;
        else
            result = primary;
        if (outer && !PadCanMove(from, result))
        {
            Vector2Int alternative = result == primary ? secondary : primary;
            if (PadCanMove(from, alternative)) result = alternative;
        }
        padRegionAxis = primary;
        padInOuterRegion = outer;
        return result;
    }
    internal void BeginPadDig()
    {
        if (IsPopupOpen) return;
        padDigging = true;
        // 接管正在进行的挖掘，避免触发轻点的自动铲开关或追加手动点击。
        if (!digging) TryDigCurrentCell();
        else if (!UsesManualDig) continueAutomaticDig = true;
    }

    internal void EndPadDig()
    {
        if (!padDigging) return;
        padDigging = false;
        if (digging && !UsesManualDig) CancelShovelAction();
    }

    private void UpdatePadInput()
    {
        if (IsPopupOpen)
        {
            if (padDirection != Vector2Int.zero) SetPadDirection(Vector2.zero);
            EndPadDig();
            return;
        }
        if (padDigging && !digging) TryDigCurrentCell();
        if (guideMovementLocked) return;
        if (padDirection == Vector2Int.zero || movingToStep || path.Count != 0) return;
        if (responsivePadTurning)
            padDirection = ResolvePadDirection(padInput, cell);
        QueuePadStep(cell, padDirection);
    }
    #endregion

    private void UpdatePointerMovement()
    {
        if (IsPopupOpen || guideMovementLocked) { trackingPress = false; return; }
        if (trackingPress && board && board.Panels != null &&
            board.Panels.BlocksGuideWorldPointer(Input.mousePosition))
        {
            path.Clear();
            moveTarget = null;
            digOnArrival = false;
            trackingPress = false;
            following = false;
            return;
        }
        if (Input.GetMouseButtonDown(0))
        {
            if (IsPointerOverButton(Input.mousePosition)) return;
            trackingPress = true;
            following = false;
            pressedAt = Time.unscaledTime;
            pointerCell = null;
            HandlePointerCell(Input.mousePosition, true);
        }
        else if (trackingPress && Input.GetMouseButton(0))
        {
            if (Time.unscaledTime - pressedAt < holdDelay) return;
            following = true;
            digOnArrival = false;
            HandlePointerCell(Input.mousePosition, false);
        }
        else if (trackingPress)
        {
            if (following)
            {
                path.Clear();
                moveTarget = null;
            }
            trackingPress = false;
            following = false;
        }
    }

    private bool IsPointerOverButton(Vector2 position)
    {
        if (board && board.Panels != null && board.Panels.BlocksGuideWorldPointer(position)) return true;
        var eventSystem = EventSystem.current;
        if (!eventSystem) return false;

        pointerHits.Clear();
        eventSystem.RaycastAll(new PointerEventData(eventSystem) { position = position }, pointerHits);
        return pointerHits.Count > 0 && (pointerHits[0].gameObject.GetComponentInParent<Button>() != null ||
            pointerHits[0].gameObject.GetComponentInParent<ForestPad>() != null ||
            pointerHits[0].gameObject.GetComponentInParent<GuideSpotlight>() != null);
    }

    private void HandlePointerCell(Vector3 screenPosition, bool click)
    {
        if (inputCamera == null)
            return;

        var plane = new Plane(Vector3.forward, transform.position);
        Ray ray = inputCamera.ScreenPointToRay(screenPosition);
        if (!plane.Raycast(ray, out float distance))
            return;

        Vector2Int requestedCell = WorldToCell(ray.GetPoint(distance));
        if (!level.ContainsCell(requestedCell))
        {
            if (!click && pointerCell.HasValue)
            {
                path.Clear();
                moveTarget = null;
                pointerCell = null;
            }
            return;
        }

        if (!click && pointerCell == requestedCell) return;
        pointerCell = requestedCell;

        if (moveTarget == requestedCell)
        {
            digOnArrival = click;
            return;
        }

        moveTarget = requestedCell;
        digOnArrival = click && requestedCell == WorldToCell(transform.position);

        if (digOnArrival && movingToStep && requestedCell == cell)
        {
            // 还在出发格内，沿当前线段返回格中心后挖掘。
            cell = stepCell;
            stepCell = requestedCell;
            facing = stepCell - cell;
            path.Clear();
            return;
        }

        // 改变目的地时先走完当前格，避免角色在两格之间突然转向并斜穿障碍。
        Vector2Int start = movingToStep ? stepCell : cell;
        List<Vector2Int> newPath = FindPathToClosestReachable(start, requestedCell);
        if (newPath.Count > 0)
            CancelShovelAction();
        path.Clear();
        for (int i = 0; i < newPath.Count; i++)
            path.Enqueue(newPath[i]);
    }

    private List<Vector2Int> FindPathToClosestReachable(Vector2Int start, Vector2Int requested)
    {
        var frontier = new Queue<Vector2Int>();
        var parent = new Dictionary<Vector2Int, Vector2Int>();
        var distanceFromStart = new Dictionary<Vector2Int, int>();
        frontier.Enqueue(start);
        parent[start] = start;
        distanceFromStart[start] = 0;

        Vector2Int best = start;
        int bestTargetDistance = SquaredDistance(start, requested);
        int bestPathDistance = 0;

        while (frontier.Count > 0)
        {
            Vector2Int current = frontier.Dequeue();
            int targetDistance = SquaredDistance(current, requested);
            int pathDistance = distanceFromStart[current];
            if (targetDistance < bestTargetDistance ||
                (targetDistance == bestTargetDistance && pathDistance < bestPathDistance))
            {
                best = current;
                bestTargetDistance = targetDistance;
                bestPathDistance = pathDistance;
            }

            if (current == requested)
            {
                best = current;
                break;
            }

            for (int i = 0; i < Directions.Length; i++)
            {
                Vector2Int next = current + Directions[i];
                if (parent.ContainsKey(next) || !level.HasPassage(current, next) || !level.IsCellWalkable(next))
                    continue;

                parent[next] = current;
                distanceFromStart[next] = pathDistance + 1;
                frontier.Enqueue(next);
            }
        }

        var result = new List<Vector2Int>();
        while (best != start)
        {
            result.Add(best);
            best = parent[best];
        }
        result.Reverse();
        return result;
    }

    private void MoveAlongPath()
    {
        float remainingMovement = (moveSpeed + (Time.time < boostEndsAt ? bonusSpeed : 0f)) * cellSize * Time.deltaTime;
        while (remainingMovement > 0f)
        {
            if (!movingToStep)
            {
                if (path.Count == 0)
                    return;

                stepCell = path.Dequeue();
                if (guideRoute.Count > 0)
                {
                    int index = guideRoute.IndexOf(cell);
                    if (index < 0 || index + 1 >= guideRoute.Count || guideRoute[index + 1] != stepCell)
                    {
                        path.Clear();
                        moveTarget = null;
                        return;
                    }
                }
                movingToStep = true;
                facing = stepCell - cell;
            }

            Vector3 destination = CellCenter(stepCell);
            float distance = Vector3.Distance(transform.position, destination);
            transform.position = Vector3.MoveTowards(transform.position, destination, remainingMovement);
            LeaveScent(WorldToCell(transform.position));
            if (remainingMovement < distance)
                return;

            remainingMovement -= distance;
            cell = stepCell;
            movingToStep = false;
            if (guideStopCell.HasValue && guideStopCell.Value == cell)
            {
                guideStopCell = null;
                SetGuideMovementLocked(true);
                return;
            }
        }
    }

    private void PlayAnimation(string action)
    {
        if (action != "Dig" && facing == animatedFacing && action == animatedAction)
            return;

        animatedFacing = facing;
        animatedAction = action;
        if (action == "Dig")
        {
            digAnimationCycle = 0;
            NotifyDigAction();
        }

        string direction;
        if (facing.x < 0) direction = "L";
        else if (facing.x > 0) direction = "R";
        // 关卡行号向下递增。
        else if (facing.y > 0) direction = "D";
        else direction = "T";

        animatedState = Animator.StringToHash($"Base Layer.Adventurer{action}-{direction}");
        animator.Play(animatedState, 0, 0f);
    }

    private void NotifyDigAction()
    {
        lastDigCell = cell;
        LastDigPosition = CellCenter(cell);
        DigRevision++;
    }

    private Vector2Int WorldToCell(Vector3 position)
    {
        return new Vector2Int(Mathf.RoundToInt((position.x - gridOrigin.x) / cellSize),
            Mathf.RoundToInt((gridOrigin.y - position.y) / cellSize));
    }

    private Vector3 CellCenter(Vector2Int coordinate)
    {
        return new Vector3(gridOrigin.x + coordinate.x * cellSize,
            gridOrigin.y - coordinate.y * cellSize, transform.position.z);
    }

    private static int SquaredDistance(Vector2Int a, Vector2Int b)
    {
        int x = a.x - b.x;
        int y = a.y - b.y;
        return x * x + y * y;
    }
}
