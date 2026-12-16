using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit.UI;

// An invisible area on the menu canvas that you can point at, with a controller ray, a hand or the mouse.
// It only remembers what happens to it: GooMenu (options and volume sliders) and MenuWindow (the grab bar)
// look at it every frame.
public class MenuHitArea : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    public bool hovered;              // something is pointing at it
    public bool clicked;              // pressed and let go while still pointing at it (whoever uses it sets it back to false)
    public PointerEventData holder;   // the pointer that's holding it down right now (null = nobody)

    int pointers;   // two hands can point at it at the same time

    public void OnPointerEnter(PointerEventData eventData)
    {
        pointers++;
        hovered = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        pointers--;
        if (pointers <= 0)
        {
            pointers = 0;
            hovered = false;
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        holder = eventData;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData != holder) return;
        holder = null;
        // Only a click if you're still pointing at it (a ray that slid off into nothing still counts while it's hovered).
        GameObject over = eventData.pointerCurrentRaycast.gameObject;
        if (over == gameObject || (over == null && hovered)) clicked = true;
    }

    void OnDisable()
    {
        pointers = 0;
        hovered = false;
        clicked = false;
        holder = null;
    }

    // The ray of the pointer that's holding this area: from the controller, or from the camera through the mouse.
    public bool GetRay(out Vector3 from, out Vector3 direction)
    {
        from = Vector3.zero;
        direction = Vector3.forward;
        if (holder == null) return false;

        TrackedDeviceEventData controller = holder as TrackedDeviceEventData;
        if (controller != null && controller.rayPoints != null && controller.rayPoints.Count >= 2)
        {
            from = controller.rayPoints[0];
            direction = (controller.rayPoints[1] - controller.rayPoints[0]).normalized;
            return true;
        }

        Camera cam = holder.pressEventCamera;
        if (cam == null) cam = Camera.main;
        if (cam == null) return false;
        Ray ray = cam.ScreenPointToRay(holder.position);
        from = ray.origin;
        direction = ray.direction;
        return true;
    }
}
