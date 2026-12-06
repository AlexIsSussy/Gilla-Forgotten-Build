# GILLA: THE FORGOTTEN BUILD — first code milestone

This folder contains original, optional ARG systems. They are deliberately isolated from Gilla's existing scripts.

## Included
- `Core/ARGDirector.cs`: local chapter progression saved with PlayerPrefs.
- `Events/ParanormalEventManager.cs`: timed ambience events (light flicker/audio hooks).
- `Evidence/EvidenceCollectible.cs`: trigger-based evidence pickup saved locally.

## Unity setup (requires the Unity Editor)
1. Let Unity import the scripts.
2. In a scene, create an empty GameObject named `ForgottenBuildSystems`.
3. Add `ARGDirector` and `ParanormalEventManager`.
4. Add a Collider to each evidence object, enable Is Trigger, add `EvidenceCollectible`, and ensure the player collider is tagged `Player`.
5. Assign optional lights/audio clips and connect UnityEvents in the Inspector.

## Current limits
- This milestone is local/single-player only. It does not claim Photon multiplayer synchronization.
- No existing Gilla scene, prefab, asset, or original gameplay script is modified.
- These scripts have not been compiled or play-tested in Unity yet.
- Unity Editor scene wiring and a Quest Android build still require a real Unity Editor/build pipeline.
