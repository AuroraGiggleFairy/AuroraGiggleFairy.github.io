// Shared capability flags that tell AGF mods what the other side supports.
public static class AgfCapabilityContract
{
    public const string ContractName = "agf.capability";
    public const int ContractVersion = 1;

    public const string TierServerBaseline = "server-baseline";
    public const string TierEnhancedClient = "enhanced-client";

    public const string FeatureScreamerAlertEnhancedV1 = "screameralert.enhanced.v1";
}
