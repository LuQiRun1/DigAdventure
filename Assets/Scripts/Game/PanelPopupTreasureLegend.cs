using UnityEngine;
using UnityEngine.UI;

public sealed class PanelPopupTreasureLegend : PanelBase
{
    private float previousTimeScale;
    private Text backText;
    private System.Action tutorialReturn;
    private Text instruction;
    private readonly Outline[] highlights = new Outline[9];
    private RectTransform guideHand;
    private RectTransform guideArrow;
    private RectTransform backButton;
    private float tutorialShownAt;
    private bool tutorialGuidance;
    private Transform legendPage;
    private Transform[] pages;
    private Text titleText;
    protected override void OnInit()
    {
        var window = transform.Find("Window");
        legendPage = window.Find("探宝步数图例");
        pages = new[] { window.Find("移动与探宝"), legendPage, window.Find("挖掘与深度"),
            window.Find("背包与道具"), window.Find("寻宝与撤离") };
        backButton = (RectTransform)window.Find("Back");
        titleText = window.Find("Title").GetComponent<Text>();
        instruction = legendPage.Find("Instruction").GetComponent<Text>();
        instruction.text = Langs.GuideLegendInstruction;
        legendPage.Find("Limit").GetComponent<Text>().text = Langs.GuideLegendLimit;
        backText = window.Find("Back/Text").GetComponent<Text>();
        for (int i = 0; i < 3; i++)
            legendPage.Find("Value" + i).GetComponent<Text>().text = Langs.GuideLegendKey(i + 1);
        for (int i = 1; i <= 9; i++)
        {
            legendPage.Find("Distance" + i + "/Text").GetComponent<Text>().text = Langs.GuideLegendValue(i);
            var item = legendPage.Find("Distance" + i).GetComponent<Image>();
            highlights[i - 1] = item.gameObject.AddComponent<Outline>();
            highlights[i - 1].effectColor = new Color(1f, .86f, .15f, 1f);
            highlights[i - 1].effectDistance = new Vector2(7f, -7f);
            highlights[i - 1].enabled = false;
        }
        transform.Find("Window/Back").GetComponent<Button>().onClick.AddListener(Back);
        window.Find("关闭按钮").GetComponent<Button>().onClick.AddListener(Back);
    }

    internal void ShowFromTutorial(System.Action onReturn = null, int? distance = null, GameObject handPrefab = null,
        GameObject arrowPrefab = null)
    {
        if (isActiveAndEnabled) return;
        tutorialReturn = onReturn;
        tutorialGuidance = onReturn != null;
        SelectPage(1);
        SetExample(distance, handPrefab, arrowPrefab);
        backText.text = Langs.GuideLegendBack;
        ShowPanel();
    }

    internal void ShowFromTask()
    {
        if (isActiveAndEnabled) return;
        tutorialReturn = null;
        tutorialGuidance = false;
        SelectPage(1);
        SetExample(null, null, null);
        backText.text = Langs.GuideLegendBackToTask;
        ShowPanel();
    }

    internal void ShowFromGuide()
    {
        ShowPageFromGuide(1);
    }

    internal void ShowPageFromGuide(int page)
    {
        if (isActiveAndEnabled) return;
        tutorialReturn = null;
        tutorialGuidance = false;
        SelectPage(page);
        SetExample(null, null, null);
        backText.text = Langs.GuideLegendBackToGuide;
        ShowPanel();
    }

    private void SelectPage(int index)
    {
        if (index < 0 || index >= pages.Length) return;
        for (int i = 0; i < pages.Length; i++) pages[i].gameObject.SetActive(i == index);
        titleText.text = Langs.AdventureGuidePageTitles[index];
    }

    private void SetExample(int? distance, GameObject handPrefab, GameObject arrowPrefab)
    {
        int index = distance.HasValue && distance.Value >= 1 && distance.Value <= 9 ? distance.Value - 1 : -1;
        for (int i = 0; i < highlights.Length; i++) highlights[i].enabled = i == index;
        instruction.text = index >= 0 ? Langs.GuideLegendCurrentDistance(distance.Value) : Langs.GuideLegendInstruction;
        if (!guideHand && handPrefab)
        {
            guideHand = Instantiate(handPrefab, transform.Find("Window"), false).GetComponent<RectTransform>();
            guideHand.name = "当前距离指引";
        }
        if (guideHand) guideHand.gameObject.SetActive(false);
        if (!guideArrow && arrowPrefab)
        {
            guideArrow = Instantiate(arrowPrefab, transform.Find("Window"), false).GetComponent<RectTransform>();
            guideArrow.name = "当前距离箭头";
            guideArrow.sizeDelta = new Vector2(100f, 100f);
        }
        if (guideArrow)
        {
            guideArrow.gameObject.SetActive(index >= 0 && arrowPrefab && tutorialGuidance);
            if (index >= 0)
            {
                var target = (RectTransform)highlights[index].transform;
                guideArrow.anchoredPosition = target.anchoredPosition + new Vector2(0f, target.rect.height * .5f);
                guideArrow.SetAsLastSibling();
            }
        }
        if (!handPrefab || !guideHand) return;
        guideHand.SetAsLastSibling();
        var player = Hub.Adventurer;
        var camera = Camera.main;
        var parent = guideHand.parent as RectTransform;
        var canvas = GetComponentInParent<Canvas>().rootCanvas;
        var uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        if (player && camera && parent &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,
                camera.WorldToScreenPoint(player.GuideCellCenter(player.CurrentCell)), uiCamera, out var center) &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,
                camera.WorldToScreenPoint(player.GuideCellCenter(player.CurrentCell) +
                    Vector3.right * player.GuideCellSize), uiCamera, out var edge))
        {
            float size = Mathf.Abs(edge.x - center.x) * 2f;
            if (size > 0f) guideHand.sizeDelta = Vector2.one * size;
        }
    }

    protected override void OnShow()
    {
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        tutorialShownAt = Time.unscaledTime;
    }

    private void Update()
    {
        if (!tutorialGuidance || Time.unscaledTime - tutorialShownAt < 3f) return;
        tutorialGuidance = false;
        if (guideArrow) guideArrow.gameObject.SetActive(false);
        if (guideHand)
        {
            guideHand.gameObject.SetActive(true);
            guideHand.anchoredPosition = backButton.anchoredPosition + new Vector2(80f, -35f);
        }
    }

    private void Back()
    {
        var callback = tutorialReturn;
        tutorialReturn = null;
        Close();
        callback?.Invoke();
    }

    protected override void OnHide()
    {
        tutorialReturn = null;
        tutorialGuidance = false;
        if (guideArrow) guideArrow.gameObject.SetActive(false);
        if (guideHand) guideHand.gameObject.SetActive(false);
        Time.timeScale = previousTimeScale;
    }
}
