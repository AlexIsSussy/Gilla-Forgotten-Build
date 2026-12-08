using UnityEngine;

/// <summary>
/// Retired duplicate installer. LurkerEncounterInstaller is the single active
/// installer for the Main lobby; keeping this type avoids breaking old scene
/// references while preventing a second local Lurker from spawning.
/// </summary>
public sealed class LurkerLobbyInstaller : MonoBehaviour
{
    // Intentionally empty. The active installer is LurkerEncounterInstaller.
}
