using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class QuickItemButton : Button
{
    private Coroutine pending;
    private PointerEventData press;
    internal Action Held;
    internal Action<bool> Hover;
    internal float HoldSeconds;

    public override void OnPointerEnter(PointerEventData e)
    {
        base.OnPointerEnter(e);
        if (IsInteractable()) Hover?.Invoke(true);
    }

    public override void OnPointerDown(PointerEventData e)
    {
        base.OnPointerDown(e);
        if (!IsInteractable() || e.button != PointerEventData.InputButton.Left || press != null) return;
        Hover?.Invoke(true);
        if (Held == null) return;
        press = e;
        pending = StartCoroutine(WaitForHold());
    }

    private IEnumerator WaitForHold()
    {
        yield return new WaitForSecondsRealtime(HoldSeconds);
        pending = null;
        // 长按已打开道具选择，抬起手指时不能再使用道具。
        press.eligibleForClick = false;
        press = null;
        Held?.Invoke();
    }

    public override void OnPointerUp(PointerEventData e)
    {
        if (press == e) CancelHold();
        base.OnPointerUp(e);
    }

    public override void OnPointerExit(PointerEventData e)
    {
        Hover?.Invoke(false);
        if (press == e)
        {
            press.eligibleForClick = false;
            CancelHold();
        }
        base.OnPointerExit(e);
    }

    protected override void OnDisable()
    {
        CancelHold();
        base.OnDisable();
    }

    private void CancelHold()
    {
        if (pending != null) StopCoroutine(pending);
        pending = null;
        press = null;
    }
}
