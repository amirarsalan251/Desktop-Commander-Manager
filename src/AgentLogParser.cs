using System.Text.RegularExpressions;

namespace DesktopCommanderManager;

internal enum AgentSignal { None, Ready, Connecting, Degraded, ToolReceived, ToolCompleted, Identity, SessionRestored }
internal sealed record AgentLogEvent(string Level,string Message,AgentSignal Signal=AgentSignal.None,string? IdentityKey=null,string? IdentityValue=null);

// The remote agent prints JSON arguments and results to stdout. Only the fixed
// envelope of an agent event is allowed to drive health; never inspect payloads
// for status keywords or expose commands/results in the Manager Activity Log.
internal static class AgentLogParser
{
    static readonly Regex Ansi=new(@"\x1B\[[0-?]*[ -/]*[@-~]",RegexOptions.Compiled);
    static readonly Regex Prefix=new(@"^(?:\s+|\[\d{2}:\d{2}:\d{2}(?:\.\d+)?\]\s*|[^\x20-\x7E]+|-\s+|\+\s+)+",RegexOptions.Compiled);
    static readonly Regex Incoming=new(@"^Received tool call \S+:\s*([\w.-]+)(?:\s|$)",RegexOptions.IgnoreCase|RegexOptions.Compiled);
    static readonly Regex Completed=new(@"^Tool call ([\w.-]+) completed:\s*$",RegexOptions.IgnoreCase|RegexOptions.Compiled);
    static readonly Regex Failed=new(@"^Tool call ([\w.-]+) failed:",RegexOptions.IgnoreCase|RegexOptions.Compiled);
    static readonly Regex Identity=new(@"^(Device ID|Device Name|User):\s*(.+)$",RegexOptions.IgnoreCase|RegexOptions.Compiled);

    internal static AgentLogEvent? Parse(string raw)
    {
        string line=Prefix.Replace(Ansi.Replace(raw,"").Trim(),"").Trim();
        if(line.Length==0)return null;
        bool Starts(string text)=>line.StartsWith(text,StringComparison.OrdinalIgnoreCase);
        var match=Incoming.Match(line);
        if(match.Success)return new("INFO","Tool received: "+match.Groups[1].Value,AgentSignal.ToolReceived);
        match=Completed.Match(line);
        if(match.Success)return new("SUCCESS","Tool completed locally: "+match.Groups[1].Value,AgentSignal.ToolCompleted);
        match=Failed.Match(line);
        if(match.Success)return new("WARN","Tool failed: "+match.Groups[1].Value);
        // Unknown tool names, metadata, JSON responses, errors and debugging
        // can contain arbitrary user content. Suppress instead of guessing.
        if(Starts("Received tool call") || Starts("Tool call ") || Starts("Calling MCP tool") ||
           Starts("Error executing tool") || Starts("Tool call error details") ||
           line.StartsWith('{') || (line.StartsWith('[') && !Starts("[MQTT]") && !Starts("[Broadcast]") && !Starts("[DEBUG]")))
            return null;
        if(Starts("[DEBUG] Failed to update call result"))
            return new("WARN","Agent could not store the tool result",AgentSignal.Degraded);
        if(Starts("[DEBUG]"))return null;
        match=Identity.Match(line);
        if(match.Success)return new("INFO",match.Groups[1].Value+" received",AgentSignal.Identity,match.Groups[1].Value,match.Groups[2].Value);
        if(Starts("Device ready:") || Starts("Device ready (device ") || string.Equals(line,"Device ready",StringComparison.OrdinalIgnoreCase) ||
           string.Equals(line,"Desktop Commander Remote is connected",StringComparison.OrdinalIgnoreCase))
            return new("SUCCESS","Agent reports ready",AgentSignal.Ready);
        if(Starts("Channel subscribed"))
            return new("SUCCESS","Realtime channel subscribed");
        if(Starts("Device registered, but NOT reachable") || Starts("Realtime channel is not open") ||
           Starts("Channel closed") || Starts("Channel subscription timed out") ||
           Starts("Connection lost") || Starts("No response from device"))
            return new("WARN",line,AgentSignal.Degraded);
        if(Starts("Recreating channel") || Starts("Connecting to Remote MCP") || Starts("Reconnecting") || Starts("Device marked as online"))
            return new("INFO",line,AgentSignal.Connecting);
        if(Starts("Session restored") || Starts("Remote session restored"))
            return new("SUCCESS","Agent session restored",AgentSignal.SessionRestored);
        if(Starts("Presence not acknowledged") || Starts("[MQTT]") || Starts("[Broadcast]"))
            return new("WARN",line); // Optional transport/presence diagnostics are not a channel failure.
        return new("INFO",line.Length>1000?line[..1000]+" ...":line);
    }
}
