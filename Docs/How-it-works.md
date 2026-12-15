# How it works: main menu, pause menu, credits

Short, step-by-step explanations of the three systems, in the order the player sees them.
File names are links to the scripts.

---

## 1. Main menu

The main menu lives in `MainMenuScene` (the therapist's office). Four scripts work together:

| Script | Job |
|---|---|
| [MainMenuFlow.cs](../Assets/MainMenu/MainMenuFlow.cs) | The order of things: menu → tunnel → therapy session |
| [MenuWindow.cs](../Assets/MainMenu/MenuWindow.cs) + `GooWindow.shader` | The floating "app window" that shows the room, and the tunnel into it |
| [GooMenu.cs](../Assets/MainMenu/GooMenu.cs) + `GooMenu.shader` | The gloopy options under the logo (also reused by the pause menu) |
| [TherapistSession.cs](../Assets/Scripts/TherapistSession.cs) | Gliding to the couch, the therapist talking, the door opening |

### Step 1: Basic selection
1. When the scene starts, `MainMenuFlow` switches off the rig's **Locomotion**, so you can't walk, turn or
   teleport while the menu is up. It also sets `menuShowing`, so the pause menu can't open.
2. `GooMenu` is set up with **pages** in the Inspector. Each page has a list of **options**. An option can
   run an event (`onSelected`), open another page (`opensPage`) or go back (`goesBack`). Pages can also show
   extra content: the credits, a text, the volume sliders or the controls.
3. Every text and every click area is a copy of one template, so all options look the same.
   The click areas (`MenuHitArea`) sit on a world-space canvas, which the XR controller rays can point at.
4. Point at an option and it **swings out to the right**, with an underline growing under it. Pull the trigger
   and it **turns cream** with teal text. A moment later it does its action.
5. "Start experience" calls `MainMenuFlow.StartExperience()`.

### Step 2: The gloopy animation
1. The goo isn't a mesh or a sprite. It's drawn by **one shader on one quad** (`GooMenu.shader`).
2. Every frame, `GooMenu` sends the shader a list of **shapes**: rounded boxes (the options), a ball (the top),
   and "bridges" (the goo strings between options).
3. The shader draws each shape as a **signed distance field** (a formula that says how far each pixel is from
   the shape) and blends them with a **smooth minimum**. Smooth minimum is what makes shapes that come close
   melt into each other, like goo.
4. The motion is simple physics: each option has a `size` and a `swing` that spring towards their target
   (a spring with damping). That gives the wobble and overshoot (`EaseOutBack`).
5. The goo strings remember their rest length. When an option moves, its strings stretch and get thinner,
   and they snap if pulled too far.
6. The logo video plays first. The options only grow in once its letters have come together (`LogoIsReady`).

### Step 3: From the therapist's frame into the room (with the pulsating frame)
1. While the menu is up you **don't see the room**. The head camera only renders the UI layer (the window)
   and the player's own hands, on a dark "void" background (`HideRoom`).
2. The window shows the room as a **flat video**. A second camera stands where the player stands and renders
   into a RenderTexture, which is shown inside the window's opening. The frame shape (rounded with goo blobs)
   is drawn by `GooWindow.shader`.
3. You can grab the bar under the window and move the window around.
4. `MenuWindow.EnterRoom()` is the tunnel, and takes `tunnelTime` (2.4 s):
   - The window **flies towards your eyes** and grows until it fills your whole view
     (`ScaleToFillView` uses the headset's projection to work out how big that is).
   - At the same time the **video camera moves to your eyes** and matches their field of view. When the window
     covers your view, the video looks exactly like what you'd really see.
   - The **pulsating frames**: 6 copies of the window's frame (`MakeRings`), in two alternating colours (dark
     teal and teal). One after the other they leave the frame and rush towards you and past your head, getting
     bigger. That's the "tunnel" feeling.
   - The speed curve is "slow, fast, slow" (a smootherstep), so it feels like being pulled in.
5. Then the real room is switched back on behind the window, and the window fades out in 0.4 s. Because the
   video was filmed from your eyes, you don't notice the swap.

### Step 4: Camera movement and rotation to the couch
1. When the tunnel is done, `MainMenuFlow` fires **On Experience Started**, which calls
   `TherapistSession.Begin()`.
2. `Glide()` moves the **XR Origin** (not the camera; in VR the headset controls the camera) over 3 seconds:
   - It moves by the gap between your eyes and the `seat` point on the couch.
   - It turns by the angle between where you look and the way the seat faces, around your head
     (`RotateAround(eyes.position, ...)`). That way you turn on the spot instead of swinging around the
     room's centre.
   - Both use `SmoothStep`, so it starts and stops gently (less motion sickness).
3. The therapist's voice plays and her Animator switches to **Talking** (the Mixamo sitting animations).
4. When she's done, the door swings open, you snap back to standing height, walking is switched back on,
   and the exit to the bedroom appears.

---

## 2. Pause menu ([PauseMenu.cs](../Assets/MainMenu/PauseMenu.cs))

1. **No setup in scenes.** `[RuntimeInitializeOnLoadMethod]` creates the prefab `Resources/PatternsPauseMenu`
   once when the game starts, and `DontDestroyOnLoad` keeps it through every scene change.
2. **Opening it:** the menu button on the left controller, Escape, or poking the small **pause button on the back
   of the left hand** (`HandPauseButton`). It can't open while the main menu is up or a scene is loading.
3. **Where it appears:** as a child of the hand's pause button, so it moves with your hand. If there are no hands,
   it appears in front of your eyes, level with the floor. It's scaled by the rig's size, so it's always the same
   real-world size.
4. **Freezing the game (`Freeze`):**
   - `Time.timeScale = 0`: everything that uses game time stops.
   - `AudioListener.pause = true`: all sounds pause.
   - All locomotion providers are switched off (it remembers which ones were on).
   - The controller rays are allowed to point at UI, also in scenes where they normally can't.
   - `PauseMenu.StillPlaying(audio)` lets scene scripts wait for a voice line without skipping it during a pause.
5. **The menu itself is the same `GooMenu`** as the main menu, with pages: Resume, Audio (volume sliders per
   channel, saved by `PatternsAudio`), Controls (text plus two animated hands), and Main menu.
6. **Resuming** puts everything back exactly as it was and saves the volumes. **Main menu** unfreezes and goes
   through the normal loading screen.

---

## 3. Credits

There are two places, and both read the same file, `Credits.md`:

1. **In the main menu** (a Credits page in `GooMenu`): `GooMenu.FormatCredits` turns the markdown into styled
   text. `## Section` lines become small headings, and `- Role: Names` lines become credits. Anything between
   `<!--` and `-->` is skipped (those are notes for whoever fills it in). The text rolls slowly upward inside a
   card with a mask, and starts over.
2. **At the end of the game** ([EndCredits.cs](../Assets/Scripts/FinalScene/EndCredits.cs)):
   1. When the player's eyes close for good (`SleepSceneFlow.onFellAsleep`), the rain fades out over 5 s.
   2. The loading screen's colour blobs fade in (`LoadingIntro.ShowBlobsOnly`), the same visual language as
      the loading screens.
   3. The credits are white text **parented to the camera**, 0.4 m in front of the eyes, so they stay in view
      wherever you look. They're sized in metres, not pixels.
   4. The Shift Studios and IADE names are replaced by their **logos**, using a TMP sprite asset
      (`CreditsLogos`). Non-breaking spaces at the logo's size make the line tall enough, so the logos don't
      overlap other lines.
   5. Draw order: the blobs draw over everything (sorting order 32000), and the text draws after them
      (32002). The logo shader uses `ZTest Always`, so nothing close to the head can cover them.
   6. The text scrolls up at 4.5 cm per second while the song on the CD keeps playing. 3 s after the last line,
      the game quits.
