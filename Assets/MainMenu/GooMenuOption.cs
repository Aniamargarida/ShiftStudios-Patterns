using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// The clickable area of one main menu option (an invisible UI Image over its pill). Works with controller rays,
/// hand rays and finger pokes through the XR UI input, and with the mouse. Tells <see cref="GooMenu"/> when it's
/// hovered or picked. Picking happens on release of the press, as long as the pointer is still on the option (this
/// doesn't rely on UI "click" events, which a shaky ray can lose).
/// </summary>
public class GooMenuOption : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    [HideInInspector] public GooMenu menu;
    [HideInInspector] public int index;
    int hovering;   // several pointers (two hands) can hover at once
    PointerEventData presser;

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovering++;
        if (menu != null) menu.SetHovered(index, true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovering = Mathf.Max(0, hovering - 1);
        if (hovering == 0 && menu != null) menu.SetHovered(index, false);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        presser = eventData;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (presser != eventData) return;
        presser = null;
        // Still pointing at this option (a ray that slid off onto nothing still counts if this one was hovered).
        var over = eventData.pointerCurrentRaycast.gameObject;
        bool stillHere = over == null ? hovering > 0 : over == gameObject || over.transform.IsChildOf(transform);
        if (stillHere && menu != null) menu.Select(index);
    }

    void OnDisable()
    {
        hovering = 0;
        presser = null;
        if (menu != null) menu.SetHovered(index, false);
    }
}
