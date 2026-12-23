using Fusion;

public partial class NetworkApe
{
    [Networked] public NetworkBool MimicVoiceConsent { get; private set; }

    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    public void RPC_SetMimicVoiceConsent(NetworkBool enabled)
    {
        MimicVoiceConsent = enabled;
    }
}
