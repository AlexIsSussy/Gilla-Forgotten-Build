# GILLA: THE FORGOTTEN BUILD — code milestones

This folder contains original, optional ARG systems. They are deliberately isolated from Gilla's existing gameplay scripts except for the small optional Fusion RPC extension in `NetworkApe.ForgottenBuild.cs`.

## Included
- `Core/ARGDirector.cs`: local chapter progression saved with PlayerPrefs; exposes a C# chapter-change event.
- `Core/InvestigationProgression.cs`: unlocks chapters when configured evidence sets have been collected; safely binds to the director after scene initialization.
- `Events/ParanormalEventManager.cs`: timed ambience events (light flicker/audio hooks).
- `Events/CorruptionController.cs`: chapter-driven decorative object toggles, light intensity changes, and ambient volume changes.
- `Evidence/EvidenceCollectible.cs`: trigger-based evidence pickup saved locally and announced through a collection event; duplicate network evidence is ignored.
- `Events/ForgottenBuildNetworkRelay.cs`: optional bridge that broadcasts evidence discoveries through the existing Gilla Photon Fusion player object.
- `Networking/NetworkedARGEventRelay.cs`: optional Fusion NetworkBehaviour for master-client chapter state and paranormal-event IDs. It must be attached to a NetworkObject prefab that the master client actually spawns; it does not spawn itself.
- `../Assembly-CSharp/NetworkApe.ForgottenBuild.cs`: adds the Fusion RPC used by the evidence relay.
- `Observer/ObserverAI.cs`: optional local Observer appearance, stalking, watching, and disappearance behaviour.
- `Computer/SecretCommandSystem.cs`: local story terminal with chapter-locked fictional archive commands.
- `Audio/AudioAnomalyManager.cs`: randomized audio clues gated by chapter.

## Unity setup (requires the Unity Editor)
1. Let Unity import the scripts.
2. In a scene, create an empty GameObject named `ForgottenBuildSystems`.
3. Add `ARGDirector`, `InvestigationProgression`, `ParanormalEventManager`, `AudioAnomalyManager`, and `CorruptionController` as needed.
4. Add `ForgottenBuildNetworkRelay` to the same systems GameObject if shared evidence is wanted. In `Evidence IDs To Sync`, list every evidence ID used in the level; this lets saved discoveries be sent when a player joins or reconnects.
5. In `InvestigationProgression`, add a requirement entry for each chapter to unlock. Set its chapter number and enter the exact Evidence ID values used on the corresponding `EvidenceCollectible` objects. Each requirement must contain at least one evidence ID. Sequential mode requires the next chapter's evidence before advancing.
6. For audio anomalies, add an AudioSource and assign it to AudioAnomalyManager. Add clips to chapter entries and choose each entry's minimum chapter. For 3D sound, configure the AudioSource spatial blend and distance settings.
7. For corruption stages, add entries for chapters 0–5 and assign only decorative objects/lights/audio. Objects not listed in a stage are left unchanged.
8. Add an Observer model GameObject and the `ObserverAI` component. Assign the player Transform to Target. A NavMeshAgent is optional; if used, bake a NavMesh and ensure the Observer starts on it.
9. Add a terminal GameObject and `SecretCommandSystem`. Connect a UI input field's submit action to `SubmitCommand(string)` and connect the `onOutput` UnityEvent to a text display method.
10. Add a Collider to each evidence object, enable Is Trigger, add `EvidenceCollectible`, and ensure the player collider is tagged `Player`.

