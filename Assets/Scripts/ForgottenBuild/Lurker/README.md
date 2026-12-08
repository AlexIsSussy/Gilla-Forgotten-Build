# Lurker → THE EYE local encounter

The new `LurkerEyeSequence` component is designed for a Lurker root object in the lobby.

## Unity scene setup

1. Add `LurkerEyeSequence` to the Lurker root GameObject.
2. Add or keep a Collider on the Lurker and enable **Is Trigger**. Make sure the local player's body/hand colliders can enter it.
3. Assign the provided 2D THE EYE sprite to **Eye Sprite**.
4. Assign `Interminable Rooms E-200 Fake Despawn Sound.mp3` (imported as an AudioClip) to **Eye Reveal Sound**.
5. Keep the Lurker and its encounter in the lobby scene only.

## Behaviour and multiplayer safety

- Only `NetworkApe.Local` can trigger the sequence.
- The Lurker, monster visuals/audio, and lights are hidden or silenced on that player's client only. No Fusion NetworkObject is despawned, no room state is changed, and other players are not affected.
- The local player's head/rig lights are preserved so a flashlight attached to the player remains available.
- THE EYE is created as a local SpriteRenderer behind the player's view. Looking toward it makes it vanish and plays the assigned one-shot audio.
- The blackout and local monster silence intentionally remain after THE EYE is seen.

The script does not automatically create or position the Lurker in the lobby. Place the Lurker prefab at a corner/inside-lobby spawn point and wire its trigger in the Unity scene before building.
