# How it works

The main menu, the shaders, the menu UI, the hand button, the therapist, the loading screens, the final scene, and the
annoyance effects (spikes and jelly).
Every part follows the same pattern: **what you see**, **how it works**, and the **lines of code** that matter.

| Part | Main scripts | Folder |
|---|---|---|
| Main menu + therapist | `MainMenuFlow`, `GooMenu`, `MenuWindow`, `MenuHitArea`, `TherapistSession` | `Assets/Scripts/MainMenu` |
| Hand button + pause | `HandPauseButton`, `PauseMenu` | `Assets/Scripts/MainMenu` |
| Loading | `LoadNextScene`, `LoadScreen`, `LoadingIntro` | `Assets/Scripts/Loading` |
| Final scene | `SleepSceneFlow`, `BlinkController`, `EyelidOverlay`, `EndCredits` | `Assets/Scripts/FinalScene` |
| Annoyance + jelly | `AnnoyanceSpikes`, `AnnoyedUntilInPlace`, `JellyZone`, `SpikeVignette` | `Assets/Scripts/GeneralItems` |
| Shared | `GameHold`, `Fade`, `PlayerView` | `Assets/Scripts/Common` |
| Shaders | `GooMenu`, `GooWindow`, `HandPauseIcon`, `LoadingBlobs`, `Eyelids`, `SpikeVignette`, `CreditsLogo` | `Assets/MainMenu`, `Assets/Shaders`, `Assets/Assets_Individual/LoadingRoom` |

Two ideas come back everywhere, so learn them first:

- **Coroutines** (`IEnumerator` + `yield return`): a function that can pause and continue next frame, or after
  some seconds. That's how we write "do this, wait, then do that" without a timer in `Update`.
- **Static** fields and methods (`MainMenuFlow.menuShowing`, `LoadScreen.Load(...)`): they belong to the class,
  not to one object, so any script can read or call them without needing a reference in the Inspector.

---

## 1. The main menu scene (`MainMenuScene`)

**What you see:** you start in a dark void. The Patterns logo video plays in a floating "app window", then the goo
options grow in under it. You pick *Start experience*, fly through the window into the therapist's office, glide
onto the couch, the therapist talks, the door opens and you walk out to the bedroom.

### MainMenuFlow: the order of things

`MainMenuFlow` is the director. It does three things:

1. On `Start` it **switches off Locomotion** (walking, turning, teleporting), so you can't wander off during the menu.
2. It sets a static flag that other scripts check. The pause button, for example, hides itself while the menu is up:
   ```csharp
   public static bool menuShowing;   // true until the player is in the room
   ```
3. When you press *Start experience*, it runs one coroutine that reads almost like a script for a film:
   ```csharp
   IEnumerator GoIntoTheRoom()
   {
       menu.Hide();                                   // the goo shrinks away
       yield return new WaitForSeconds(tunnelDelay);  // short pause
       yield return window.EnterRoom();               // wait for the whole tunnel animation (MenuWindow)
       menuShowing = false;
       onExperienceStarted.Invoke();                  // UnityEvent → TherapistSession.Begin()
   }
   ```
   `yield return window.EnterRoom()` means: start that other coroutine and wait here until it's finished.
   `onExperienceStarted` is a **UnityEvent**, so the link to the therapist is set in the Inspector, not in code.

### MenuWindow: the window and the tunnel

