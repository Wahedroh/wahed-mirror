namespace WahedMirror.Core;

/// <summary>Arguments for `netsh` that allow uxplay.exe inbound on private networks.</summary>
public static class FirewallCommand
{
    public const string RuleName = "Wahed Mirror";

    public static string NetshArgs(string uxplayExePath) =>
        $"advfirewall firewall add rule name=\"{RuleName}\" dir=in action=allow program=\"{uxplayExePath}\" enable=yes profile=private";
}
