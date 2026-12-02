# Sleep Tight

*Russian version: [README.ru.md](README.ru.md).*

A first-person horror arcade game for phone and PC. You lie in bed in a dark Soviet-era bedroom
and try to fall asleep before dawn. While your eyes are closed, sleep builds up — but someone is
in the room. You can't see him, only hear him, and the faster your heart beats, the closer he gets
to the bed.

A run is ten nights. Each one is scarier than the last, and the tenth is the final one: sleep
through it and you've beaten the game.

Best played with headphones: all sound is spatial (custom binaural synthesis), so footsteps,
creaks and whispers tell you where the creature is.

---

## How to play

The night runs on the digital clock on the nightstand, from 1:00 to 6:00 — about a minute and a half.
The goal is to fall asleep before dawn, i.e. fill your sleep to 100 %.

| State | What happens |
|---|---|
| **Eyes closed** | Sleep builds up, but your pulse rises — faster the longer you keep them shut. Drowsiness grows. The creature comes out of the wardrobe or from under the bed and walks toward you. |
| **Eyes open** | Your pulse calms down and the creature is gone. But sleep fades and time keeps running. |

The whole game is one decision: how much longer can you keep your eyes shut?

### Pulse and the creature

- The higher your pulse, the closer he is: wardrobe → middle of the room → edge of the bed → over your face.
- Pulse 180 — your heart gives out, game over.
- Close your eyes with a pulse above 160, keep them shut for at least 2 seconds and open them alive to earn
  the "Close call" bonus (once per night).

### Opening your eyes

- **Snap open** — instant and safe for your pulse. But if drowsiness is high (60 % or more),
  you can fall into **sleep paralysis**.
- **Open slowly** — first a slit, then the eyelids part. No paralysis, but your pulse keeps
  rising for about a second.

### Sleep paralysis

The picture turns blue, your body won't move, and he is standing in the room, looking at you.
The only way out is to **calm your breathing**, as people advise for real sleep paralysis.
A ring sits at the top of the screen: growing — breathe in (hold Space or your finger),
shrinking — breathe out (release). You can also hear your own breathing and follow it by ear.

- An even breath (matching the ring at least three quarters of the time) calms your heart and brings you closer to escape.
- Lose the rhythm and the ring turns red, your pulse jumps. Mashing the button or holding it down does nothing.
- The higher your pulse, the closer he comes: from the foot of the bed, around it, and down over your face. Breathe evenly and he backs away.
- Three even breaths and you're free: drowsiness resets, but you lose 15 % of your sleep.
- You have about 17 seconds and can slip once. Run out of time or let your heart give out — game over.

### The blanket

Every now and then your leg slips out from under the blanket — you hear the rustle. While it's
out, your pulse rises faster. Keep your eyes closed for 5 seconds like that and the creature grabs
your leg, and your pulse jumps. You can fix the blanket with your eyes closed, but it costs some sleep.

### The clock

Look at the clock to see how long is left until dawn. Your head turns to the nightstand while you
hold the button, and your view narrows so the digits are readable.

### Sleep deprivation

Not asleep by 6:00 — that's not the end yet, but the next night is harder:

- heavy eyelids cover part of the view, and you blink more often;
- drowsiness starts at 40 % and never drops below it; your resting pulse is higher;
- **microsleeps**: your eyes close on their own for a few seconds while the creature closes in.
  Wake up with Space or a tap;
- the clock lies: it shows the wrong time, "88:88", or goes dark;
- you start hearing and seeing things: footsteps across the room, creaks, a whisper behind your ear,
  and sometimes a silhouette by the window that vanishes when you blink.

On the other hand, sleep builds a little faster, points count ×1.5, and sleeping through such a night earns
the "On the edge" bonus. **Two sleepless nights in a row — game over.**

### Ten nights

New things appear as the nights go on. The morning before such a night drops a hint.

| From night | What happens |
|---|---|
| 2 | Footsteps behind the door, and the hallway light goes out. While it's dark, your pulse rises faster with your eyes closed |
| 4 | Knocking from inside the wardrobe — with your eyes closed, your heart skips |
| 6 | A whisper right at your ear calls you. Open your eyes in response and he's standing by the bed — your pulse jumps |
| 7 | The phone rings in the hallway. While it rings, you can't hear the creature's footsteps — you're lying blind |
| 8 | A music box on the nightstand starts playing by itself. While it plays and your eyes are closed, your heart calms down; then it slows and falls silent |
| 9 | The bedroom door slowly opens by itself and stays open until morning |
| 10 | **Finale.** You open your eyes — and he doesn't leave: he stands by the window, watching, and your heart calms down more slowly. Fall asleep and it's "Morning. Sunlight." — game complete. Stay awake and the last night repeats, now sleep-deprived |

**Morning traces.** From night 2 on, the room is slightly different when the night begins: the door
is ajar, the wardrobe door stands open with a creak, the chair with the coat has moved closer to the
bed, the ceiling lamp sways with no draft. Nothing happens — it's just wrong. On the final night,
all of it at once.

### Tutorial