While the menu is up, the head camera **doesn't draw the room at all**. It only draws the UI layer and your hands on a
dark background (`HideRoom` changes the camera's `cullingMask`, the list of layers it renders).

The room you see *inside* the window is a **video feed**: a second camera stands exactly where your eyes are and renders
into a **RenderTexture** (a texture that a camera draws into instead of the screen). The window's shader shows that
texture in its opening.

`EnterRoom()` is the tunnel (2.4 s):
- The window flies towards your face and grows until it fills your whole view. `ScaleToFillView` reads the
  headset's projection matrix to work out how big "your whole view" is.
- Six copies of the frame (`MakeRings`) rush past your head, alternating dark teal and teal: the tunnel feeling.
- At the end the real room is switched back on behind the window, and the window fades out. Because the video camera
  was filming from your eyes, the swap is invisible: the picture before and after is the same.

### The menu UI: GooMenu + MenuHitArea

`GooMenu` is filled in **in the Inspector** as pages with options. No code is needed to add a menu item:

```csharp
public class Option
{
    public string label = "Option";
    public string opensPage = "";   // name of a page to open
    public bool goesBack;           // go back one page
    public UnityEvent onSelected;   // or run anything you hook up here
}
```

A page can also show extra content: the credits (read from `Assets/MainMenu/Credits.md`), a text, the volume
sliders or the controls.

**Clicking** works through Unity's normal UI system. Every option has an invisible `MenuHitArea` on a world-space
canvas. It implements interfaces like `IPointerEnterHandler`, so Unity calls it when a controller ray, a hand or the
mouse points at it. It just **remembers** what happened (`hovered`, `clicked`). `GooMenu` reads those flags every frame
and decides what to animate. Small scripts that only store state, and one bigger script that decides: that's an
easy pattern to explain.

**The wobble** is a spring. Every option has a `size` and a `swing` that move towards a target:

```csharp
// speed = how fast, damping below 1 = it overshoots a bit (that's the "boing")
velocity += (speed * speed * (target - value) - 2f * damping * speed * velocity) * dt;
value += velocity * dt;
```

Point at an option → its target swing becomes 1 → it swings out to the right and wobbles into place.
The goo strings between options remember their rest length. When an option moves away, its string stretches, gets
thinner, and snaps when it's more than about 2.6× its rest length.

**Drawing** is not done with meshes or sprites. Every frame `GooMenu` sends a list of shapes to the shader:

```csharp
gooBlock.SetVectorArray("_Boxes", boxes);       // the option pills
gooBlock.SetVectorArray("_Bridges", bridges);   // the goo strings
gooBlock.SetFloat("_BoxCount", boxCount);
```

The shader turns those numbers into goo (see section 3). The same `GooMenu` component is reused by the pause menu.

---

## 2. The therapist (`TherapistSession`)

`Begin()` is called by `MainMenuFlow`'s event. The whole session is one coroutine:

1. **Sit down:** glide the player onto the couch over 3 seconds.
2. **Talk:** play the voice and set the Animator's `Talking` bool, wait until the voice is done.
3. **Leave:** rotate the door open, put the player back at standing height, switch on the exit and Locomotion.

The interesting part is **how you move a VR player**. You can't move the camera: the headset owns it. You move the
**XR Origin** (the whole rig) instead. The glide moves *and* turns it a little bit every frame:

```csharp
float now = Mathf.SmoothStep(0f, 1f, time / moveSeconds);          // 0→1, slow at start and end
player.RotateAround(eyes.position, Vector3.up, turn * (now - done)); // turn around your HEAD, not the rig's centre
player.position += move * (now - done);                             // and slide the rest of the way
done = now;
```

- `SmoothStep` gives a gentle start and stop. Sudden speed changes in VR cause motion sickness.
- `RotateAround(eyes.position, ...)` turns you on the spot. Rotating the rig around its own centre would swing your
  head through the room, because in real life you're never standing exactly at the rig's centre.
- `now - done` is "how much of the move happens this frame", so the total always adds up to exactly 100%.

Waiting for the voice uses a small helper:

```csharp
yield return new WaitWhile(() => GameHold.StillPlaying(therapistVoice));
```

`GameHold.StillPlaying` also returns true while the game is paused. Otherwise pausing would make Unity report
"not playing" and the door would open in the middle of her sentence.

---

## 3. The custom shaders

All of them are written for **URP** in HLSL. A shader runs **once per pixel, on the GPU**, so it can do math on
millions of pixels per frame. The scripts only send it a few numbers (**properties** like `_Morph` or `_Alpha`).

### The goo trick: signed distance fields + smooth minimum (`GooMenu`, `GooWindow`, `HandPauseIcon`)

1. **Signed distance field (SDF):** a formula that says how far a pixel is from a shape. Negative = inside,
   positive = outside, 0 = exactly on the edge. For a rounded box:
   ```hlsl
   float RoundBox(float2 p, float2 centre, float2 halfSize, float r)
   {
       float2 q = abs(p - centre) - (halfSize - r);
       return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
   }
   ```
2. **Combining shapes:** `min(a, b)` gives you both shapes with a hard seam. **Smooth minimum** blends the two
   distances when they're close to each other, which creates a soft "neck" between them: that's the goo.
   ```hlsl
   float SmoothMin(float a, float b, float k)   // k = how far apart shapes still melt together
   {
       float h = saturate(0.5 + 0.5 * (b - a) / k);
       return lerp(b, a, h) - k * h * (1.0 - h);
   }
   ```
3. **Colouring:** if the final distance is below 0 the pixel is goo; `smoothstep` around 0 gives a soft, anti-aliased
   edge.

Where it's used:
- **GooMenu.shader**: the menu. Teal goo for all options, cream goo on top for the selected one, plus "ink" lines
  (underline, slider tracks).
- **GooWindow.shader**: the window frame with blobs melted into it, the grab bar, and the video in the opening.
  Also draws the tunnel rings.
- **HandPauseIcon.shader**: the pause/play sign on the hand. Four blobs slide from the pause layout to the play
  layout as `_Morph` goes from 0 to 1, and smooth-min melts them together on the way.

### The others

- **LoadingBlobs.shader** (blob room): soft coloured spots on a big sphere around your head that slowly wander, plus
  random noise per pixel per frame (film grain), plus a dark round floor. It uses `ZTest Always`, which means
  "draw me even if something is in front of me", so it can cover a whole scene.
- **Eyelids.shader** (final scene): stretched over each eye's full view. `_Closure` 0 = open, 1 = shut. The opening is
  an almond shape that closes towards a line a bit below the middle, because your upper lid travels further than
  the lower one.
- **SpikeVignette.shader**: a simple unlit, vertex-coloured shader drawn over everything. The spiky red rings
  themselves are built as a mesh by `SpikeVignette.cs`; the shader only draws them on top. See section 7.
- **CreditsLogo.shader**: a copy of TextMesh Pro's sprite shader with `ZTest Always`, so the logos in the end credits
  show in front of the closed eyes.

---

## 4. The hand pause button (`HandPauseButton` + `PauseMenu`)

**What you see:** a small teal tile on the back of your left hand. Press it with your right hand and the game pauses.
The goo menu opens next to your hand and moves with it. The icon melts from ⏸ into ▶.

- It's part of the **Left Hand Model prefab**, so every scene has it automatically.
- It's an `XRSimpleInteractable`. Pressing it calls the pause menu:
  ```csharp
  button.selectEntered.AddListener(args => FindAnyObjectByType<PauseMenu>().PauseOrResume());
  ```
- **The left hand can't press its own button.** Otherwise grabbing something with your left hand would pause the
  game. This is done with XRI **filters**: the button asks "who is trying to press me?" and says no to the left hand.
  ```csharp
  public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
  {
      return interactor.handedness != ownHand;   // only the other hand may press it
  }
  ```
- It hides itself during the main menu and while loading:
  `bool show = !MainMenuFlow.menuShowing && !LoadScreen.IsLoading;`
- The icon animation is the same spring idea as the menu, but with `Time.unscaledDeltaTime`. While paused,
  `Time.timeScale` is 0, so normal `deltaTime` would be 0 and the icon would freeze halfway.

**PauseMenu** itself is a prefab in `Resources/` that is created once and survives every scene change
(`DontDestroyOnLoad`), so no scene needs to set it up. Pausing does this:

### GameHold: one place that stops the game

```csharp
public static void Set(Object holder, bool hold)
{
    if (hold && !holders.Contains(holder)) holders.Add(holder);
    if (!hold) holders.Remove(holder);
    Time.timeScale = Active ? 0f : 1f;   // stops physics, animations, WaitForSeconds...
    AudioListener.pause = Active;        // pauses every sound
}
```

Both the pause menu *and* the loading blobs hold the game. Because it keeps a **list of holders**, the game only runs
again when *nobody* holds it any more. If the pause menu simply set `timeScale = 1` on resume, it could unfreeze a
scene the loading screen still wanted frozen.

**Who is a "holder"?** Not a function, but an **object**: the script that asks, passed in as `this`. When you pause,
`PauseMenu.Freeze()` calls `GameHold.Set(this, true)`, so the PauseMenu object goes into the list. When you press
resume, `Unfreeze()` calls `GameHold.Set(this, false)` and that same object is taken out again. The loading blobs do
the same with their own `LoadingIntro` object. An example:

| Step | List of holders | Game |
|---|---|---|
| Loading blobs start | `LoadingIntro` | stopped |
| You pause during loading | `LoadingIntro`, `PauseMenu` | stopped |
| You resume | `LoadingIntro` | **still stopped** (the loading isn't done) |
| Loading finishes | *(empty)* | runs again |

Asking twice with the same object is ignored (`!holders.Contains(holder)`), and letting go when you're not in the
list does nothing, so a script can never "hold twice" or let go for someone else.

---

## 5. The loading scenes (`LoadNextScene` → `LoadScreen` → `LoadingIntro`)

**The problem:** when Unity switches on a new scene, the game **freezes** for a moment. On a monitor that's a hiccup;
in VR the image stops following your head, which feels awful. **The fix:** make sure the blobs are always in front of
your eyes when that freeze happens.

### The chain of calls

1. **A door** has a trigger with `LoadNextScene`. When the player walks in:
   ```csharp
   LoadScreen.Load(sceneName);   // empty name = the next scene in the build list
   ```
2. **`LoadScreen.Load`** (static, so anyone can call it) remembers where you're going and asks the blob room to cover
   the view first:
   ```csharp
   NextScene = sceneName;
   LoadingIntro.Cover(LoadingSceneName);
   ```
3. **`LoadingIntro.Cover`** creates the blob room from a prefab, marks it `DontDestroyOnLoad` (it survives scene
   changes), fades the blobs in over the old scene, waits **one extra frame** (so the headset really shows the blobs),
   and only then opens the `LoadingScreen` scene. That small scene opens quickly.
4. **In the LoadingScreen scene**, `LoadScreen.Start` loads the real next scene **in the background**:
   ```csharp
   AsyncOperation operation = SceneManager.LoadSceneAsync(NextScene);
   operation.allowSceneActivation = false;   // load it, but don't switch it on yet
   ```
   Meanwhile the bar fills up and two tips are shown ("What you just experienced" / "Did you know?").
   Unity's progress stops at 0.9 until you allow activation. That's normal, and why the code divides by 0.9.
   When it's loaded *and* the tips have been on screen long enough: `operation.allowSceneActivation = true;`
5. **The new scene switches on** (this is the freeze, hidden behind the blobs). `LoadingIntro` hears about it through
   `SceneManager.sceneLoaded` and runs:
   ```csharp
   IEnumerator RevealNewScene(string sceneName)
   {
       GameHold.Set(this, true);          // nothing in the new scene starts yet
       yield return PlaySounds(sceneName); // e.g. birds + the last seconds of the alarm for the bedroom
       GameHold.Set(this, false);
       yield return FadeAwayWhenSmooth();  // wait for 10 smooth frames in a row, then fade the blobs out
   }
   ```
   The blob room's own sounds have `ignoreListenerPause = true`, so they keep playing while the rest of the game is held.

**Why "wait for smooth frames"?** The first frames of a new scene are slow because everything is starting up. Fading
the blobs out during that stutter would show it. So it waits until 10 frames in a row are faster than 1/30 s (with a
maximum of 4 seconds).

`LoadScreen.IsLoading` is true during all of this. Doors and the pause button check it, so you can't start a second
load or pause in the middle of one.

---

## 6. The final scene (`FinalScene`)

**What you see:** you lie in bed and blink normally while your inner voice keeps you awake. After a while the notebook
glows; reading it calms you. You put on the headphones and play the CD. Your blinks get slower and longer until your
eyes stay shut. The credits roll over the blobs while the song plays, and the game ends.

### SleepSceneFlow: a state machine

The scene is a list of **phases** (an `enum`). Only one is active at a time, and `Update` checks whether it's time to go
to the next one:

```csharp
public enum Phase { TryingToSleep, NotebookGlowing, WaitingForMusic, FallingAsleep, Asleep }
```

```csharp
switch (CurrentPhase)
{
    case Phase.TryingToSleep:
        if (phaseTime >= tryingToSleepDuration)   // no notebook in the scene? skip straight to the music
            EnterPhase(notebook != null ? Phase.NotebookGlowing : Phase.WaitingForMusic);
        break;
    case Phase.WaitingForMusic:
        if (MusicIsOn) EnterPhase(Phase.FallingAsleep);   // headphones worn AND the CD is playing
        break;
    case Phase.FallingAsleep:
        blink.Paused = !MusicIsOn;   // take the headphones off → you stop falling asleep
        break;
}
```

`EnterPhase` does the one-time things for each phase (start the glow, enable the headphones, start falling asleep)
and fires a **UnityEvent** per phase. The voice lines (`NightVoice`) and the credits (`EndCredits`) listen to those
events, so `SleepSceneFlow` doesn't need to know about them. Being able to say "it's a state machine" is a good
technical term for the presentation.

At `Asleep`, `LockPlayer()` switches off all interactors and locomotion, **except sockets**. Switching sockets off
would drop the headphones off your head and the CD out of the player.

### Blinking: BlinkController + EyelidOverlay + Eyelids shader

- `EyelidOverlay` draws the eyelids with the Eyelids shader and has one number: `Closure` (0 open, 1 shut).
- `BlinkController` animates that number with coroutines: quick random blinks while awake. After
  `BeginFallingAsleep()` it does a fixed number of slow blinks, each one slower and longer than the last, and then
  closes for good and fires `onEyesClosedForever`. That event moves `SleepSceneFlow` to `Asleep`.

### EndCredits

Listens to `onFellAsleep`, fades the rain out and reuses the loading screen's blobs:

```csharp
LoadingIntro.ShowBlobsOnly(rainFadeSeconds);   // the same blob room, without floor, sounds or scene change
```

Then it builds one `TextMeshPro` text from the **same `Credits.md` file as the main menu**, with the Shift Studios and
IADE logos as TMP sprites. It places the text close in front of your eyes and moves it up until it has left the view.
After that the game quits. One credits file means the names can never be different in the menu and at the end.

---

## 7. Annoyance: the spikes and the jelly

The game shows stress with one visual language: **red, twitchy zigzag spikes**. There are two versions.

| | On an object (`AnnoyanceSpikes`) | Around your view (`SpikeVignette`) |
|---|---|---|
| Means | "this thing is out of place" | "you feel stuck and stressed" (the jelly) |
| Where | a ring around the object, in the world | rings around the edge of your view, glued to the camera |
| Used in | office, bathroom | bedroom, bathroom (the `JellyZone` prefab) |

Both are drawn the same way: **the script builds a new mesh every frame** out of the spike outline, and a very simple
material draws it. So the "shader work" is mostly done in C#, by moving points around.

### Drawing a line out of triangles (both scripts)

A GPU can't draw a "line with a thickness"; it only draws triangles. So for every piece of the zigzag, from point `a`
to point `b`, we make a thin rectangle (2 triangles), and on every corner a small 6-sided disc so the sharp tips look
round and connected, like one marker stroke:

```csharp
var d = (b - a).normalized;
var side = new Vector2(-d.y, d.x) * half;   // turn the direction 90 degrees = "sideways"
AddVertex(a - side); AddVertex(a + side); AddVertex(b + side); AddVertex(b - side);   // the 4 corners
```

### The twitching: springs again

Each spike has a **target length** that changes at random moments. The real length follows it with the same spring
formula as the goo menu (section 1), so it overshoots a little and feels nervous instead of robotic:

```csharp
velocity += (k * (target - length) - d * velocity) * dt;   // pull towards the target, with some braking
length  += velocity * dt;
```

The vignette adds **calm and intense phases**: for a random 0.6–2.5 s a spike only wiggles a bit (calm), then maybe
it starts making big jabs in and out (intense). That randomness per spike is why it looks alive.

**"Boiling"**: a few times per second every point gets a tiny random offset, like a hand-drawn animation where each
frame is redrawn slightly differently.

### AnnoyanceSpikes + AnnoyedUntilInPlace (objects)

- `AnnoyanceSpikes` measures the object (all its renderers together, its **bounds**), and puts an ellipse around it in
  a plane that **always faces the player**. Valleys sit on the ellipse, tips stick outward.
- It's a normal object in the world, so a table in front of it can hide part of the ring.
- `AnnoyedUntilInPlace` decides when to show it. Every frame it asks "is a **socket** holding me?":
  ```csharp
  void Update() => spikes.SetShown(!IsInPlace());   // spikes on, until it's in its slot
  ```
  Holding it in your hand still counts as "out of place". Put it in its socket (like the office's snap slots) and
  the spikes shrink away.
- The material is a normal URP **Unlit** material in red (`Prefabs/GeneralItems/AnnoyanceSpikes.mat`).

### JellyZone (the jelly)

**What you see:** you walk into an area and you get **slow and heavy**, the colours turn **reddish**, dark red
**particles** drift around your head, and the **spike vignette** closes in around your view the longer you stay,
thumping with a **heartbeat**. Walk out and everything fades away.

It's one prefab (`Prefabs/GeneralItems/JellyZone.prefab`) with a collider for the area. Every frame:

1. **Am I inside?** It checks three points (head, chest, feet) against the collider. `ClosestPoint` returns the point
   itself when that point is inside the shape, so no tags or rigidbodies are needed:
   ```csharp
   bool Contains(Vector3 point) => (area.ClosestPoint(point) - point).sqrMagnitude < 1e-6f;
   ```
2. **Two numbers fade.**
   - `Strength` (0–1) goes up in 1.2 s when you enter and down in 0.8 s when you leave. It drives the slowdown, the
     red colour and the particles.
   - `Annoyance` (0–1) starts at 0.1 and **keeps growing** while you stay inside (full after 6 s). It drives the
     spike vignette.
3. **Slow down:** the walking speed of the move provider is blended towards 15% of normal:
   ```csharp
   moveProvider.moveSpeed = Mathf.Lerp(baseSpeed, baseSpeed * speedMultiplier, amount);
   ```
   The normal speed is remembered first (`baseSpeed`), so it can be put back exactly when you leave.
4. **Red colours:** a URP **Volume** (post-processing) on the "Jelly Volume" child with a colour grading profile. Its
   `weight` (0 = no effect, 1 = full effect) is simply set to `Strength`. Its own round vignette is switched off,
   because the spikes replace it.
5. **Heartbeat:** a "lub-dub" made from two bumps (Gaussian curves) per beat, at 72 beats per minute. It's passed to
   the vignette as a "push inward" amount.
6. **Particles:** "Head Particles" are moved onto the camera so they follow your head; their amount follows
   `Strength`. "Zone Particles" are stretched to fill the box and float there all the time. Both use Unity's
   standard URP particle shader.

### SpikeVignette (the rings around your view)

- It's created on the camera the first time someone asks for it (`SpikeVignette.For(camera, material)`) and sits
  1 m in front of your eyes.
- Any script asks for it **every frame** with `Request(amount, heartbeat)`. If several scripts ask, the strongest
  wins (`Mathf.Max`). When nobody asks any more, it fades out by itself. That's why the jelly doesn't need to
  "turn it off".
- **Two rings:** an outer thick one that appears from annoyance 0 to 0.45, and an inner thin one that only appears from
  0.45 to 0.9. Each ring is broken into groups (big and small pieces with gaps), and each group grows out from its
  middle.
- **Fits any headset:** "1" means the edge of your view. It reads how wide each eye sees from the camera's
  projection matrix (`tanX`, `tanY`), so the ring touches the edge on every headset.
- **Waves:** the ring's radius gets a slow sine wave around it, so it ripples. The heartbeat makes the radius
  smaller for a moment (`radius = row.radius - push`).

**The shader (`SpikeVignette.shader`)** is tiny on purpose. The mesh already has its colours (vertex colours), so the
shader just outputs them. The important settings:

```hlsl
Tags { "Queue" = "Overlay" }   // drawn after everything else
ZTest Always                   // ignore depth: never hidden behind a wall that's closer than 1 m
ZWrite Off                     // don't block things drawn after it
Cull Off                       // draw both sides of the triangles
```

Plus the `UNITY_VERTEX_OUTPUT_STEREO` lines, which make it draw correctly in **both eyes** in VR (single-pass
rendering draws both eyes in one go).

> `Scripts/Common/Jelly.cs` is an older, simple version (enter → slow, exit → normal speed, by the "Player" tag). No
> scene uses it any more; `JellyZone` replaced it.

---

## Quick glossary

| Term | Meaning |
|---|---|
| XR Origin / rig | The player object. The headset moves the camera *inside* it; we move the rig itself. |
| Locomotion | The rig's child object with walking, turning and teleporting. Switched off = player can't move. |
| Interactable / Interactor | XRI: things you can grab/press / the hands and rays that grab/press them. |
| Socket | An interactor that holds an object in a fixed place (headphones on your head, CD in the tray). |
| Coroutine | A function that can wait (`yield return`) and continue later. |
| UnityEvent | A list of function calls you fill in in the Inspector. Lets scripts talk without knowing each other. |
| `DontDestroyOnLoad` | Keeps an object alive when a new scene loads (pause menu, blob room). |
| `Time.timeScale` | Game speed. 0 = paused. `unscaledDeltaTime` keeps counting anyway. |
| RenderTexture | A texture a camera draws into (the video inside the menu window). |
| SDF | Signed distance field: "how far is this pixel from the shape" (negative = inside). |
| Smooth minimum | Blends two SDFs so close shapes melt together: the goo look. |
| `ZTest Always` | Shader setting: draw on top, no matter what's in front. |
