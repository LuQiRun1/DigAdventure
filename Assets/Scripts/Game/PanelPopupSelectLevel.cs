using UnityEngine;
using UnityEngine.UI;

public sealed class PanelPopupSelectLevel : PanelBase
{
    private Button[] slots;
    private Button previous, next;
    private RectTransform window;
    private int page;
    private DigAdventureGameManager Game => Hub.Game;

    protected override void OnInit()
    {
        window = (RectTransform)transform.Find("Window");
        window.Find("TitleText").GetComponent<Text>().text = Langs.SelectTitle;
        window.Find("CloseButton").GetComponent<Button>().onClick.AddListener(Close);
        previous = window.Find("PreviousPageButton").GetComponent<Button>();
        next = window.Find("NextPageButton").GetComponent<Button>();
        previous.GetComponentInChildren<Text>().text = Langs.Previous;
        next.GetComponentInChildren<Text>().text = Langs.Next;
        previous.onClick.AddListener(() => ShowPage(page - 1));
        next.onClick.AddListener(() => ShowPage(page + 1));
        slots = window.Find("LevelGrid").GetComponentsInChildren<Button>(true);
        for (int i = 0; i < slots.Length; i++)
        {
            int slot = i;
            slots[i].onClick.AddListener(() =>
            {
                Game.SelectLevel(Game.Levels[page * slots.Length + slot]);
                Close();
            });
        }
    }

    protected override void OnShow()
    {
        int index = 0;
        while (index < Game.Levels.Count && Game.Levels[index] != Game.SelectedLevel) index++;
        ShowPage(index / slots.Length);
    }

    private void ShowPage(int value)
    {
        page = value;
        int first = page * slots.Length;
        int rows = Mathf.CeilToInt(Mathf.Min(slots.Length, Game.Levels.Count) / 3f);
        float height = 240f + rows * 160f + (Game.Levels.Count > slots.Length ? 140f : 0f);
        window.sizeDelta = new Vector2(window.sizeDelta.x, height);
        previous.gameObject.SetActive(page > 0);
        next.gameObject.SetActive(first + slots.Length < Game.Levels.Count);
        for (int i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            slot.gameObject.SetActive(first + i < Game.Levels.Count);
            if (!slot.gameObject.activeSelf) continue;
            int id = Game.Levels[first + i];
            slot.GetComponentInChildren<Text>().text = Langs.Level(id);
            bool selected = id == Game.SelectedLevel;
            slot.image.color = selected ? Color.white : new Color(1f, 0.94f, 0.82f);
            slot.transform.Find("SelectionIndicator").gameObject.SetActive(selected);
        }
    }
}