The first time you press "Go to bed", a tutorial night starts: close your eyes, learn what the warmth
under your eyelids and a pounding heart mean, open your eyes sharply and slowly, fix the blanket,
look at the clock, fall asleep. You can't die here and there's no paralysis. Replay it from the
"Tutorial" button in the main menu.

### Ways to lose

- your heart gives out (pulse 180);
- you don't escape sleep paralysis;
- two days without sleep.

---

## Controls

| Action | PC | Phone |
|---|---|---|
| Close eyes | hold **Space** | hold a finger on the screen |
| Snap open | release Space | lift your finger |
| Open slowly | **Shift** + release Space | slide your finger up and release |
| Fix the blanket | **S** | swipe down with a second finger |
| Look at the clock | hold **C** or the mouse button on the right side of the screen | hold a finger on the right side of the screen |
| Escape paralysis | hold **Space** to breathe in, release to breathe out | same with a finger |
| Wake from a microsleep | press **Space** | tap the screen |
| Pause | **Esc** | the ‖ button |

Menus work with mouse, touch and gamepad.

You can't move with your eyes closed: moving the mouse or your finger stops sleep from building.

---

## Score and difficulty

- Every percent of sleep earns points times the multiplier. The multiplier grows by ×0.5 every
  2 seconds with your eyes closed (up to ×5) and resets when you open them.
- Falling asleep earns a bonus, plus:
  - a speed bonus (full if under 35 seconds);
  - a "no paralysis" bonus;
  - a "brave" bonus — never fixed the blanket.
- Each night your pulse rises faster and sleep fades faster with your eyes open (×1.2 by night 10).
- Records are kept for nights and points; a completed game is marked in the main menu.
- The run is saved every morning. Minimizing the game on your phone just pauses it.
- Quitting to the menu in the middle of a night (or closing the game) counts as a sleepless night:
  "Continue · night N" starts the next night sleep-deprived, and if you were already sleep-deprived,
  the run is over. Otherwise quitting to the menu would save you from dying.

---

## Settings and accessibility

- Separate volume: master, heart and breath, creature, room.
- Headphone test: a sound on the left, then on the right.
- Sleep, pulse and drowsiness bars — for players who find it hard to play by ear alone.
- Control hints on the first night, vibration on phones.
- Language: English by default; Russian can be switched on in Settings.
- Text size 100 / 150 / 200 %. The interface adapts to ultrawide monitors and phone camera notches.

---

## For developers

**Engine:** Unity 6.6 (6000.6.5f1), URP, Input System, UI Toolkit.

**PS1/VHS look:**
- the `SleepWell/Retro PS1` shader: per-vertex lighting, affine textures, 15-bit color;
- a 240-line frame with a VHS pass on top that gets "nervous" with your pulse.

### Running

1. Open the project in Unity 6.6.
2. Open `Assets/_Project/Scenes/Prototype.unity` and press Play.

### Where things are

| Path | Contents |
|---|---|
| `Assets/_Project/Scripts` | Night core (`NightController`: finale, tutorial, continue), input (`SleepInput`), the creature (`Monster`), night events (`NightEvents`), morning traces (`RoomTraces`), head turn (`HeadTurn`), clock (`DigitalClock`), dawn (`DawnLight`), hallucinations (`Hallucinations`), eyelids (`EyelidView`), audio (`SleepAudio`, `SoundEmitter`, `BinauralRenderer`, `ProceduralAudio`) |
| `Assets/_Project/UI` | Interface: `GameUI.uxml` / `.uss`, `GameUI.cs` (screen stack, event-driven HUD, finale, continue), `TutorialGuide.cs`, `ScreenEffects.cs` (eyelids, darkness, pulse vignette), strings in two languages in `UiText.cs`, settings and saves in `GameSettings.cs` |
| `Assets/_Project/SleepTuning.asset` | Every balance number in one asset. Edits made in Play mode are kept |
| `Assets/_Project/Shaders`, `Materials`, `Textures` | Retro PS1 and VHS shaders, `Retro_*` materials, 32–64 px textures |
| `Art/blender` | Models built by Blender scripts (`bedroom.py`, `bake_export.py`); art brief — `Art/art-direction-brief.md` |
| `Publishing/` | itch.io page texts and the release checklist; `Tools/itch-push.ps1` uploads builds |

### The `Sleep Well` editor menu

| Item | What it does |
|---|---|
| **Rebuild Bedroom Scene** | Rebuilds the scene from the models. Manual edits to its objects are lost |
| **Setup Window Light** | Applies the window light to the open scene without a rebuild: the view outside, the moonlight patch on the bed, light shafts, the moon by the glass, car headlights through the window |
| **Setup Retro Look** | Generates textures and `Retro_*` materials, imports the models, enables the VHS pass and Point upscaling, then builds the scene |
| **Build / Windows (itch.io)** | Builds Windows 64-bit into `Builds/itch/windows` for itch.io: no debug symbols, with `.itch.toml` |
| **Build / Android (itch.io)** | Builds `Builds/itch/android/SleepTight.apk` (requires the Android module in Unity Hub) |
| **Audio / …** | Records a night for loudness checks, spatial audio demo |

### Debugging (Play mode and Development Build)

- **H** — bars;
- **X** — show the creature through your eyelids.
