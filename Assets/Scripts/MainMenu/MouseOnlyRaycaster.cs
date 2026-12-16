using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

// Lets the mouse find the pause menu, for the XR simulator's point-and-click (it checks with the mouse what's under
// the cursor before it aims the hand there and pulls the trigger). The menu's normal raycaster only answers
// controller rays, so without this the simulator aimed past the menu and pressed grip instead.
// Controller rays are left to the normal raycaster.
public class MouseOnlyRaycaster : GraphicRaycaster
{
    public override void Raycast(PointerEventData eventData, List<RaycastResult> resultAppendList)
    {
        if (eventData is TrackedDeviceEventData) return;
        base.Raycast(eventData, resultAppendList);
    }
}
