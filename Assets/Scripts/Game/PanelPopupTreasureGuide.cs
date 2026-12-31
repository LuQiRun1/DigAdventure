using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 首关引导使用真实角色操作和真实宝箱，不改写关卡。
public sealed class PanelPopupTreasureGuide : PanelBase
{
    [SerializeField, Tooltip("教程图集中的手指，用于提示摇杆拖动与挖掘操作。")]
    private Sprite handSprite;
    [SerializeField, Tooltip("点击操作使用的逐帧手指动画预制体。")]
    private GameObject clickHandPrefab;
    [SerializeField, Tooltip("指向距离提示的动画箭头预制体。")]
    private GameObject attentionArrowPrefab;
    [SerializeField, Tooltip("移动目标格的地面高亮。")] private Sprite targetSprite;
    [SerializeField, Min(0f), Tooltip("目标框亮线中心距素材边缘的像素数，用于将亮线对齐格子边缘。")]
    private float targetBorderInsetPixels = 27f;
    [SerializeField, Tooltip("教程方向箭头。")] private Sprite arrowSprite;
    internal Sprite RouteArrowSprite => arrowSprite;
    [SerializeField, Tooltip("路线终点闪烁的金色星光。")]
    private Sprite routeSparkleSprite;
    [SerializeField, Tooltip("挖掘提示中的铲子图标。")] private Sprite shovelSprite;
    [SerializeField, Tooltip("摇杆操作提示的圆环。")] private Sprite actionRingSprite;
    [SerializeField, Tooltip("教程文字面板的花朵装饰。")] private Sprite flowerSprite;
    [SerializeField, Tooltip("挖掘深度标签的背景。")] private Sprite depthBackground;
    [SerializeField, Tooltip("已完成步骤的勾号。")] private Sprite checkSprite;
    [SerializeField, Tooltip("按深度 1 到 5 排列的坑洞图标，超过 5 层沿用最后一张。")]
    private Sprite[] depthSprites;
    [SerializeField, Tooltip("首关引导的圆角镂空遮罩 Shader。")]
    private Shader spotlightShader;
    [SerializeField, Range(0f, 1f), Tooltip("高亮范围外黑色遮罩的不透明度。")]
    private float shadeAlpha = .72f;
    [SerializeField, Min(0f), Tooltip("高亮圆角矩形的半径，单位为画布坐标。")]
    private float shadeCornerRadius = 90f;
    [SerializeField, Min(0f), Tooltip("高亮区域向外渐暗的距离，单位为画布坐标。")]
    private float shadeFeather = 80f;
    [SerializeField, Tooltip("引导期间拦截高亮区域外的点击。未装备铲子时暂时关闭限制。")]
    private bool restrictOutsideSpotlights = true;
    private Text title, description, stepLabel;
    private readonly Transform[] stepCards = new Transform[8];
    private AdventurerView player;
    private Vector2Int target;
    private Vector2Int guideChest;
    private Vector2Int pastChest;
    private Vector2Int chestApproach;
    private bool hasTreasurePlan;
    private readonly List<Vector2Int> guidePath = new List<Vector2Int>();
    private readonly List<Vector2Int> spotlightPath = new List<Vector2Int>();
    private readonly List<RectTransform> routeArrows = new List<RectTransform>();
    private readonly List<RectTransform> routeSparkles = new List<RectTransform>();
    private readonly List<Rect> pathRegions = new List<Rect>();
    private Vector2Int lastHintCell;
    private Vector2Int hintDirection;
    private bool hasTarget;
    private RectTransform hand, marker, arrow, actionRing;
    private RectTransform destinationPulse;
    private RectTransform clickHand;
    private RectTransform attentionArrow;
    private GameObject depthPanel;
    private Image depthIcon;
    private Text depthLabel;
    private GameObject completedMark;
    private GuideSpotlight spotlight;
    private readonly Rect[] spotlightRegions = new Rect[4];
    private RectTransform pad;
    private Transform padParent;
    private int padSibling;
    private Vector2 padAnchorMin, padAnchorMax, padPivot, padSize, padPosition;
    private Quaternion padRotation;
    private Vector3 padScale;
    private Canvas canvas;
    private int initialDig;
    private int step;
    private bool hadShovel;
    private int observedDig;
    private int observedScan;
    private int? previousDistance;
    private string comparison;
    private Vector2Int lastDepthCell;
    private float depthHintUntil;
    private bool legendIntroduced;
    private float legendArrowElapsed;
    private bool legendClickReady;
    private int afterLegendStep;
    private float completionVisibleSeconds;

