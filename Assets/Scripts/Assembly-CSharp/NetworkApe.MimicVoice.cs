using Fusion;

public partial class NetworkApe
{
    [Networked] public NetworkBool MimicVoiceConsent { get; private set; }

    public void SetLocalMimicVoiceConsent(bool enabled)
    {
        if (Object != null && Object.IsValid && Object.HasStateAuthority)
            MimicVoiceConsent = enabled;
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_MimicStoleIdentity(int victimPlayerId, UnityEngine.Vector3 mimicPosition)
    {
        GillaAnalogBroadcastMonster.ApplyStolenIdentity(victimPlayerId, mimicPosition);
    }
}
