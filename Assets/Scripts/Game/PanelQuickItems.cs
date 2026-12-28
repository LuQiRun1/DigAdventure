using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Consumable = ChestCatalog.Consumable;

// 弹窗常驻 FightUI，快捷格位于其下方的 BottomBar。只有选择道具期间拦截地图输入。
public sealed class PanelQuickItems : PanelBase
{
    [SerializeField, Min(0.15f), Tooltip("长按多少秒打开更换道具面板。")]
    private float holdSeconds = 0.45f;
    [SerializeField] private QuickItemButton[] slots;
    [SerializeField] private QuickItemButton[] choices;
    [SerializeField] private Sprite normalSlot, selectedSlot;
    [SerializeField] private RectTransform arrow, hand;
    [SerializeField] private Text title, empty;
    [SerializeField] private Button closeButton;

    private readonly List<Consumable> available = new List<Consumable>();
    private PanelPopupBackage backpack;
    private Consumable[] assigned;
    private int editing = -1;

    protected override void OnInit()
    {
        assigned = new Consumable[slots.Length];
        for (int i = 0; i < slots.Length; i++)
        {
            int index = i;
            slots[i].HoldSeconds = holdSeconds;
            slots[i].Held = () => OpenPicker(index);
            slots[i].onClick.AddListener(() => Tap(index));
        }
        for (int i = 0; i < choices.Length; i++)
        {
            int index = i;
            choices[i].onClick.AddListener(() => Choose(index));
            choices[i].Hover = show =>
            {
                hand.gameObject.SetActive(show);
                if (show) hand.anchoredPosition = choices[index].image.rectTransform.anchoredPosition + new Vector2(61, -76);
            };
        }
        GetComponent<Button>().onClick.AddListener(Close);
        closeButton.onClick.AddListener(Close);
    }

    internal void Bind(PanelPopupBackage pack)
    {
        backpack = pack;
        backpack.ContentsChanged += Refresh;
        backpack.GetConsumables(available);
        // 开局按携带顺序装入不同种类。后续拾取的道具由玩家点击加号添加。
        for (int i = 0; i < assigned.Length; i++)
            assigned[i] = i < available.Count ? available[i] : null;
        DrawSlots();
    }

    internal void Unbind()
    {
        if (gameObject.activeSelf) Close();
        if (backpack) backpack.ContentsChanged -= Refresh;
        backpack = null;
        available.Clear();
        Array.Clear(assigned, 0, assigned.Length);
    }

    private void Tap(int index)
    {
        if (!backpack || Hub.HasPopup) return;
        if (assigned[index] == null) OpenPicker(index);
        else if (!backpack.UseQuickItem(assigned[index])) Hub.Game.ShowToast("当前位置无法使用该道具");
    }

    private void OpenPicker(int index)
    {
        if (!backpack || Hub.HasPopup) return;
        editing = index;
        ShowPanel();
    }

    protected override void OnShow()
    {
        var point = arrow.anchoredPosition;
        point.x = arrow.parent.InverseTransformPoint(slots[editing].transform.position).x;
        arrow.anchoredPosition = point;
        Refresh();
    }

    protected override void OnHide()
    {
        hand.gameObject.SetActive(false);
        editing = -1;
        if (backpack) DrawSlots();
    }

    private void Choose(int index)
    {
        if (editing < 0 || index >= available.Count) return;
        // 同一物品只占一个快捷格。选中已放在其他格的道具时互换位置。
        var item = available[index];
        int previous = Array.IndexOf(assigned, item);
        if (previous >= 0) assigned[previous] = assigned[editing];
        assigned[editing] = item;
        Close();
    }

    private void Refresh()
    {
        backpack.GetConsumables(available);
        DrawSlots();
        if (editing < 0) return;
        title.text = assigned[editing] == null ? "添加道具" : "更换道具";
        empty.gameObject.SetActive(available.Count == 0);
        for (int i = 0; i < choices.Length; i++)
        {
            var item = i < available.Count ? available[i] : null;
            var button = choices[i];
            button.gameObject.SetActive(available.Count > 0);
            button.interactable = item != null;
            DrawIcon(button.transform, item);
        }
    }

    private void DrawSlots()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            int count = assigned[i] == null ? 0 : backpack.CountItem(assigned[i]);
            if (count == 0) assigned[i] = null;
            slot.image.sprite = i == editing ? selectedSlot : normalSlot;
            slot.transform.Find("Plus").gameObject.SetActive(count == 0);
            slot.transform.Find("Count").GetComponent<Text>().text = count > 0 ? count.ToString() : "";
            DrawIcon(slot.transform, assigned[i]);
        }
    }

    private static void DrawIcon(Transform parent, Consumable item)
    {
        var icon = parent.Find("Icon").GetComponent<Image>();
        icon.sprite = item?.PreviewSprite;
        icon.enabled = icon.sprite;
        icon.rectTransform.localScale = Vector3.one * (item is ChestCatalog.Bait ? 1f : 1.22f);
    }
}
