using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

// The coffee maker and its little sequence (from VR_Development_3-interactions, M1, without the plug):
// cup under the spout, press brew, wait for the cup to fill, pick it up, drink. Handles the wrong actions
// (brewing without a cup, brewing into a full cup, taking the cup away too early, spilling it all).
public class CoffeeMoment : MonoBehaviour
{
    [Header("Machine")]
    [SerializeField] Renderer brewLight;      // glows while brewing (the brew button)
    [SerializeField] Renderer trayRing;       // optional: turns green while a cup is on the tray
    [SerializeField] GameObject stream;       // the coffee running out of the spout
    [SerializeField] Transform puddle;        // grows on the tray when it brews without a cup
    [SerializeField] float puddleMaxSize = 0.085f;
    [SerializeField] float pourTime = 3.5f;
    [SerializeField] Color brewColor = new Color(1f, 0.8f, 0.2f);

    [Header("Sounds")]
    [SerializeField] AudioSource pourSound;

    bool cupPlaced, brewPressed, cupFull, finished;

    Cup activeCup;
    bool brewing;
    float brewTimer, spilled;

    public void CupPlaced(SelectEnterEventArgs args)
    {
        Cup cup = args.interactableObject.transform.GetComponent<Cup>();
        if (cup == null) return;
        activeCup = cup;
        cupPlaced = true;
        SetRing(Color.green);

        cupFull = activeCup.IsFull();
        brewPressed = cupFull || brewing;
    }

    public void CupRemoved(SelectExitEventArgs args)
    {
        if (args.interactableObject.transform.GetComponent<Cup>() != activeCup) return;
        cupPlaced = false;
        SetRing(Color.white);
    }

    public void PressBrew()
    {
        // The cup is already full, or it's already brewing.
        if ((cupPlaced && activeCup.IsFull()) || brewing) return;

        brewing = true;
        brewTimer = 0f;
        stream.SetActive(true);
        if (pourSound != null) pourSound.Play();
        SetBrewLight(true);
        if (cupPlaced) brewPressed = true;
    }

    public void Drink()
    {
        finished = true;
    }

    public void CupEmptied(Cup cup)
    {
        if (cup == activeCup && cupFull && !finished)
        {
            // Spilled it all: put the cup back and brew another.
            cupFull = false;
            brewPressed = false;
        }
    }

    void Start()
    {
        stream.SetActive(false);
        if (puddle != null) puddle.gameObject.SetActive(false);
        SetBrewLight(false);
    }

    void Update()
    {
        if (brewing) Brew();
    }

    void Brew()
    {
        brewTimer += Time.deltaTime;
        float amount = Time.deltaTime / pourTime;
        if (cupPlaced) activeCup.AddCoffee(amount);
        else Spill(amount);

        if (cupPlaced && brewPressed && !cupFull && activeCup.IsFull()) cupFull = true;

        if (brewTimer >= pourTime)
        {
            StopBrewing();
            // The cup isn't full: put it back and brew again.
            if (brewPressed && !cupFull) brewPressed = false;
        }
    }

    void StopBrewing()
    {
        brewing = false;
        stream.SetActive(false);
        if (pourSound != null) pourSound.Stop();
        SetBrewLight(false);
    }

    void Spill(float amount)
    {
        if (puddle == null) return;
        spilled += amount;
        float size = Mathf.Min(spilled, 1f) * puddleMaxSize;
        puddle.gameObject.SetActive(true);
        puddle.localScale = new Vector3(size, puddle.localScale.y, size);
    }

    void SetBrewLight(bool on)
    {
        if (brewLight == null) return;
        Material m = brewLight.material;
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", on ? brewColor * 2f : Color.black);
    }

    void SetRing(Color c)
    {
        if (trayRing != null) trayRing.material.color = c;
    }
}
