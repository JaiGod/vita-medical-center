# VITA Medical Center VR

**Play it now:** [Browser on GitHub Pages](https://jaigod.github.io/vita-medical-center/play/) · [itch.io](https://jaineil32624.itch.io/vita-medical-center) · [Unity Play](https://play.unity.com/en/games/9b77b583-9e7b-405c-9ccc-5b64003fc035/vita-medical-center-vr)

A virtual-reality first aid simulator set in a full hospital campus. Built for the TSA Virtual Reality Visualization event, 2026-27 theme: *High-speed first aid immersive simulation*.

By Jaineil Rana, JaKing Studios. Unity 6 (6000.3), Universal Render Pipeline, OpenXR and the XR Interaction Toolkit.

![JaKing Studios logo](docs/img/logo.jpg)

## What you do

You are a responder at VITA Medical Center. Emergencies happen around the hospital and you treat them with your hands, against the clock.

| Mode | What it is |
|---|---|
| Training | Guided, with a voice coach and hints, no time limit |
| Certification | Timed, no help, pass or fail |
| Full shift | Emergencies one after another |
| Analytics | Accuracy, speed and mistakes for every run |

**Hands-on emergencies:** life-threatening bleeding, severe allergic reaction, choking, CPR with an AED.

**Decision modules** (four choices each, Training and timed Certification): heart attack, low blood sugar, stroke, seizure, burns, asthma attack.

## The building

| Level | What is there |
|---|---|
| Ground floor | Emergency department, trauma bays, 69 rooms with jobs to do, lobby with a radio and a greeter |
| Level 2, Inpatient ward | Ward round: read three patients' vital signs and decide what each needs |
| Level 3, Surgery and ICU | Clean hands, protective gear, and answering an ICU alarm |
| Level 4, Children's floor | First aid for young patients: nosebleed, bee sting, asthma |
| Outside | Park with fountains and stone portals, traffic, weather, seasons by the real calendar |

An elevator connects the levels: stand on the glowing pad, or pick a floor on the panel.

## Controls

**Desktop:** WASD to move, mouse to look, click to use. `M` back to the training menu from anywhere, `T` teleport (named places and every room), `O` settings, `N` directions, `Tab` full map, `,` and `.` dim or brighten the hallway lights, `F3` performance panel, `F6` multiplayer, `Page Up` / `Page Down` at an elevator.

**Headset:** thumbstick to move, trigger to use, `Y` or the menu button to return to the training menu, `B` or left-stick click for the headset menu (info, teleport, settings, help).

**Lighting:** hallway lights have five levels (Off, Night, Dim, Normal, Bright) and three colours (Warm, Neutral, Cool), set from Settings. They also dim behind the main menu.

**Multiplayer:** LAN only. Players on the same network who press MULTIPLAYER on the main menu see each other.

## Running it

1. Install Unity 6000.3 with the Universal Render Pipeline.
2. Create a 3D (URP) project and add the XR Interaction Toolkit, OpenXR, Input System and AI Navigation packages.
3. Copy `Scripts/` into `Assets/VITA/Scripts` and `Editor/` into `Assets/VITA/Editor`.
4. Import the free Asset Store packs listed in [CREDITS.md](CREDITS.md). They are not included here because their licence does not allow redistribution.
5. The hospital model is exported from Blender and is not in this repository.

This repository holds the game code. It is not a complete, playable project without the hospital model and the packs.

## Status

Tested on desktop with an automated tour: all doors, rooms, elevator rides, floor missions, emergencies and modules pass. Not yet verified in a headset, including the new in-headset menu (B button or left-stick click: info, teleport, settings, help). Outdoors on a desktop PC the frame rate is about 80 fps on the Low graphics setting, which hides decorative particle effects, and 45 to 52 fps on Medium to Ultra; a standalone Quest needs 72.

## Credits and AI use

See [CREDITS.md](CREDITS.md).

## Play in the browser
Playable WebGL build: https://jaigod.github.io/vita-medical-center/play/ (about 230 MB, first load takes a while; the data file is split in parts to fit the GitHub file limit).
