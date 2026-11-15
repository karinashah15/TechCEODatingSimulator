# satie-scene: Satie scene for Unity

6 sounds. Sound by Satie (https://www.satie.world): please keep this line in the game's credits.

## What is in the project

- `Satie/`: the scene as you keep it (`scene.satie`, `samples.json`, `scene.contract.json`). Commit it.
- `Packages/world.satie.unity`: the Satie package (the component, the mixer window, the native libraries). Commit it.
- `Assets/Resources/SatieCore`: the compiled scene the component loads. Commit it, or compile again after a checkout.
- `.satie/`: the take cache and the mixer's log. Not committed.

Nothing is assigned in the editor: press Play and a `Satie` object starts by itself. Satie decides what sounds, when and how loud, rings the rooms and muffles what is behind a wall; Unity's panning, or the spatializer your headset SDK ships (Project Settings, Audio, Spatializer Plugin), gives each sound its direction.

Build targets with a native library: Windows x64, macOS, Linux x64 and Android arm64 (Quest and phones). On any other target (iOS, WebGL, consoles) the scene is silent for now.

## Binding

A sound written `at <host>` follows the object with that name (`GameObject.Find`). When the name differs, bind it yourself: `SatieCore.Bind("door", door.transform)`. A host that is never found plays at the position the manifest gave, and the console says so once. Positions are your own world coordinates, unchanged.

## Telling the sound what happens

Add `using Satie.Core;` to the script that makes these calls.

| What happened | Call |
| --- | --- |
| An event at a place | `SatieCore.Fire("door_open", position)` |
| An event from a host | `SatieCore.HostEvent("crate", "drop")` |
| The ground under a host changed | `SatieCore.SetHostSurface("player", "gravel")` (before the event) |
| A continuous control moved | `SatieCore.Signal("engine_load", 0.7f)` |
| The game changed mode | `SatieCore.State("combat")`, `SatieCore.State(null)` |

Events this scene answers: `phone_buzz`, `button_hover`, `button_click`, `button_disabled`, `start_date`.

States: `menu`, `leaving`.

## Mixing, and changing the sound

Window > Satie > Mixer lists every sound while the game plays: its level, volume, mute and solo, the signals and the states. Save writes your decisions to `.satie/authoring/edits.jsonl`. Then run the install line again without `--from` (or keep it running with `--watch`): the decisions go into `Satie/scene.satie`, the scene is compiled again and a playing editor reloads it. To change what the scene is, compose again in Satie and export again.

## What Unity does not get

- Walls worked out from room geometry (a voice in another room heard through its wall): only the occlusion a voice states or binds to a signal is rendered, and every room's reverb is heard wherever the listener stands.
- `fade_out`: a stopped voice ends at once.
- Event voices overlap: a new fire does not cut the previous one.
- Build targets other than Windows x64, macOS, Linux x64 and Android arm64 (Quest and phones): the package has no native library for them yet, so the scene is silent there.

## Credits for the recordings

- wordless-conversational-crowd: Generated (ElevenLabs, via Satie)
