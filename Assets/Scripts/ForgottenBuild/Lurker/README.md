# Lurker → THE EYE local encounter

`LurkerEncounterInstaller` is the single active runtime installer for the `Main` scene. It looks for the lobby anchor (`Mode lobby 13` or `ModeLobby`) and creates local-only Lurker decoys at lobby corners after the local Fusion avatar is ready. The retired `LurkerLobbyInstaller` is intentionally inert so it cannot create duplicate encounters.

## Optional custom assets

The encounter can run without custom assets using a generated placeholder eye sprite. To use the supplied 2D Eye image, import it at:

- `Assets/Resources/ForgottenBuild/THE_EYE.png` — set Texture Type to Sprite (2D and UI)

To use the supplied E-200 fake despawn sound, import it at:

- `Assets/Resources/ForgottenBuild/E200_FakeDespawn.mp3` — Unity imports it as an AudioClip

The scripts load these Resources keys: `ForgottenBuild/THE_EYE` and `ForgottenBuild/E200_FakeDespawn`. The installer now requests those exact keys, and its setup method preserves the assets loaded by `Awake` rather than accidentally replacing them with null references. If the custom sprite is absent, a simple generated eye placeholder is used. If the audio is absent, the Eye still disappears when seen, but the reveal is silent until the clip is imported.

## Runtime behaviour

- The installer waits up to 45 seconds for the local Fusion player, then places four local Lurker decoys at the lobby bounds' corners.
- Each Lurker is a visual-only clone of the local Gilla avatar, darkened with elongated arm bones and a local trigger collider.
- Touching a Lurker triggers only on the local player's client.
- The touched Lurker and the other local decoys are hidden. Other `MonsterNet` monster renderers are hidden and their AudioSources stopped/muted locally.
- The blackout disables scene lights while preserving lights parented to the local player's rig, including the flashlight.
- THE EYE appears behind the local player's camera. Looking directly toward it hides the sprite and plays the optional reveal sound.
- The blackout and silence remain after THE EYE is seen.

## Multiplayer isolation and limitations

The encounter uses local GameObjects. It does not despawn Fusion NetworkObjects, modify Photon room state, or affect other players' clients. Monster AI/network objects may continue running invisibly on the local client; destroying shared network objects from one player's local trigger would disrupt multiplayer and is intentionally avoided.

The encounter scripts are committed, including a fix for the Resources lookup and a fix that prevents null setup arguments from overwriting loaded assets. The Lurker silence event also disables each monster's local `MonsterBrain` while leaving its Fusion `NetworkObject` alive, so the effect remains local to the player and does not mutate shared multiplayer state. The supplied custom sprite and MP3 still need to exist at the Resources paths above; they have not yet been committed as Unity-imported binary assets. This code has not yet been compiled or play-tested in Unity, and the Quest build must be tested.
