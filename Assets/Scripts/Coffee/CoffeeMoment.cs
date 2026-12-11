using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

// The coffee maker and its little sequence (from VR_Development_3-interactions, M1, without the plug):
// cup under the spout, press brew, wait for the cup to fill, pick it up, drink. Handles the wrong actions
// (brewing without a cup, brewing into a full cup, taking the cup away too early, spilling it all) and
// logs every step to the Console.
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

    bool cupPlaced, brewPressed, cupFull, cupPickedUp, finished;

    Cup activeCup;
    bool brewing, warnedSpill;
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
        cupPickedUp = false;
        Step("Put the cup under the spout");
    }

    public void CupRemoved(SelectExitEventArgs args)
    {
        if (args.interactableObject.transform.GetComponent<Cup>() != activeCup) return;
        cupPlaced = false;
        SetRing(Color.white);
    }

    public void PressBrew()
    {
        if (cupPlaced && activeCup.IsFull())
        {
            Wrong("The cup is already full!");
            return;
        }
        if (brewing) return;

        brewing = true;
        brewTimer = 0f;
        warnedSpill = false;
        stream.SetActive(true);
        if (pourSound != null) pourSound.Play();
        SetBrewLight(true);
        if (cupPlaced)
        {
            brewPressed = true;
            Step("Press the brew button");
        }
    }

    public void Drink()
    {
        if (!finished)
        {
            finished = true;
            Debug.Log("[TASK COMPLETE] You made a coffee and drank it.");
        }
    }

    public void CupEmptied(Cup cup)
    {
        if (cup == activeCup && cupFull && !finished)
        {
            cupFull = false;
            cupPickedUp = false;
            brewPressed = false;
            Wrong("You spilled all your coffee! Put the cup back and brew another.");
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
        CheckPickUp();
    }

    void Brew()
    {
        brewTimer += Time.deltaTime;
        float amount = Time.deltaTime / pourTime;
        if (cupPlaced) activeCup.AddCoffee(amount);
        else Spill(amount);

        if (cupPlaced && brewPressed && !cupFull && activeCup.IsFull())
        {
            cupFull = true;
            Step("Wait for the cup to fill");
        }

        if (brewTimer >= pourTime)
        {
            StopBrewing();
            if (brewPressed && !cupFull)
            {
                brewPressed = false;
                Wrong("The cup isn't full. Put it back and brew again.");
            }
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
        if (!warnedSpill)
        {
            warnedSpill = true;
            Wrong("No cup! The coffee went all over the tray.");
        }
        if (puddle == null) return;
        spilled += amount;
        float size = Mathf.Min(spilled, 1f) * puddleMaxSize;
        puddle.gameObject.SetActive(true);
        puddle.localScale = new Vector3(size, puddle.localScale.y, size);
    }

    void CheckPickUp()
    {
        if (cupFull && !cupPickedUp && activeCup != null && activeCup.InHand())
        {
            cupPickedUp = true;
            Step("Pick up the full cup");
        }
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

    void Step(string step)
    {
        if (!finished) Debug.Log("[Step] " + step);
    }

    void Wrong(string message)
    {
        if (!finished) Debug.Log("[Wrong action] " + message);
    }
}