## Multiplayer behaviour and limits
- The evidence relay uses the project's existing Photon Fusion `NetworkApe` player object and an all-peers RPC. It does not create a second NetworkRunner or alter the existing room-joining flow.
- Evidence discoveries are copied into each connected peer's local PlayerPrefs. The configured evidence ID allowlist is used for validation and periodically re-broadcast so late joiners can catch up; newly collected evidence is sent immediately.
- Chapter unlocking is still evaluated locally on each peer from the received evidence IDs. This is cooperative event replication, not an authoritative anti-cheat system: a peer can report an allowlisted evidence ID.
- `NetworkedARGEventRelay` provides a master-client-owned replicated chapter value and event sequence for peers to react to. It is a reusable relay component only; it is not yet connected to the scene, spawned by `NetworkBootstrap`, or wired into Observer AI/corruption/endings.
- The existing `NetworkBootstrap` already contains the Photon Voice integration: it creates a `FusionVoiceClient` beside the existing `NetworkRunner`, assigns its Inspector-configured `Recorder` as `PrimaryRecorder`, and routes microphone level into the existing `MicLevel`. Do not add a second voice client or recorder. The scene's `NetworkBootstrap.voice` field must reference the intended Recorder component; the existing component still needs a live Quest test with microphone permission.
- In the checked-in Photon Voice SDK, `FusionVoiceClient.InstantiateSpeakerForRemoteVoice` falls back to instantiating a Speaker on the runner GameObject when the Recorder has no `VoiceNetworkObject` user data. Gilla's `NetworkApe` exposes a `VoiceOut` AudioSource lookup at `head/Voice`, but the repository snapshot contains no `.prefab` or `.unity` files to verify player-prefab Speaker wiring. Therefore avatar-local 3D voice playback is not confirmed; do not add a second Recorder or blindly attach another Speaker. A proper spatial-audio change needs the actual player prefab/scene and a Unity runtime test.
- There is not yet synchronized Observer movement/AI, synchronized corruption presentation, or synchronized endings.
- The relay must be added to a loaded scene and configured in the Unity Inspector; source code alone does not activate it.
- `Assets/Resources/PhotonAppSettings.asset` now contains the supplied Photon Fusion and Photon Voice App IDs; Photon Chat remains blank because it is not required for the existing voice path. The saved values have been fetched back from GitHub and verified, but the credentials have not been tested against live Photon services.
- Terminal commands are fictional in-game story commands; they do not execute operating-system commands.
- PlayerPrefs is local storage and is not encrypted; do not store sensitive information there.
- Corruption changes are limited to assigned decorative objects, lights, and ambient audio; they do not rewrite game assets or files.
- No existing Gilla scene or prefab has been edited by these source-code commits.
- The scripts have been committed and retrieved from GitHub for content verification, but have not been compiled or play-tested in Unity.
- Unity Editor scene wiring, Quest Android configuration, and a Quest build still require a real Unity Editor/build pipeline.

## Networked Lurker (new optional NPC)
- `Networking/NetworkedLurker.cs` is a separate Fusion `NetworkBehaviour`. The current Shared Mode master client drives its stalking movement and increments a replicated stinger sequence; Fusion's `NetworkTransform` carries its root transform to the other players.
- The NPC copies only the visual child referenced by `NetworkApe.ape` from the existing player prefab. It disables MonoBehaviours on that visual-only clone, then stretches the arm bones/mesh on the clone. It does not spawn a second `NetworkApe`, change player movement, or edit the live player model.
- `Networking/NetworkedLurkerDirector.cs` is a scene-side spawner. Only `NetworkBootstrap.Instance.Runner.IsSharedModeMasterClient` may spawn; it counts live Lurkers before spawning and defaults to one at a time. It requires Gilla's existing `GillaPlaces.AreaNamed("the base")` bounds, samples only the walkable NavMesh inside those bounds, and accepts a spawn only when solid cover blocks line of sight from every connected player. It fails closed rather than spawning outdoors, in water, or outside the lobby/base.
- **Prefab setup is still required in Unity:** create a new empty prefab root, add Fusion `NetworkObject`, Fusion `NetworkTransform`, and `NetworkedLurker`. Do not put `NetworkApe` or `NetworkBootstrap` on this NPC prefab. Assign the existing `NetworkApe` prefab asset to `Player Model Source`; assign an optional looping 3D ambience AudioSource and a separate 3D stinger AudioSource plus eerie stinger clips. Add the new NPC prefab to the Fusion Network Project Config prefab table so `Runner.Spawn` can resolve it.
- In the loaded gameplay scene, add `NetworkedLurkerDirector` to the existing `ForgottenBuildSystems` object (or another ordinary scene object) and assign the new NPC NetworkObject prefab. Leave the existing `NetworkBootstrap`, player prefab, `MonsterDirector`, and room-joining setup unchanged. Lurker movement also follows complete NavMesh paths inside the same base bounds, so it will not chase players into the water or outside the lobby/base.
- The prefab's `NetworkTransform` is required for remote players to see the same movement. Audio clips are Inspector assignments; no copyrighted game music or placeholder recording is bundled.
- This source-only change is not yet compiled or tested in Unity/Quest. The scene and prefab wiring, Fusion prefab-table registration, build, and two-headset multiplayer test remain required. Until those steps are complete, the feature is not active in the APK.
