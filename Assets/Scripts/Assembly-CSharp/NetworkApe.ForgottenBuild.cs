using Fusion;

public partial class NetworkApe : NetworkBehaviour
{
    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_ForgottenBuildEvidence(string evidenceId)
    {
        ForgottenBuild.ForgottenBuildNetworkRelay.ApplyNetworkEvidence(evidenceId);
    }
}
