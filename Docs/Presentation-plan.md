# Presentation plan: Tech Demonstration + Development Log

For the final milestone presentation (Figma deck: https://www.figma.com/slides/5mC2TYiP1nE1tRsCrqKYQw).
The old slides in that deck are only a design guide. The colours come from slides 3 and 4.

## Style (taken from slides 3 and 4)

| Use | Colour |
|---|---|
| Background (light slides) | cream `#FDECCD` |
| Background (dark slides) / text boxes | navy `#0F2C3A`, deep teal `#15414B` |
| Accent / numbers / icons | teal `#3D9B92` |
| Highlighted words | lime `#DBE36A` |
| Body text on dark | cream `#FDECCD` |

- Grainy blob backgrounds (teal, or lime on navy). These match the in-game loading screen blobs, which is
  a nice link to point out.
- Dark rounded text box with one teal dot and a lime underline bar (slide 4) for the key statements.
- Small caps section label at the top centre, Shift Studios + IADE logos bottom left.
- One idea per slide, big text, highlight 1 to 3 key words in lime.

---

## Part 1: Tech Demonstration (5–7 min)

Goal: show the vertical slice working and name the tech behind it. Play footage (or a live demo) and
keep each slide to one feature. Suggested order follows the player's journey:

| # | Slide | Show | Say (tech in one line) |
|---|---|---|---|
| 1 | **Tech demo** (section title, dark blob slide) | — | "5+ minutes, five scenes, one day in the life of someone with OCD." |
| 2 | **The flow** | Scene diagram: Menu/Therapist → Bedroom → Office → Bathroom → Eating area → Night | Each scene is one compulsion or intrusive thought; loading screens link them. |
| 3 | **Main menu** | Clip: goo menu → tunnel into the therapist's office → glide to the couch | Menu drawn by one shader (distance fields + smooth-min); the room is a live video in a window, then a tunnel of frames pulls you in. |
| 4 | **Interactions** | Clips: checklist (bedroom), arranging the desk (office), hand washing (bathroom), fork (eating area) | XR Interaction Toolkit: grab, poke, sockets/snapping, gaze triggers. |
| 5 | **Feeling it, not just seeing it** | Clips: room turning to "jelly", annoyance spikes in the office, glowing objects | Post-processing volumes and custom effects driven by the story script. |
| 6 | **Loading screens** | Clip: blob room, bar + tips, sounds of the next place | Hides the scene-switch freeze; the tips explain what you just felt (the educational layer). |
| 7 | **Comfort & accessibility** | Pause menu on the hand, volume sliders, smooth glides | Pause menu on every scene; time and sound freeze; audio channels saved. |
| 8 | **Ending** | Clip: eyes closing, credits over blobs with logos | Credits read from one markdown file, used in the menu and the end. |

Tip: record each clip in the headset (or the XR simulator), 10–20 s each, no UI. Put them on the slides
so the live demo can stay short if something goes wrong.

---

## Part 2: Development Log (5–7 min)

Goal: how you worked, what went wrong, how you fixed it, how you tested. Problems with a clear "before → after"
make the best slides.

| # | Slide | Content |
|---|---|---|
| 1 | **Development log** (section title) | — |
| 2 | **How we worked** | Roles per person, Trello board (link), weekly meetings, LDMT. One scene per person, plus shared systems. |
| 3 | **Git workflow** | One branch per feature or scene (HouseModelBedroom, Eating-Area, Prototype, MainMenu-and-effects…), merged into one. Show the branch graph. Lesson: Unity scenes and settings conflict easily → small commits, one owner per scene. |
| 4 | **Problem: scene switches freeze in VR** | Before: the headset froze on the old scene. After: blobs cover the view first, the next scene loads during the bar + tips, the switch happens behind it. |
| 5 | **Problem: settings leaking between scenes** | A main-menu-only render setting was saved into the project, so every scene used it. Fix: only apply it in play mode. Lesson: check what Unity saves. |
| 6 | **Problem: draw order in VR** | Controller rays showed through the loading blobs and the credits. Fix: sorting order and render queue. |
| 7 | **Problem: the house floor** | Two floors at the same height = flickering shadows. Root cause: a floor stretched in Unity to hide missing floors. Fix in Blender plus re-export (show the top-down before/after). |
| 8 | **Problem: the fork / grabbing** | Same interaction rig in every scene, tested with a real grip in play mode. |
| 9 | **Testing** | Play-mode tests of each scene change (blobs fully visible during every freeze), the XR simulator, Quest tests, Windows build, usability tests with classmates (what you changed after them). |
| 10 | **Since the last milestone** | Quick list: main menu, pause menu, loading screens + tips, therapist session, credits, sitting animations, house fixes. |
| 11 | **What we'd do next** | More scenes or other OCD types, user testing with people who have OCD, performance on standalone Quest. |

Each person presents the part they built (the assignment asks for everyone to take part).
