using System.Diagnostics;
using System.Net;
using System.Net.Http;

namespace DesktopCommanderManager;

internal sealed record ProxyRoute(string Name, string Scheme, string Host, int Port, string User, string Password)
{
    public Uri Endpoint
    {
        get
        {
            if (Scheme is not ("http" or "https")) throw new InvalidOperationException($"{Name}: invalid protocol.");
            var host=Host.Trim().Trim('[',']');
            if (Uri.CheckHostName(host)==UriHostNameType.Unknown || Port is <1 or >65535)
                throw new InvalidOperationException($"{Name}: invalid host or port.");
            return new UriBuilder(Scheme,host,Port).Uri;
        }
    }

    public string EnvironmentUri
    {
        get
        {
            var uri=new UriBuilder(Endpoint);
            if (!string.IsNullOrEmpty(User)) { uri.UserName=Uri.EscapeDataString(User); uri.Password=Uri.EscapeDataString(Password); }
            return uri.Uri.AbsoluteUri;
        }
    }

    public string DisplayName => $"{Name}: {Endpoint.Host}:{Port}";
    public WebProxy CreateWebProxy()
    {
        var proxy=new WebProxy(Endpoint);
        if (!string.IsNullOrEmpty(User)) proxy.Credentials=new NetworkCredential(User,Password);
        return proxy;
    }
    public override string ToString() => Name; // Never include credentials.
}

internal sealed record RouteProbe(bool Reachable, string Message);
internal static class ConnectionRoutes
{
    internal const int FailoverThreshold=3;
    internal static async Task<ProxyRoute?> SelectAsync(IReadOnlyList<ProxyRoute> routes, Func<ProxyRoute,Task<RouteProbe>> probe)
    {
        foreach(var route in routes)
            if ((await probe(route)).Reachable) return route;
        return null;
    }

    internal static bool IsReachableStatus(HttpStatusCode status)
    {
        int code=(int)status;
        // A real origin response (including an auth or not-found response) is reachability,
        // not proof of MCP availability. Proxy auth, timeouts and 5xx are failures.
        return code>=200 && code<500 && code is not (407 or 408);
    }

    internal static async Task<RouteProbe> ProbeAsync(ProxyRoute? route, CancellationToken cancellationToken=default)
    {
        var watch=Stopwatch.StartNew();
        try
        {
            using var handler=new HttpClientHandler { UseProxy=route is not null, AllowAutoRedirect=false };
            if(route is not null) handler.Proxy=route.CreateWebProxy();
            using var http=new HttpClient(handler) { Timeout=TimeSpan.FromSeconds(10) };
            using var response=await http.GetAsync("https://mcp.desktopcommander.app/api/mcp-info",HttpCompletionOption.ResponseHeadersRead,cancellationToken);
            return new(IsReachableStatus(response.StatusCode),$"HTTPS {(int)response.StatusCode}, {watch.ElapsedMilliseconds} ms");
        }
        catch (OperationCanceledException) { return new(false,"HTTPS timed out or cancelled"); }
        catch { return new(false,"HTTPS connection failed"); }
    }
}

internal sealed record VpnProfile(string Name,string Status,bool AllUsers,bool SplitTunnel,bool ApplicationOnly=false,bool SafeRoutes=false)
{
    internal bool Ready => ApplicationOnly && SplitTunnel && !AllUsers && Status=="Connected" && SafeRoutes;
    public override string ToString() => ApplicationOnly?"Desktop Commander — Application Only":Name;
}