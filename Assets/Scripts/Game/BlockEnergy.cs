using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// 沿用 Routes 的体力节点，恢复和扣费仍由游戏管理器统一处理。
internal sealed class BlockEnergy
{
    private readonly Text amount, maximum, countdown;

    internal BlockEnergy(Transform root, UnityAction onClick, UnityAction onAdd)
    {
        amount = root.Find("text/text").GetComponent<Text>();
        maximum = root.Find("text/max").GetComponent<Text>();
        countdown = root.Find("cd").GetComponent<Text>();
        root.GetComponent<Button>().onClick.AddListener(onClick);
        var add = root.Find("add");
        var image = add.GetComponent<Image>();
        image.raycastTarget = true;
        var button = add.GetComponent<Button>();
        if (!button) button = add.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(onAdd);
    }

    internal void Refresh(int value, int max, int seconds)
    {
        amount.text = value.ToString();
        maximum.text = max.ToString();
        countdown.gameObject.SetActive(value < max);
        if (value < max) countdown.text = Langs.Countdown(seconds);
    }
}
