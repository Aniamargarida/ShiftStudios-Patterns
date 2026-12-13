using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// The invisible grab area over the bar under the menu window. Point at it and hold the trigger (or the mouse button)
/// to move the window; <see cref="MenuWindow"/> does the moving.
/// </summary>
public class MenuWindowBar : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    [HideInInspector] public MenuWindow window;

    public void OnPointerEnter(PointerEventData eventData) { if (window != null) window.BarHovered(true); }
    public void OnPointerExit(PointerEventData eventData) { if (window != null) window.BarHovered(false); }
    public void OnPointerDown(PointerEventData eventData) { if (window != null) window.BarPressed(eventData); }
    public void OnPointerUp(PointerEventData eventData) { if (window != null) window.BarReleased(eventData); }
}
