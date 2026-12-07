using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DesktopCommanderManager;

// Monthly quota snapshot; old percentage-only files remain readable.
// Counts are never inferred from a rounded percentage.
internal sealed record UsageSnapshot(int Percent,DateTimeOffset UpdatedUtc,string Source,long? Used=null,long? Limit=null,string? Reset=null)
{
    internal bool HasCounts => Used is >=0 && Limit is >0;
    internal bool IsValid(DateTimeOffset now) =>
        Percent is >=0 and <=100 && UpdatedUtc.Year>=2020 && UpdatedUtc<=now.AddMinutes(5) &&
        !string.IsNullOrWhiteSpace(Source) &&
        (Used is null && Limit is null || HasCounts && Percent==UsageCardParser.Remaining(Used!.Value,Limit!.Value));
    internal bool IsCurrentMonth(DateTimeOffset now) => UpdatedUtc.UtcDateTime.Year==now.UtcDateTime.Year && UpdatedUtc.UtcDateTime.Month==now.UtcDateTime.Month;
    internal static UsageSnapshot? Read(string path,DateTimeOffset now)
    {
        try
        {
            var snapshot=JsonSerializer.Deserialize<UsageSnapshot>(File.ReadAllText(path),new JsonSerializerOptions {PropertyNameCaseInsensitive=true});
            return snapshot is not null && snapshot.IsValid(now)?snapshot:null;
        }
        catch{return null;}
    }
    internal void Save(string path)
    {
        var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllText(tmp,JsonSerializer.Serialize(this));File.Move(tmp,path,true);}
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}

internal static class UsageCardParser
{
    // Match the visible Usage dashboard card, not a generic percentage.
    const string Number=@"(?:\d{1,3}(?:[,\u00a0 ]\d{3})+|\d+)";
    static readonly Regex Counts=new(@"\b(?<used>"+Number+@")\s+of\s+(?<limit>"+Number+@")\s+this\s+month\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Regex Reset=new(@"\bResets\s+on\s+(?<date>[A-Za-z]{3,9}\s+\d{1,2}(?:,\s*\d{4})?)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static long? Count(string value)=>long.TryParse(Regex.Replace(value,@"[,\u00a0 ]",""),NumberStyles.None,CultureInfo.InvariantCulture,out long n)?n:null;
    internal static int Remaining(long used,long limit)=>(int)Math.Clamp(Math.Round(100m*(1m-(decimal)used/limit),MidpointRounding.AwayFromZero),0m,100m);
    internal static UsageSnapshot? Parse(string? text,DateTimeOffset now)
    {
        if(string.IsNullOrWhiteSpace(text)||text.Length>2000||!Regex.IsMatch(text,@"\bTool\s+calls\b",RegexOptions.IgnoreCase))return null;
        var matches=Counts.Matches(text);
        if(matches.Count!=1)return null;
        var used=Count(matches[0].Groups["used"].Value);
        var limit=Count(matches[0].Groups["limit"].Value);
        if(used is null || limit is null || used<0 || limit<=0)return null;
        var reset=Reset.Match(text);
        return new(Remaining(used.Value,limit.Value),now,"Official Usage dashboard",used,limit,reset.Success?reset.Groups["date"].Value:null);
    }
}
