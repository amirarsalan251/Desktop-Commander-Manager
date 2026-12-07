using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace DesktopCommanderManager;

// A gated helper starts no children until Manager has successfully assigned it to its job.
internal static class AgentHost
{
    private const string Mode = "--agent-host";

    private sealed record LaunchRequest(string FileName, string Arguments, string[] ArgumentList, string WorkingDirectory);

    public static bool IsHostRequest(string[] args) => args.Length == 1 && args[0] == Mode;

    public static ProcessStartInfo Build(ProcessStartInfo target)
    {
        var path = Environment.ProcessPath ?? throw new InvalidOperationException("Cannot locate the Manager executable.");
        var host = new ProcessStartInfo(path)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = target.WorkingDirectory
        };
        if (Path.GetFileNameWithoutExtension(path).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            host.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, Assembly.GetEntryAssembly()!.GetName().Name + ".dll"));
        host.ArgumentList.Add(Mode);
        host.Environment.Clear();
        foreach (var entry in target.Environment) host.Environment[entry.Key] = entry.Value;
        return host;
    }

    public static void Release(Process host, ProcessStartInfo target)
    {
        // Only launch details travel over the pipe; proxy credentials remain in inherited environment.
        var request = new LaunchRequest(target.FileName, target.Arguments, target.ArgumentList.ToArray(), target.WorkingDirectory);
        host.StandardInput.WriteLine(JsonSerializer.Serialize(request));
        host.StandardInput.Close();
    }

    public static async Task<int> RunAsync()
    {
        try
        {
            using var input = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8);
            var line = await input.ReadLineAsync();
            if (string.IsNullOrWhiteSpace(line)) return 2; // No authorization, no child.
            var request = JsonSerializer.Deserialize<LaunchRequest>(line) ?? throw new InvalidOperationException("Missing Agent launch request.");
            var target = new ProcessStartInfo(request.FileName)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                WorkingDirectory = request.WorkingDirectory
            };
            if (request.ArgumentList.Length == 0) target.Arguments = request.Arguments;
            else foreach (var arg in request.ArgumentList) target.ArgumentList.Add(arg);
            using var child = Process.Start(target) ?? throw new InvalidOperationException("Could not launch Agent.");
            using var output = Console.OpenStandardOutput();
            using var errors = Console.OpenStandardError();
            var stdout = child.StandardOutput.BaseStream.CopyToAsync(output);
            var stderr = child.StandardError.BaseStream.CopyToAsync(errors);
            await child.WaitForExitAsync();
            // A crashed launcher can leave descendants holding its pipes. Never wait indefinitely;
            // Manager's job cleanup then terminates the remaining descendants.
            var copies = Task.WhenAll(stdout, stderr);
            if (await Task.WhenAny(copies, Task.Delay(1000)) == copies) await copies;
            return child.ExitCode;
        }
        catch (Exception)
        {
            // Do not leak command line, environment, or authentication details to the log.
            try { using var stderr = new StreamWriter(Console.OpenStandardError()) { AutoFlush = true }; stderr.WriteLine("Agent host could not launch or monitor the Agent."); } catch { }
            return 1;
        }
    }
}
