using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// The clickable area of one volume slider in the main menu (an invisible UI Image over its card). Point at it and
/// hold the trigger (or the mouse button) to drag the value; <see cref="GooMenu"/> does the rest.
/// </summary>
public class GooMenuSlider : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    [HideInInspector] public GooMenu menu;
    [HideInInspector] public int index;
    int hovering;

    public void OnPointerEnter(PointerEventData eventData) { hovering++; if (menu != null) menu.SetHovered(index, true); }
    public void OnPointerExit(PointerEventData eventData)
    {
        hovering = Mathf.Max(0, hovering - 1);
        if (hovering == 0 && menu != null) menu.SetHovered(index, false);
    }
    public void OnPointerDown(PointerEventData eventData) { if (menu != null) menu.SliderPressed(index, eventData); }
    public void OnPointerUp(PointerEventData eventData) { if (menu != null) menu.SliderReleased(index, eventData); }

    void OnDisable()
    {
        hovering = 0;
        if (menu != null) { menu.SetHovered(index, false); menu.SliderReleased(index, null); }
    }
}