    protected override void OnInit()
    {
        canvas = GetComponentInParent<Canvas>().rootCanvas;
        var shade = new GameObject("TutorialShade", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage), typeof(GuideSpotlight));
        shade.layer = gameObject.layer;
        var shadeRect = (RectTransform)shade.transform;
        shadeRect.SetParent(transform, false);
        shadeRect.anchorMin = Vector2.zero;
        shadeRect.anchorMax = Vector2.one;
        shadeRect.offsetMin = shadeRect.offsetMax = Vector2.zero;
        shadeRect.SetAsFirstSibling();
        spotlight = shade.GetComponent<GuideSpotlight>();
        spotlight.Initialize(spotlightShader);
        spotlight.Configure(shadeAlpha, shadeCornerRadius, shadeFeather);
        spotlight.SetRestrictInput(restrictOutsideSpotlights);
        marker = CreateIndicator("目标格", targetSprite, Color.white);
        marker.GetComponent<Image>().type = Image.Type.Simple;
        destinationPulse = CreateIndicator("目标格扩散", targetSprite, Color.white);
        for (int i = 0; i < 3; i++) routeSparkles.Add(CreateIndicator("终点星光", routeSparkleSprite, Color.white));
        arrow = CreateIndicator("方向提示", arrowSprite, Color.white);
        arrow.sizeDelta = new Vector2(75f, 62f);
        actionRing = CreateIndicator("操作圆环", actionRingSprite, Color.white);
        actionRing.sizeDelta = new Vector2(230f, 230f);
        if (clickHandPrefab)
        {
            hand = Instantiate(clickHandPrefab, transform, false).GetComponent<RectTransform>();
            hand.name = "手指引导";
            hand.sizeDelta = new Vector2(145f, 140f);
            var animation = hand.GetComponent<GuideClickAnimation>();
            if (animation) animation.Animate = false;
            hand.gameObject.SetActive(false);
            clickHand = Instantiate(clickHandPrefab, transform, false).GetComponent<RectTransform>();
            clickHand.name = "点击手指引导";
            clickHand.sizeDelta = new Vector2(145f, 140f);
            clickHand.gameObject.SetActive(false);
        }
        else
        {
            hand = CreateIndicator("手指引导", handSprite, Color.white);
            hand.sizeDelta = new Vector2(145f, 140f);
        }
        if (attentionArrowPrefab)
        {
            attentionArrow = Instantiate(attentionArrowPrefab, transform, false).GetComponent<RectTransform>();
            attentionArrow.name = "距离提示箭头";
            attentionArrow.sizeDelta = new Vector2(100f, 100f);
            attentionArrow.gameObject.SetActive(false);
        }
        title = transform.Find("Card/Title").GetComponent<Text>();
        description = transform.Find("Card/Description").GetComponent<Text>();
        stepLabel = transform.Find("Card/Step").GetComponent<Text>();
        for (int i = 0; i < stepCards.Length; i++) stepCards[i] = transform.Find("Step_" + i);
        BuildDetails();
        transform.Find("Legend/Text").GetComponent<Text>().text = Langs.GuideLegend;
        transform.Find("Close/Text").GetComponent<Text>().text = Langs.GuideClose;
        transform.Find("Legend").GetComponent<Button>().onClick.AddListener(OpenLegend);
        transform.Find("Close").GetComponent<Button>().onClick.AddListener(Close);
    }

    internal void Begin(AdventurerView adventurer)
    {
        player = adventurer;
        initialDig = player.DigLayerRevision;
        observedDig = initialDig;
        observedScan = player.ScanRevision;
        previousDistance = null;
        comparison = null;
        depthHintUntil = 0f;
        legendIntroduced = false;
        legendArrowElapsed = 0f;
        legendClickReady = false;
        completionVisibleSeconds = 0f;
        step = 0;
        hasTreasurePlan = player.TryGuideTreasurePlan(player.CurrentCell, out var firstTarget, out guideChest);
        if (hasTreasurePlan) SetTarget(firstTarget);
        else ChooseTarget(3);
        if (!hasTarget) step = 1;
        player.SetGuideMovementLocked(step == 1);
        hadShovel = player.HasShovel;
        Refresh();
        ShowPanel();
        LiftPad();
    }

    private void OpenLegend()
    {
        if (step == 7 && !legendClickReady) return;
        if (Hub.Adventurer) Hub.Adventurer.CancelShovelAction();
        var legend = GetPanel(ViewManager.TreasureLegend);
        if (legend) legend.ShowFromTutorial(step == 7 ? (System.Action)ContinueAfterLegend : null,
            step == 7 ? previousDistance : null, step == 7 ? clickHandPrefab : null,
            step == 7 ? attentionArrowPrefab : null);
    }

    private void ContinueAfterLegend()
    {
        if (!player || step != 7) return;
        legendIntroduced = true;
        step = afterLegendStep;
        if (step == 2) SetTarget(guideChest);
        player.SetGuideMovementLocked(step == 4);
        Refresh();
    }

    private void Update()
    {
        if (!player || !player.isActiveAndEnabled) { Close(); return; }
        if (step == 5 && !Hub.HasPopup && Time.timeScale > 0f)
        {
            completionVisibleSeconds += Time.unscaledDeltaTime;
            if (completionVisibleSeconds >= 3f) { Close(); return; }
        }
        if (step == 7 && !legendClickReady && !Hub.HasPopup && Time.timeScale > 0f)
        {
            legendArrowElapsed += Time.unscaledDeltaTime;
            if (legendArrowElapsed >= 3f)
            {
                legendClickReady = true;
                Refresh();
            }
        }
        if (hadShovel != player.HasShovel) { hadShovel = player.HasShovel; Refresh(); }
        if (player.DigLayerRevision != observedDig)
        {
            observedDig = player.DigLayerRevision;
            lastDepthCell = player.CurrentCell;
            depthHintUntil = Time.unscaledTime + 1.5f;
            int? distance = player.NearestChestFromLastDig(true);
            comparison = Langs.GuideDistance(previousDistance, distance);
            previousDistance = distance;
            if (step >= 4) Refresh();
        }
        int next = step;
        if (step == 0 && hasTarget && player.CurrentCell == target && !player.IsMoving)
        {
            ClearDistanceTip();
            initialDig = player.DigLayerRevision;
            observedScan = player.ScanRevision;
            next = 1;
        }
        if (step == 1 && player.ScanRevision != observedScan)
        {
            observedScan = player.ScanRevision;
            previousDistance = player.LastScanDistance;
            comparison = Langs.GuideScanResult(null, previousDistance);
            if (hasTreasurePlan)
            {
                next = 2;
                if (NeedsLegend(player.LastScanDistance)) { afterLegendStep = 2; next = 7; }
                else SetTarget(guideChest);
            }
            else if (NeedsLegend(player.LastScanDistance)) { afterLegendStep = 6; next = 7; }
            else next = 6;
        }
        if (step == 2 && hasTarget && player.CurrentCell == target && !player.IsMoving)
        {
            ClearDistanceTip();
            observedScan = player.ScanRevision;
            next = 3;
        }
        if (step == 3 && player.ScanRevision != observedScan)
        {
            observedScan = player.ScanRevision;
            comparison = Langs.GuideScanResult(previousDistance, player.LastScanDistance);
            previousDistance = player.LastScanDistance;
            initialDig = player.DigLayerRevision;
            if (TrySetPastTarget()) next = 8;
            else next = 4;
        }
        if (step == 8 && hasTarget && player.CurrentCell == target && !player.IsMoving)
        {
            ClearDistanceTip();
            observedScan = player.ScanRevision;
            next = 9;
        }
        if (step == 9 && player.ScanRevision != observedScan)
        {
            observedScan = player.ScanRevision;
            previousDistance = player.LastScanDistance;
            SetTarget(guideChest);
            next = 10;
        }
        if (step == 10 && hasTarget && player.CurrentCell == target && !player.IsMoving)
            next = 4;
        if (step == 4 && player.LastDugChest.HasValue)
        {
            next = 5;
        }
        if (next != step)
        {
            step = next;
            if (step == 5) completionVisibleSeconds = 0f;
            if (step == 7)
            {
                legendArrowElapsed = 0f;
                legendClickReady = false;
            }
            if (step != 0 && step != 2 && step != 8 && step != 10) { player.SetGuideStopCell(null); player.SetGuideRoute(null); }
            player.SetGuideMovementLocked(step == 1 || step == 3 || step == 4 || step == 7 || step == 9);
            Refresh();
        }
        RefreshDepth();
    }

    private bool NeedsLegend(int? distance) => !legendIntroduced && distance.HasValue && distance.Value > 0 && distance.Value <= 9;

    private void Refresh()
    {
        stepLabel.text = step == 7 ? "2/5" : step >= 8 ? "4/5" : step >= 5 ? "✓" : (step + 1) + "/5";
        title.text = step == 7 ? Langs.GuideLegendLessonTitle : step == 5 ? Langs.GuideTitles[3] : step == 6 ? Langs.GuideTitles[2] :
            step == 1 || step == 3 ? Langs.GuideExploreTitle :
            step == 4 ? Langs.GuideTitles[1] : Langs.GuideTitles[step == 0 ? 0 : 2];
        completedMark.SetActive(false);
        stepLabel.gameObject.SetActive(step != 5);
        description.text = step == 8 ? Langs.GuideMovePast : step == 9 ? Langs.GuideScanPast : step == 10 ? Langs.GuideReturn : step == 7 ? (legendClickReady ? "点击图例，查看探宝步数的计算方式" : "观察角色头顶的感叹号，了解附近宝箱的探宝步数") : !player.HasShovel && step < 5 ? Langs.GuideNeedShovel :
            step == 1 || step == 3 ? Langs.GuideExplorePrompt :
            step == 0 ? Langs.GuideMoveTarget :
            step == 2 ? Langs.GuideMoveWithResult(comparison) :
            step == 4 ? Langs.GuideDeepDig :
            step == 6 ? Langs.GuideNoTarget : Langs.GuideFinished;
    }

    internal bool HandlePadTap()
    {
        if (step == 1 || step == 3 || step == 9) { player.TryStartScan(); return true; }
        return step == 0 || step == 2 || step == 4 || step == 7 || step == 8 || step == 10;
    }

    internal bool BlockPadHold => step < 4 || step == 7 || step >= 8;
    internal bool BlockDig => step < 4 || step == 7 || step >= 8;

    #region 手指与目标格引导
    private void BuildDetails()
    {
        var card = (RectTransform)transform.Find("Card");
        var flower = CreateIndicator("教程花朵", flowerSprite, Color.white);
        flower.SetParent(card, false);
        flower.anchoredPosition = new Vector2(404f, 77f);
        flower.sizeDelta = new Vector2(150f, 100f);
        flower.gameObject.SetActive(flowerSprite);
        var check = CreateIndicator("完成标记", checkSprite, Color.white);
        check.SetParent(card, false);
        check.anchoredPosition = new Vector2(-366f, 0f);
        check.sizeDelta = new Vector2(82f, 78f);
        completedMark = check.gameObject;
        var panel = CreateIndicator("挖掘深度", depthBackground, Color.white);
        panel.SetParent(transform, false);
        panel.anchoredPosition = new Vector2(0f, 315f);
        panel.sizeDelta = new Vector2(340f, 92f);
        depthPanel = panel.gameObject;
        var icon = CreateIndicator("坑洞", null, Color.white);
        icon.SetParent(panel, false);
        icon.anchoredPosition = new Vector2(-119f, 0f);
        icon.sizeDelta = new Vector2(76f, 70f);
        depthIcon = icon.GetComponent<Image>();
        var iconShovel = CreateIndicator("铲子", shovelSprite, Color.white);
        iconShovel.SetParent(panel, false);
        iconShovel.anchoredPosition = new Vector2(-119f, 0f);
        iconShovel.sizeDelta = new Vector2(63f, 63f);
        iconShovel.gameObject.SetActive(shovelSprite);
        var labelObject = new GameObject("深度文字", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        labelObject.layer = gameObject.layer;
        var labelRect = (RectTransform)labelObject.transform;
        labelRect.SetParent(panel, false);
        labelRect.anchoredPosition = new Vector2(30f, 0f);
        labelRect.sizeDelta = new Vector2(225f, 65f);
        depthLabel = labelObject.GetComponent<Text>();
        depthLabel.font = title.font;
        depthLabel.fontSize = 28;
        depthLabel.fontStyle = FontStyle.Bold;
        depthLabel.alignment = TextAnchor.MiddleCenter;
        depthLabel.color = new Color32(255, 242, 212, 255);
        depthLabel.raycastTarget = false;
    }

    private void RefreshDepth()
    {
        bool visible = player && !Hub.HasPopup &&
            (step == 4 ||
             (step == 5 && player.CurrentCell == lastDepthCell &&
              Time.unscaledTime < depthHintUntil));
        depthPanel.SetActive(visible);
        if (!visible) return;
        int depth = player.GuideDigDepth;
        depthLabel.text = Langs.GuideDepth(depth);
        bool hasDepth = depth > 0 && depthSprites != null && depthSprites.Length > 0;
        depthIcon.gameObject.SetActive(hasDepth);
        depthIcon.transform.parent.Find("铲子").gameObject.SetActive(!hasDepth && shovelSprite);
        if (hasDepth) depthIcon.sprite = depthSprites[Mathf.Min(depth - 1, depthSprites.Length - 1)];
    }

    private RectTransform CreateIndicator(string name, Sprite sprite, Color color)
    {
        var node = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        node.layer = gameObject.layer;
        var rect = (RectTransform)node.transform;
        rect.SetParent(transform, false);
        var image = node.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        node.SetActive(false);
        return rect;
    }

    private void ChooseTarget(int minimumSteps)
    {
        hasTarget = player.TryGuideMovementTarget(player.CurrentCell, minimumSteps, out target);
        if (hasTarget) player.TryGuidePath(player.CurrentCell, target, guidePath);
        spotlightPath.Clear();
        if (hasTarget) spotlightPath.AddRange(guidePath);
        player.SetGuideRoute(hasTarget ? guidePath : null);
        player.SetGuideStopCell(hasTarget ? (Vector2Int?)target : null);
        lastHintCell = new Vector2Int(int.MinValue, int.MinValue);
        hintDirection = Vector2Int.zero;
    }

    private void SetTarget(Vector2Int destination)
    {
        target = destination;
        hasTarget = player.TryGuidePath(player.CurrentCell, target, guidePath);
        if (hasTarget && destination == guideChest && guidePath.Count >= 2)
            chestApproach = guidePath[guidePath.Count - 2];
        spotlightPath.Clear();
        if (hasTarget) spotlightPath.AddRange(guidePath);
        player.SetGuideRoute(hasTarget ? guidePath : null);
        player.SetGuideStopCell(hasTarget ? (Vector2Int?)target : null);
        lastHintCell = new Vector2Int(int.MinValue, int.MinValue);
        hintDirection = Vector2Int.zero;
    }

    private bool TrySetPastTarget()
    {
        var direction = guideChest - chestApproach;
        if (Mathf.Abs(direction.x) + Mathf.Abs(direction.y) != 1) return false;
        int? here = player.GuideDistanceAt(guideChest);
        if (!here.HasValue) return false;
        var directions = new[] { direction, Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        foreach (var candidate in directions)
        {
            pastChest = guideChest + candidate;
            var path = new List<Vector2Int>();
            if (!player.TryGuidePath(guideChest, pastChest, path) || path.Count != 2 ||
                player.GuideDistanceAt(pastChest) != here + 1) continue;
            SetTarget(pastChest);
            return hasTarget;
        }
        return false;
    }

    private bool ScreenToLocal(Vector2 screen, out Vector2 local)
    {
        var uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        return RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screen, uiCamera, out local);
    }

    internal bool BlocksWorldPointer(Vector2 screenPosition)
    {
        if (!spotlight || !spotlight.gameObject.activeInHierarchy) return false;
        var uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        return spotlight.IsRaycastLocationValid(screenPosition, uiCamera);
    }

    private void LateUpdate()
    {
        bool movingStep = step == 0 || step == 2 || step == 8 || step == 10;
        bool show = player && player.isActiveAndEnabled && !Hub.HasPopup && (step < 5 || step == 7 || step >= 8);
        spotlight.gameObject.SetActive(show);
        marker.gameObject.SetActive(show && movingStep && hasTarget);
        destinationPulse.gameObject.SetActive(show && movingStep && hasTarget && targetSprite);
        foreach (var sparkle in routeSparkles) sparkle.gameObject.SetActive(show && movingStep && hasTarget && routeSparkleSprite);
        arrow.gameObject.SetActive(show && movingStep && hintDirection != Vector2Int.zero && !player.GuideIsMoving);
        actionRing.gameObject.SetActive(show && step != 7 && !movingStep && !player.GuideIsDigging && !player.GuideIsScanning && actionRingSprite);
        bool clicking = step == 1 || step == 3 || step == 7 || step == 9;
        bool showHand = show && (step != 7 || legendClickReady) && Hub.GuidePadCenter &&
            (movingStep ? !player.GuideIsMoving : !player.GuideIsDigging && !player.GuideIsScanning);
        hand.gameObject.SetActive(showHand && (clickHandPrefab || handSprite) && (!clicking || !clickHand));
        if (clickHand) clickHand.gameObject.SetActive(showHand && clicking);
        var activeHand = clicking && clickHand ? clickHand : hand;
        if (attentionArrow && (!show || step != 7 || legendClickReady))
            attentionArrow.gameObject.SetActive(false);
        if (!show) { foreach (var item in routeArrows) item.gameObject.SetActive(false); return; }
        if (movingStep && hasTarget && player.CurrentCell != lastHintCell)
        {
            lastHintCell = player.CurrentCell;
            int routeIndex = guidePath.IndexOf(lastHintCell);
            if (routeIndex > 0) guidePath.RemoveRange(0, routeIndex);
            hintDirection = routeIndex >= 0 && guidePath.Count > 1 ? guidePath[1] - lastHintCell : Vector2Int.zero;
            arrow.gameObject.SetActive(show && hintDirection != Vector2Int.zero && !player.GuideIsMoving);
        }
        var camera = Camera.main;
        UpdateRouteArrows(camera, show && movingStep && hasTarget);
        UpdateSpotlight(camera);
        if (camera &&
            ScreenToLocal(camera.WorldToScreenPoint(player.GuideCellCenter(player.CurrentCell)), out var cellCenter) &&
            ScreenToLocal(camera.WorldToScreenPoint(player.GuideCellCenter(player.CurrentCell) +
                Vector3.right * player.GuideCellSize), out var cellEdge))
        {
            float handSize = Mathf.Abs(cellEdge.x - cellCenter.x) * 2f;
            if (handSize > 0f)
            {
                hand.sizeDelta = Vector2.one * handSize;
                if (clickHand) clickHand.sizeDelta = Vector2.one * handSize;
            }
        }
        if (marker.gameObject.activeSelf && camera &&
            ScreenToLocal(camera.WorldToScreenPoint(player.GuideCellCenter(target)), out var targetPoint) &&
            ScreenToLocal(camera.WorldToScreenPoint(player.GuideCellCenter(target) + Vector3.right * player.GuideCellSize), out var nextPoint))
        {
            marker.anchoredPosition = targetPoint;
            float cellWidth = Mathf.Abs(nextPoint.x - targetPoint.x);
            // Simple 模式下图片的光晕也占据尺寸。以亮线中心为基准放大，
            // 使亮线对齐格子边缘，同时保留格子外侧的光晕。
            float spriteWidth = targetSprite ? targetSprite.rect.width : 0f;
            float borderInset = Mathf.Clamp(targetBorderInsetPixels, 0f, spriteWidth * .49f);
            float frameWidth = spriteWidth - borderInset * 2f;
            marker.sizeDelta = Vector2.one * (frameWidth > 0f ? cellWidth * spriteWidth / frameWidth : cellWidth);
            UpdateDestinationEffect(targetPoint, cellWidth);
        }
        var uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        if (step == 7)
        {
            var tips = GetPanelIfLoaded(ViewManager.DigTips);
            if (!legendClickReady && attentionArrow && tips && tips.TryGetMarkScreenPosition(out var markPoint) && ScreenToLocal(markPoint, out var localMark))
            {
                attentionArrow.gameObject.SetActive(true);
                attentionArrow.anchoredPosition = localMark + new Vector2(0f, 40f);
                attentionArrow.localRotation = Quaternion.identity;
            }
            else if (attentionArrow) attentionArrow.gameObject.SetActive(false);
            Vector2 legendPoint = RectTransformUtility.WorldToScreenPoint(uiCamera, transform.Find("Legend").position);
            if (legendClickReady && activeHand.gameObject.activeSelf && ScreenToLocal(legendPoint, out var localLegend))
                activeHand.anchoredPosition = localLegend + new Vector2(55f, -35f);
            return;
        }
        if (!activeHand.gameObject.activeSelf) return;
        Vector2 padPoint = RectTransformUtility.WorldToScreenPoint(uiCamera, Hub.GuidePadCenter.position);
        if (!ScreenToLocal(padPoint, out var localPad)) return;
        float pulse = .5f - .5f * Mathf.Cos(Time.unscaledTime * 4f);
        Vector2 direction = movingStep ? new Vector2(hintDirection.x, -hintDirection.y) : Vector2.zero;
        actionRing.anchoredPosition = localPad;
        arrow.anchoredPosition = localPad + direction * (145f + pulse * 15f);
        arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + 90f);
        float dragProgress = Mathf.Repeat(Time.unscaledTime / 1.2f, 1f);
        activeHand.anchoredPosition = localPad + new Vector2(45f, -48f) +
            direction * (18f + dragProgress * 55f);
        activeHand.localScale = Vector3.one;
    }

    protected override void OnHide()
    {
        ClearDistanceTip();
        if (player)
        {
            player.SetGuideStopCell(null);
            player.SetGuideRoute(null);
            player.SetGuideMovementLocked(false);
        }
    }

    private void ClearDistanceTip()
    {
        var tips = GetPanelIfLoaded(ViewManager.DigTips);
        if (tips && tips.isActiveAndEnabled) tips.Close();
    }

    private void UpdateRouteArrows(Camera worldCamera, bool visible)
    {
        int count = visible && worldCamera && arrowSprite ? Mathf.Max(0, guidePath.Count - 1) : 0;
        while (routeArrows.Count < count) routeArrows.Add(CreateIndicator("路线箭头", arrowSprite, Color.white));
        for (int i = 0; i < routeArrows.Count; i++)
        {
            var indicator = routeArrows[i];
            indicator.gameObject.SetActive(i < count);
            if (i >= count) continue;
            Vector2Int direction = guidePath[i + 1] - guidePath[i];
            if (!ScreenToLocal(worldCamera.WorldToScreenPoint(player.GuideCellCenter(guidePath[i + 1])), out var point) ||
                !ScreenToLocal(worldCamera.WorldToScreenPoint(player.GuideCellCenter(guidePath[i + 1]) + Vector3.right * player.GuideCellSize), out var edge)) continue;
            float cellWidth = Mathf.Abs(edge.x - point.x);
            float phase = Mathf.Repeat(Time.unscaledTime - i * .2f, 1.6f);
            float pulse = phase < .4f ? Mathf.Sin(phase / .4f * Mathf.PI) : 0f;
            Vector2 forward = new Vector2(direction.x, -direction.y);
            indicator.anchoredPosition = point + forward * (cellWidth * .12f * pulse);
            indicator.sizeDelta = Vector2.one * cellWidth * .45f * (1f + .3f * pulse);
            indicator.GetComponent<Image>().color = Color.Lerp(new Color(1f, .85f, .55f, .65f), Color.white, pulse);
            indicator.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-direction.y, direction.x) * Mathf.Rad2Deg + 90f);
        }
    }

    private void UpdateDestinationEffect(Vector2 point, float cellWidth)
    {
        float phase = Mathf.Repeat(Time.unscaledTime - Mathf.Max(0, guidePath.Count - 2) * .2f, 1.6f);
        float expansion = Mathf.Clamp01(phase / .6f);
        destinationPulse.anchoredPosition = point;
        destinationPulse.sizeDelta = marker.sizeDelta * (1f + .35f * expansion);
        destinationPulse.GetComponent<Image>().color = new Color(1f, .85f, .35f, phase < .6f ? .65f * (1f - expansion) : 0f);
        for (int i = 0; i < routeSparkles.Count; i++)
        {
            var sparkle = routeSparkles[i];
            float twinkle = phase < .7f ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(phase / .7f)) : 0f;
            float angle = (45f + i * 120f) * Mathf.Deg2Rad;
            sparkle.anchoredPosition = point + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * cellWidth * (.55f + .2f * expansion);
            sparkle.sizeDelta = Vector2.one * cellWidth * (.23f + .12f * twinkle);
            sparkle.GetComponent<Image>().color = new Color(1f, 1f, 1f, twinkle);
        }
    }

    internal void RestorePadBeforeClose() => RestorePad();

    private void UpdateSpotlight(Camera worldCamera)
    {
        int count = 0;
        if (worldCamera && hasTarget &&
            ScreenToLocal(worldCamera.WorldToScreenPoint(player.GuideCellCenter(target)), out var position) &&
            ScreenToLocal(worldCamera.WorldToScreenPoint(player.GuideCellCenter(target) + Vector3.right * player.GuideCellSize), out var edge))
        {
            float cellWidth = Mathf.Abs(edge.x - position.x);
            pathRegions.Clear();
            if (spotlightPath.Count > 0)
            {
                foreach (var cell in spotlightPath)
                {
                    if (!ScreenToLocal(worldCamera.WorldToScreenPoint(player.GuideCellCenter(cell)), out var point)) continue;
                    var area = new Rect(point - Vector2.one * cellWidth * .65f, Vector2.one * cellWidth * 1.3f);
                    if (pathRegions.Count > 0)
                    {
                        var previous = pathRegions[pathRegions.Count - 1];
                        bool sameRow = Mathf.Abs(previous.center.y - area.center.y) < cellWidth * .1f;
                        bool sameColumn = Mathf.Abs(previous.center.x - area.center.x) < cellWidth * .1f;
                        if (sameRow || sameColumn)
                        {
                            pathRegions[pathRegions.Count - 1] = Union(previous, area);
                            continue;
                        }
                    }
                    pathRegions.Add(area);
                }
            }
            if (pathRegions.Count == 0)
                pathRegions.Add(new Rect(position - Vector2.one * cellWidth * .65f, Vector2.one * cellWidth * 1.3f));
            while (pathRegions.Count > spotlightRegions.Length)
            {
                int best = 0;
                float smallest = float.MaxValue;
                for (int i = 0; i < pathRegions.Count - 1; i++)
                {
                    var merged = Union(pathRegions[i], pathRegions[i + 1]);
                    float added = merged.width * merged.height - pathRegions[i].width * pathRegions[i].height -
                        pathRegions[i + 1].width * pathRegions[i + 1].height;
                    if (added >= smallest) continue;
                    smallest = added;
                    best = i;
                }
                pathRegions[best] = Union(pathRegions[best], pathRegions[best + 1]);
                pathRegions.RemoveAt(best + 1);
            }
            foreach (var area in pathRegions) spotlightRegions[count++] = area;
        }
        // 铲子意外丢弃时允许打开背包重新装备。
        spotlight.SetRestrictInput(restrictOutsideSpotlights && player.HasShovel);
        spotlight.SetRegions(spotlightRegions, count);
    }

    private static Rect Union(Rect a, Rect b) => Rect.MinMaxRect(
        Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin),
        Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));

    private void LiftPad()
    {
        pad = Hub.GuidePad;
        if (!pad || padParent) return;
        padParent = pad.parent;
        padSibling = pad.GetSiblingIndex();
        padAnchorMin = pad.anchorMin;
        padAnchorMax = pad.anchorMax;
        padPivot = pad.pivot;
        padSize = pad.sizeDelta;
        padPosition = pad.anchoredPosition;
        padRotation = pad.localRotation;
        padScale = pad.localScale;
        // 保持屏幕位置和尺寸，放在遮罩上方、文字和手指下方。
        pad.SetParent(transform, true);
        pad.SetSiblingIndex(1);
    }

    private void RestorePad()
    {
        if (!pad || !padParent) return;
        pad.SetParent(padParent, false);
        pad.SetSiblingIndex(padSibling);
        pad.anchorMin = padAnchorMin;
        pad.anchorMax = padAnchorMax;
        pad.pivot = padPivot;
        pad.sizeDelta = padSize;
        pad.anchoredPosition = padPosition;
        pad.localRotation = padRotation;
        pad.localScale = padScale;
        padParent = null;
        pad = null;
    }
    #endregion
}
