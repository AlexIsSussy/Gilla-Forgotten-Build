# Lurker → THE EYE lobby encounter

The lobby encounter is installed automatically when the `Main` scene loads.

## Runtime behaviour

- The installer looks for the lobby group named `Mode lobby 13...` (with `ModeLobby` as a fallback).
- Four local-only Lurkers are placed near the four corners of that lobby group's renderer bounds.
- Each Lurker uses a clone of the local Gilla avatar, blackened with elongated arms.
- The Lurkers have local trigger colliders. Only the local player touching one starts that player's sequence.
- No Fusion NetworkObject is spawned or despawned. Other players' monsters, lights, and audio are not changed.
- The local Lurker and other MonsterNet visuals/audio are hidden/silenced; scene lights are disabled except lights attached to the local player's head/rig.
- THE EYE appears behind the local player's camera. Looking at it hides the sprite and plays the reveal clip. The blackout remains.

## Add the supplied assets

Place the user's 2D eye sprite at:

`Assets/Resources/THE_EYE.png`

Place the supplied sound at:

`Assets/Resources/Interminable Rooms E-200 Fake Despawn Sound.mp3`

Unity will import these as a Sprite and AudioClip. The installer loads them by the resource names above. If the sprite is absent, the script draws a simple fallback eye so the sequence can still be tested. If the audio is absent, the Eye still disappears but no reveal sound can play.

## Build/test notes

The installer is runtime-driven and does not require manually editing the large `Main.unity` scene. Build the project and test in the lobby. Confirm the lobby group bounds include the intended four corners; if the Lurkers appear outside the playable area, adjust the bounds or the 1.25 m corner inset in `LurkerEncounterInstaller.cs`.
