using System;
using UnityEngine;
using UnityEngine.EventSystems;

// 누름/뗌/올림을 받는 간단한 입력 컴포넌트. (과일 꾹 누르기, 구역 클릭, 미니게임 클릭, 메뉴 선택)
public class OnaipClickable : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerEnterHandler
{
    public Action onDown;
    public Action onUp;
    public Action onEnter;
    public Action onExit;
    bool pressed;

    public void OnPointerDown(PointerEventData e) { pressed = true; onDown?.Invoke(); }
    public void OnPointerUp(PointerEventData e) { if (!pressed) return; pressed = false; onUp?.Invoke(); }
    public void OnPointerExit(PointerEventData e) { onExit?.Invoke(); if (!pressed) return; pressed = false; onUp?.Invoke(); }
    public void OnPointerEnter(PointerEventData e) { onEnter?.Invoke(); }
}
