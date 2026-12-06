# GILLA: THE FORGOTTEN BUILD — code milestones

This folder contains original, optional ARG systems. They are deliberately isolated from Gilla's existing scripts.

## Included
- `Core/ARGDirector.cs`: local chapter progression saved with PlayerPrefs; exposes a C# chapter-change event.
- `Core/InvestigationProgression.cs`: automatically unlocks chapters when configured evidence sets have been collected.
- `Events/ParanormalEventManager.cs`: timed ambience events (light flicker/audio hooks).
- `Events/CorruptionController.cs`: chapter-driven decorative object toggles, light intensity changes, and ambient volume changes.
- `Evidence/EvidenceCollectible.cs`: trigger-based evidence pickup saved locally and announced through a collection event.
- `Observer/ObserverAI.cs`: optional local Observer appearance, stalking, watching, and disappearance behaviour.
- `Computer/SecretCommandSystem.cs`: local story terminal with chapter-locked fictional archive commands.
- `Audio/AudioAnomalyManager.cs`: randomized audio clues gated by chapter.

## Unity setup (requires the Unity Editor)
1. Let Unity import the scripts.
2. In a scene, create an empty GameObject named `ForgottenBuildSystems`.
3. Add `ARGDirector`, `InvestigationProgression`, `ParanormalEventManager`, `AudioAnomalyManager`, and `CorruptionController` as needed.
4. In `InvestigationProgression`, add a requirement entry for each chapter to unlock. Set its chapter number and enter the exact Evidence ID values used on the corresponding `EvidenceCollectible` objects. Each requirement must contain at least one evidence ID. Sequential mode requires the next chapter's evidence before advancing.
5. For audio anomalies, add an AudioSource and assign it to AudioAnomalyManager. Add clips to chapter entries and choose each entry's minimum chapter. For 3D sound, configure the AudioSource spatial blend and distance settings.
6. For corruption stages, add entries for chapters 0–5 and assign only decorative objects/lights/audio. Objects not listed in a stage are left unchanged.
7. Add an Observer model GameObject and the `ObserverAI` component. Assign the player Transform to Target. A NavMeshAgent is optional; if used, bake a NavMesh and ensure the Observer starts on it.
8. Add a terminal GameObject and `SecretCommandSystem`. Connect a UI input field's submit action to `SubmitCommand(string)` and connect the `onOutput` UnityEvent to a text display method.
9. Add a Collider to each evidence object, enable Is Trigger, add `EvidenceCollectible`, and ensure the player collider is tagged `Player`.

## Current limits
- These systems are local/single-player. They do not claim Photon multiplayer synchronization.
- Terminal commands are fictional in-game story commands; they do not execute operating-system commands.
- Evidence and chapter progress use Unity PlayerPrefs, which is local storage and is not encrypted; do not store sensitive information there.
- Corruption changes are limited to assigned decorative objects, lights, and ambient audio; they do not rewrite game assets or files.
- No existing Gilla scene, prefab, asset, or original gameplay script is modified.
- The scripts have been committed and retrieved from GitHub for content verification, but have not been compiled or play-tested in Unity.
- Unity Editor scene wiring, Quest Android configuration, and a Quest build still require a real Unity Editor/build pipeline.
