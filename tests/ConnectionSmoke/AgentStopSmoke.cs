using System.Diagnostics;
using System.Text;
using DesktopCommanderManager;

internal static class AgentStopSmoke
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(8);

    public static void Run(Action<bool,string> check)
    {
        // A separate process acts as an unrelated application. It must survive every Stop.
        using var unrelated = StartSleeper();
        try
        {
            Exercise(check, unrelated, false, false);
            Exercise(check, unrelated, true, false);
            Exercise(check, unrelated, false, true);
            Exercise(check, unrelated, false, false); // Restart after verified cleanup.
        }
        finally { if (!unrelated.HasExited) { unrelated.Kill(); unrelated.WaitForExit(3000); } }
    }


    public static void CheckButton(Action<bool,string> check)
    {
        using var f = new MainForm();
        var type = typeof(MainForm);
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        object? Get(string name) => type.GetField(name,flags)!.GetValue(f);
        void Set(string name,object? value) => type.GetField(name,flags)!.SetValue(f,value);
        Set("usageAutoRefresh",false);
        f.Show(); Application.DoEvents();
        ((System.Windows.Forms.Timer)Get("timer")!).Stop();
        var start = (Button)Get("start")!;
        var stop = (Button)Get("stop")!;
        var target = PowerShell("Start-Sleep -Seconds 90");
        var jobType = type.Assembly.GetType("DesktopCommanderManager.AgentProcessJob")!;
        using var job = (IDisposable)Activator.CreateInstance(jobType)!;
        using var host = Process.Start(HostInfo(target))!;
        using var observer = Process.GetProcessById(host.Id);
        try
        {
            jobType.GetMethod("Assign")!.Invoke(job,[host]);
            AgentHost.Release(host,target);
            var active = jobType.GetProperty("ActiveProcesses")!;
            check(SpinWait.SpinUntil(() => (uint)active.GetValue(job)! >= 2,Limit),"isolated UI test launched dummy Agent");
            Set("agentJob",job); Set("agent",host); Set("agentHostStarted",true); Set("agentHostAssigned",true);
            ((CheckBox)Get("autoRecover")!).Checked=true;
            start.Enabled=false; stop.Enabled=true;
            stop.PerformClick(); Application.DoEvents();
            check(Get("agent")==null && Get("agentJob")==null && start.Enabled && !stop.Enabled,"actual Stop button releases verified process job and enables Start");
            check(((Label)Get("status")!).Text=="Disconnected" && ((RichTextBox)Get("log")!).Text.Contains("zero owned processes remain"),"Stop displays Disconnected only after verified cleanup");
            check((bool)Get("recoverySuppressed")! && (DateTimeOffset)Get("nextRecovery")! == DateTimeOffset.MaxValue,"manual Stop suppresses automatic recovery");
            check(observer.WaitForExit((int)Limit.TotalMilliseconds),"Stop button terminated dummy Agent host");
            Set("starting",true);
            var generation=(int)Get("agentStartGeneration")!;
            stop.Enabled=true; stop.PerformClick(); Application.DoEvents();
            check((int)Get("agentStartGeneration")! != generation && !start.Enabled,"Stop cancels in-flight startup and keeps Start blocked until it completes");
            Set("starting",false);
        }
        finally
        {
            if (Get("agent")!=null) { stop.Enabled=true; stop.PerformClick(); }
            job.Dispose();
            if (!observer.HasExited) { observer.Kill(entireProcessTree:true); observer.WaitForExit(3000); }
            f.Close();
        }
    }

    private static ProcessStartInfo HostInfo(ProcessStartInfo target)
    {
        var info=AgentHost.Build(target);
        var exact=Environment.GetEnvironmentVariable("DCM_TEST_HOST");
        if (!string.IsNullOrWhiteSpace(exact)) { info.FileName=exact; info.ArgumentList.Clear(); info.ArgumentList.Add("--agent-host"); }
        return info;
    }

    private static ProcessStartInfo PowerShell(string script)
    {
        var target = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true };
        foreach (var arg in new[] { "-NoProfile", "-NonInteractive", "-Command", script }) target.ArgumentList.Add(arg);
        return target;
    }

    private static Process StartSleeper() => Process.Start(PowerShell("Start-Sleep -Seconds 90"))!;

    private static void Exercise(Action<bool,string> check, Process unrelated, bool launcherExits, bool closeHandle)
    {
        var script = "$child=Start-Process -FilePath powershell.exe -ArgumentList '-NoProfile -NonInteractive -Command Start-Sleep -Seconds 90' -WindowStyle Hidden -PassThru; " +
                     "[Console]::WriteLine('CHILD=' + $child.Id); [Console]::WriteLine('ENV=' + $env:DCM_LIFECYCLE_TEST); [Console]::Error.WriteLine('STDERR=ok'); " +
                     (launcherExits ? "exit 7" : "Start-Sleep -Seconds 90");
        var target = PowerShell(script);
        target.Environment["DCM_LIFECYCLE_TEST"] = "inherited";
        using var job = new AgentProcessJob();
        using var host = Process.Start(HostInfo(target))!;
        Process? child = null;
        try
        {
            var first = host.StandardOutput.ReadLineAsync();
            Thread.Sleep(200);
            check(!first.IsCompleted && job.ActiveProcesses == 0, "Agent startup gate blocks target before job authorization");
            job.Assign(host);
            check(job.ActiveProcesses == 1, "only gated host is present before launch");
            AgentHost.Release(host, target);
            var line = first.WaitAsync(Limit).GetAwaiter().GetResult();
            if (line is null || !line.StartsWith("CHILD=")) throw new Exception("dummy launcher did not start");
            child = Process.GetProcessById(int.Parse(line[6..]));
            check(host.StandardOutput.ReadLineAsync().WaitAsync(Limit).GetAwaiter().GetResult() == "ENV=inherited", "Agent host preserves inherited route environment");
            check(host.StandardError.ReadLineAsync().WaitAsync(Limit).GetAwaiter().GetResult() == "STDERR=ok", "Agent host forwards stderr");
            check(!child.HasExited, "dummy Agent child is running");
            if (launcherExits)
            {
                check(host.WaitForExit((int)Limit.TotalMilliseconds) && host.ExitCode == 7, "host preserves unexpected launcher exit code");
                check(job.ActiveProcesses >= 1 && !child.HasExited, "job retains orphan after launcher exit");
            }
            else check(job.ActiveProcesses >= 3, "job contains host, launcher and descendant");
            if (closeHandle)
            {
                job.Dispose();
                check(child.WaitForExit((int)Limit.TotalMilliseconds) && host.WaitForExit((int)Limit.TotalMilliseconds), "job handle close kills Agent tree after Manager exit");
            }
            else
            {
                check(job.TerminateAndWait(Limit) && job.ActiveProcesses == 0, "Stop verifies zero processes in the entire job");
                check(child.WaitForExit((int)Limit.TotalMilliseconds) && host.WaitForExit((int)Limit.TotalMilliseconds), "Stop terminates both host and descendant");
            }
            check(!unrelated.HasExited, "unrelated process remains running");
        }
        finally
        {
            job.Dispose();
            if (!host.HasExited) { host.Kill(entireProcessTree: true); host.WaitForExit(3000); }
            if (child is not null) { if (!child.HasExited) { child.Kill(); child.WaitForExit(3000); } child.Dispose(); }
        }
    }
}
