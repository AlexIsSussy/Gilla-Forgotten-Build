# Lurker → THE EYE local encounter

The lobby installer now creates a **client-local Lurker** from the local player's actual Gilla avatar. It only runs while the `LobbyRooms` scene object exists, so the encounter is not installed in gameplay maps. It prefers the existing `Monster_Grinner_Rig` inside that lobby as its placement anchor; if that anchor is absent, it places the Lurker a few metres from the local player.

## Required uploaded assets

Place the two supplied files at these exact paths in the Unity project:

- `Assets/Resources/ForgottenBuild/THE_EYE.png` — the 2D Eye sprite
- `Assets/Resources/ForgottenBuild/E200_FakeDespawn.mp3` — the supplied E-200 fake despawn sound

Unity imports the PNG as a Sprite (Texture Type: Sprite (2D and UI)) and the MP3 as an AudioClip. The code loads them by the Resources keys `ForgottenBuild/THE_EYE` and `ForgottenBuild/E200_FakeDespawn`.

## Runtime behaviour

- The installer waits for the local Fusion player, the lobby root, and both assets.
- It clones the local player's Gilla avatar as a visual-only Lurker, darkens it, stretches the arm bones, and adds a local trigger collider.
- Touching it only reacts to `NetworkApe.Local`.
- The Lurker and other `MonsterNet` monsters are hidden/silenced on that player's client only. No Fusion NetworkObject is despawned and no room state is changed.
- Local lights are disabled while player-rig lights are preserved.
- THE EYE appears behind the player's view. Looking at it hides the sprite and plays the supplied one-shot audio.
- The blackout and monster silence intentionally remain after THE EYE is seen.

## Multiplayer isolation

The Lurker clone and encounter sequence are local GameObjects. They are not spawned through Fusion, do not modify Photon/Fusion room properties, and do not affect other players' clients.
