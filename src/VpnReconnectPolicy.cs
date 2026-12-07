namespace DesktopCommanderManager;

// Single UI-thread state machine, driven by monotonic time rather than wall clock.
internal sealed class VpnReconnectPolicy
{
    internal const int DelayMs=3000;
    internal bool Armed {get;private set;}
    internal long? NextAttempt {get;private set;}
    internal bool Waiting=>NextAttempt.HasValue;
    internal void Arm(){Armed=true;NextAttempt=null;}
    internal void Disarm(){Armed=false;NextAttempt=null;}
    internal void Schedule(long now){if(Armed)NextAttempt=now+DelayMs;}
    internal bool Due(long now)=>Armed && NextAttempt is long due && now>=due;
    internal int SecondsLeft(long now)=>NextAttempt is long due?Math.Max(0,(int)Math.Ceiling((due-now)/1000d)):0;
    // Credentials, access and policy errors are not transient; stop to avoid lockouts.
    internal static bool CanRetry(uint code)=>code is 600 or 601 or 615 or 619 or 628 or 629 or 633 or 638 or 650 or 651 or 676 or 678 or 679 or 680 or 718 or 721 or 722 or 734 or 735 or 756 or 769 or 789 or 792 or 800 or 806 or 807 or 809 or 829;
    internal static bool HasActiveProfile(string output,string name)=>output.Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries).Any(line=>string.Equals(line.Trim(),name,StringComparison.OrdinalIgnoreCase));
    internal static async Task<AppVpnState> WaitForReadyAsync(Func<Task<AppVpnState>> inspect,Func<bool> cancelled,Func<Task>? delay=null)
    {
        delay??=()=>Task.Delay(1000);
        AppVpnState state=await inspect();
        for(int i=0;i<4 && !state.Ready && state.Verified && !state.UnsafeDefaultRoute && !cancelled();i++)
        {
            await delay();
            if(cancelled())break;
            state=await inspect();
        }
        return state;
    }
}
