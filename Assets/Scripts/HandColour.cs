using UnityEngine;

// Gives the hands their own skin colour in this scene. Some scenes have strong colour grading or warm light (the
// eating area makes every colour much stronger), which turns the normal skin colour orange there. A colour picked
// for this scene makes the hands look the same as in the other scenes.
public class HandColour : MonoBehaviour
{
    [SerializeField] Renderer[] hands;
    // The normal skin colour is (0.86, 0.66, 0.53) (Hands_solid). It may go above 1 (HDR) to cancel out a strongly
    // coloured light, like the orange lamp at night.
    [SerializeField, ColorUsage(false, true)] Color colour = new Color(0.86f, 0.66f, 0.53f);

    void Start()
    {
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        foreach (Renderer hand in hands)
        {
            hand.GetPropertyBlock(block);
            block.SetColor("_BaseColor", colour);
            hand.SetPropertyBlock(block);
        }
    }
}
