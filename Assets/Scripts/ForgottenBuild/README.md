# GILLA: THE FORGOTTEN BUILD — code milestones

This folder contains original, optional ARG systems. They are deliberately isolated from Gilla's existing scripts.

## Included
- `Core/ARGDirector.cs`: local chapter progression saved with PlayerPrefs.
- `Events/ParanormalEventManager.cs`: timed ambience events (light flicker/audio hooks).
- `Evidence/EvidenceCollectible.cs`: trigger-based evidence pickup saved locally.
- `Observer/ObserverAI.cs`: optional local Observer appearance, stalking, watching, and disappearance behaviour.
- `Computer/SecretCommandSystem.cs`: local story terminal with chapter-locked fictional archive commands.

## Unity setup (requires the Unity Editor)
1. Let Unity import the scripts.
2. In a scene, create an empty GameObject named `ForgottenBuildSystems`.
3. Add `ARGDirector` and `ParanormalEventManager`.
4. Add an Observer model GameObject and the `ObserverAI` component. Assign the player Transform to Target. A NavMeshAgent is optional; if used, bake a NavMesh and ensure the Observer starts on it.
5. Add a terminal GameObject and `SecretCommandSystem`. Connect a UI input field's submit action to `SubmitCommand(string)` and connect the `onOutput` UnityEvent to a text display method.
6. Add a Collider to each evidence object, enable Is Trigger, add `EvidenceCollectible`, and ensure the player collider is tagged `Player`.
7. Assign optional lights/audio clips and connect UnityEvents in the Inspector.

## Current limits
- These systems are local/single-player. They do not claim Photon multiplayer synchronization.
- Terminal commands are fictional in-game story commands; they do not execute operating-system commands.
- No existing Gilla scene, prefab, asset, or original gameplay script is modified.
- The scripts have been committed and retrieved from GitHub for content verification, but have not been compiled or play-tested in Unity.
- Unity Editor scene wiring, Quest Android configuration, and a Quest build still require a real Unity Editor/build pipeline.
