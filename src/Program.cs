namespace DesktopCommanderManager;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (AgentHost.IsHostRequest(args)) return AgentHost.RunAsync().GetAwaiter().GetResult();
        using var instance = new System.Threading.Mutex(true, "Local\\DesktopCommanderManager.SingleInstance", out var first);
        if (!first) { MessageBox.Show("Desktop Commander Manager is already running."); return 0; }
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
        return 0;
    }
}
