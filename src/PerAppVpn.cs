using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;

namespace DesktopCommanderManager;

internal sealed record AppVpnState(bool Exists,bool Verified,string Status,bool SafeRoutes,bool UnsafeDefaultRoute=false)
{
    internal bool Ready => Exists && Verified && Status=="Connected" && SafeRoutes && !UnsafeDefaultRoute;
}

internal static class PerAppVpn
{
    internal static string ManagerPath => Path.GetFullPath(Application.ExecutablePath);
    internal static string InstallationId => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(ManagerPath.ToUpperInvariant())))[..16];
    internal static string ProfileName => "DCM-AppOnly-"+InstallationId;
    internal static string NodeRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DesktopCommanderManager","AgentRuntime",InstallationId);
    internal static string PrivateNode => Path.Combine(NodeRoot,"node.exe");
    internal static string SystemNode => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"nodejs","node.exe");
    internal static string NpxCli => Path.Combine(Path.GetDirectoryName(SystemNode)!,"node_modules","npm","bin","npx-cli.js");
    internal static string[] Apps => [ManagerPath, PrivateNode];

    internal static void PreparePrivateNode()
    {
        if(!File.Exists(SystemNode) || !File.Exists(NpxCli)) throw new InvalidOperationException("Install standard Node.js and npm before creating the application VPN.");
        Directory.CreateDirectory(NodeRoot);
        static string Hash(string f) { using var stream=File.OpenRead(f); return Convert.ToHexString(SHA256.HashData(stream)); }
        if(File.Exists(PrivateNode) && Hash(PrivateNode)==Hash(SystemNode))return;
        var temp=Path.Combine(NodeRoot,Guid.NewGuid().ToString("N")+".tmp");
        try
        {
            File.Copy(SystemNode,temp);
            if(Hash(temp)!=Hash(SystemNode))throw new InvalidOperationException("Private Node runtime verification failed.");
            File.Move(temp,PrivateNode,true);
        }
        finally {if(File.Exists(temp))File.Delete(temp);}
    }

    internal static void ConfigureLauncher(ProcessStartInfo psi,string version)
    {
        if(!File.Exists(PrivateNode) || !File.Exists(NpxCli))throw new InvalidOperationException("Private Agent runtime was not prepared.");
        psi.FileName=PrivateNode;
        psi.Arguments="";
        psi.ArgumentList.Clear();
        foreach(var arg in new[]{NpxCli,"--yes",$"@wonderwhy-er/desktop-commander@{version}","remote"})psi.ArgumentList.Add(arg);
        psi.Environment.TryGetValue("PATH",out var existing);
        psi.Environment["PATH"]=NodeRoot+Path.PathSeparator+existing;
        // Keep the app-specific Node first in PATH for npx package shims.
        psi.Environment["npm_config_scripts_prepend_node_path"]="true";
    }

    internal static string BuildProfileXml(string name,string server,string psk,IReadOnlyList<string> apps)
    {
        if(string.IsNullOrWhiteSpace(name) || Uri.CheckHostName(server.Trim())==UriHostNameType.Unknown)
            throw new ArgumentException("Enter a valid VPN server hostname or IP address.");
        if(string.IsNullOrWhiteSpace(psk) || psk.Length>256)throw new ArgumentException("Enter the L2TP/IPsec pre-shared key.");
        if(apps.Count!=2 || apps.Any(p=>!Path.IsPathFullyQualified(p) || !p.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)) || apps.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=apps.Count)
            throw new ArgumentException("An exact Manager and private Node executable path are required.");
        return new XElement("VPNProfile",
            new XElement("ProfileName",name),
            new XElement("RememberCredentials",false),
            new XElement("AlwaysOn",false),
            new XElement("LockDown",false),
            new XElement("DeviceTunnel",false),
            apps.Select(path=>new XElement("TrafficFilter",
                new XElement("App",new XElement("Id",path)),
                new XElement("RoutingPolicyType","ForceTunnel"))),
            new XElement("NativeProfile",
                new XElement("Servers",server.Trim()),
                new XElement("RoutingPolicyType","SplitTunnel"),
                new XElement("NativeProtocolType","L2TP"),
                new XElement("L2tpPsk",psk),
                new XElement("DisableClassBasedDefaultRoute",true),
                new XElement("Authentication",new XElement("UserMethod","MSChapv2"))))
            .ToString(SaveOptions.DisableFormatting);
    }

    internal static bool VerifyProfileXml(string? xml,IReadOnlyList<string> apps)
    {
        try
        {
            var root=XElement.Parse(xml??"");
            if(root.Name.LocalName!="VPNProfile")return false;
            var native=root.Elements("NativeProfile").Single();
            if((string?)native.Element("RoutingPolicyType")!="SplitTunnel" ||
               !string.Equals((string?)native.Element("NativeProtocolType"),"L2TP",StringComparison.OrdinalIgnoreCase) ||
               (bool?)native.Element("DisableClassBasedDefaultRoute")!=true)return false;
            // No global/default route, autotrigger, device tunnel, proxy, or global DNS rule.
            if(root.Elements().Any(x=>new[]{"Route","AppTrigger","DomainNameInformation","Proxy","PluginProfile","DnsSuffix"}.Contains(x.Name.LocalName)))return false;
            if(new[]{"AlwaysOn","LockDown","DeviceTunnel","RegisterDNS","ByPassForLocal"}.Any(n=>(bool?)root.Element(n)==true))return false;
            var filters=root.Elements("TrafficFilter").ToArray();
            if(filters.Length!=apps.Count || filters.Any(f=>f.Elements().Any(e=>e.Name.LocalName is not ("App" or "RoutingPolicyType" or "Direction")) || f.Elements("RoutingPolicyType").Count()!=1 || f.Elements("Direction").Count()>1 || (f.Element("Direction") is not null && (string?)f.Element("Direction")!="Outbound") || f.Elements("App").Count()!=1 ||
                f.Element("App")!.Elements().Count()!=1 || f.Element("App")!.Element("Id") is null ||
                (string?)f.Element("RoutingPolicyType")!="ForceTunnel"))return false;
            var actual=filters.Select(f=>(string)f.Element("App")!.Element("Id")!).ToArray();
            return actual.Distinct(StringComparer.OrdinalIgnoreCase).Count()==apps.Count &&
                new HashSet<string>(actual,StringComparer.OrdinalIgnoreCase).SetEquals(apps);
        }
        catch {return false;}
    }

    // This uses the documented VPNv2 user-profile provider. The PSK never appears on the
    // process command line or in the Manager's settings/logs; Windows stores it in the profile.
    const string Script="""
        $ErrorActionPreference='Stop'
        [Console]::InputEncoding=[Text.Encoding]::UTF8
        [Console]::OutputEncoding=[Text.Encoding]::UTF8
        $req=[Console]::In.ReadToEnd() | ConvertFrom-Json
        $ns='root\cimv2\mdm\dmmap'; $cls='MDM_VPNv2_01'
        $session=New-CimSession
        $opt=New-Object Microsoft.Management.Infrastructure.Options.CimOperationOptions
        $opt.SetCustomOption('PolicyPlatformContext_PrincipalContext_Type','PolicyPlatform_UserContext',$false)
        $opt.SetCustomOption('PolicyPlatformContext_PrincipalContext_Id',[Security.Principal.WindowsIdentity]::GetCurrent().User.Value,$false)
        try {
          $name=[string]$req.Name
          if($name -notmatch '^DCM-AppOnly-[A-F0-9]{16}$'){throw 'Invalid managed profile identifier'}
          function Get-ManagedInstance { @($session.EnumerateInstances($ns,$cls,$opt)|Where-Object InstanceID -eq $name) }
          $items=@(Get-ManagedInstance)
          $vpn=Get-VpnConnection -Name $name -ErrorAction SilentlyContinue
          $global=Get-VpnConnection -Name $name -AllUserConnection -ErrorAction SilentlyContinue
          if($req.Action -eq 'Create'){
            if($items.Count -ne 0 -or $null -ne $vpn -or $null -ne $global){throw 'Profile name already exists'}
            $entry=New-Object Microsoft.Management.Infrastructure.CimInstance $cls,$ns
            $entry.CimInstanceProperties.Add([Microsoft.Management.Infrastructure.CimProperty]::Create('ParentID','./Vendor/MSFT/VPNv2','String','Key'))
            $entry.CimInstanceProperties.Add([Microsoft.Management.Infrastructure.CimProperty]::Create('InstanceID',$name,'String','Key'))
            $entry.CimInstanceProperties.Add([Microsoft.Management.Infrastructure.CimProperty]::Create('ProfileXML',[Security.SecurityElement]::Escape([string]$req.Xml),'String','Property'))
            try { $null=$session.CreateInstance($ns,$entry,$opt) }
            catch {
              # Only a name checked absent immediately before creation, never an unrelated profile.
              foreach($item in @(Get-ManagedInstance)){try{$session.DeleteInstance($ns,$item,$opt)}catch{}}
              throw
            }
            $items=@(Get-ManagedInstance)
            $vpn=Get-VpnConnection -Name $name -ErrorAction Stop
          }
          if($req.Action -eq 'Remove'){
            if($items.Count -ne 1 -or $null -eq $vpn -or $vpn.ConnectionStatus -ne 'Disconnected' -or $null -ne $global){throw 'Managed disconnected profile required'}
            $session.DeleteInstance($ns,$items[0],$opt)
            $items=@(Get-ManagedInstance)
            $vpn=Get-VpnConnection -Name $name -ErrorAction SilentlyContinue
          }
          $policy=''
          if($items.Count -eq 1){
            $raw=[string]$items[0].ProfileXML
            if($raw -notmatch '<VPNProfile'){ $raw=[Net.WebUtility]::HtmlDecode($raw) }
            [xml]$x=$raw
            foreach($secret in @($x.SelectNodes('//L2tpPsk'))){$null=$secret.ParentNode.RemoveChild($secret)}
            $policy=$x.OuterXml
          }
          $safe=$false
          $unsafe=$false
          if($null -ne $vpn -and $vpn.ConnectionStatus -eq 'Connected'){
            # Do not accept a global default route on this VPN in the default network compartment.
            $interfaces=@(Get-NetIPInterface -InterfaceAlias $name -ErrorAction SilentlyContinue)
            if($interfaces.Count -gt 0){
              $ids=@($interfaces | Select-Object -ExpandProperty InterfaceIndex -Unique)
              $routes=@(Get-NetRoute -ErrorAction Stop | Where-Object { $ids -contains $_.InterfaceIndex })
              $unsafe=@($routes | Where-Object { $_.DestinationPrefix -in @('0.0.0.0/0','::/0') }).Count -gt 0
              $safe=-not $unsafe
            }
          }
          [pscustomobject]@{Exists=($items.Count -gt 0 -or $null -ne $vpn -or $null -ne $global);Native=($null -ne $vpn -and $null -eq $global -and $vpn.TunnelType -eq 'L2tp' -and $vpn.SplitTunneling);Status=([string]$vpn.ConnectionStatus);SafeRoutes=$safe;UnsafeDefaultRoute=$unsafe;Policy=$policy}|ConvertTo-Json -Compress
        } finally {$opt.Dispose();$session.Dispose()}
        """;

    sealed record PolicyReply(bool Exists,bool Native,string Status,bool SafeRoutes,string Policy,bool UnsafeDefaultRoute);
    static async Task<AppVpnState> RunAsync(string action,string name,string? xml,IReadOnlyList<string> apps)
    {
        var psi=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"WindowsPowerShell","v1.0","powershell.exe"))
        {
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardInputEncoding=new UTF8Encoding(false),StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
        };
        foreach(var arg in new[]{"-NoProfile","-NonInteractive","-Command",Script})psi.ArgumentList.Add(arg);
        using var process=Process.Start(psi)??throw new InvalidOperationException("Cannot access Windows VPN profile provider.");
        var output=process.StandardOutput.ReadToEndAsync();
        var error=process.StandardError.ReadToEndAsync();
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            await process.StandardInput.WriteAsync(JsonSerializer.Serialize(new { Action=action,Name=name,Xml=xml??"" }).AsMemory(),timeout.Token);
            process.StandardInput.Close();
            await process.WaitForExitAsync(timeout.Token);
        }
        catch(OperationCanceledException) {try{process.Kill();}catch{}throw new InvalidOperationException("Windows VPN profile operation timed out; refresh before retrying.");}
        await error; // Never surface provider output (it can contain the supplied XML).
        if(process.ExitCode!=0)throw new InvalidOperationException("Windows VPN policy operation failed. Run the Manager as administrator if required; refresh before retrying.");
        var reply=JsonSerializer.Deserialize<PolicyReply>((await output).Trim())??throw new InvalidOperationException("No VPN policy response.");
        return new(reply.Exists,reply.Native && VerifyProfileXml(reply.Policy,apps),reply.Status,reply.SafeRoutes,reply.UnsafeDefaultRoute);
    }

    internal static Task<AppVpnState> InspectAsync() => RunAsync("Read",ProfileName,null,Apps);
    internal static async Task<AppVpnState> CreateAsync(string server,string psk)
    {
        var prior=await InspectAsync();
        if(prior.Exists)throw new InvalidOperationException("An application VPN already exists. Remove the disconnected managed profile first.");
        PreparePrivateNode();
        var xml=BuildProfileXml(ProfileName,server,psk,Apps);
        var created=await RunAsync("Create",ProfileName,xml,Apps);
        if(!created.Verified || created.Status!="Disconnected")
        {
            if(created.Exists && created.Status=="Disconnected")try{await RunAsync("Remove",ProfileName,null,Apps);}catch{}
            throw new InvalidOperationException("Windows did not verify the exclusive VPN filters. The Agent will not start.");
        }
        return created;
    }

    internal static async Task RemoveAsync()
    {
        var current=await InspectAsync();
        if(!current.Verified || current.Status!="Disconnected")throw new InvalidOperationException("Only the disconnected, verified application profile can be removed here.");
        var after=await RunAsync("Remove",ProfileName,null,Apps);
        if(after.Exists)throw new InvalidOperationException("Profile still exists; refresh.");
    }

    // RASDIALPARAMSW, including modern SDK fields; ras.h uses pshpack4.h.
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode,Pack=4)]
    internal struct RasDialParameters
    {
        internal uint Size;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=257)] internal string Entry;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=129)] internal string Phone;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=129)] internal string Callback;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=257)] internal string Username;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=257)] internal string Password;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=16)] internal string Domain;
        internal uint SubEntry;
        internal UIntPtr CallbackId;
        internal uint IfIndex;
        internal IntPtr EncryptedPassword;
    }
    [DllImport("rasapi32.dll",EntryPoint="RasDialW",CharSet=CharSet.Unicode)]
    static extern uint RasDial(IntPtr extensions,string phonebook,IntPtr parameters,uint notifierType,IntPtr notifier,ref IntPtr connection);
    [DllImport("rasapi32.dll",EntryPoint="RasHangUpW")] static extern uint RasHangUp(IntPtr connection);
    [DllImport("rasapi32.dll",EntryPoint="RasGetEntryDialParamsW",CharSet=CharSet.Unicode)]
    static extern uint RasGetEntryDialParams(string phonebook,IntPtr parameters,[MarshalAs(UnmanagedType.Bool)] out bool password);
    internal static string Phonebook => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Microsoft","Network","Connections","Pbk","rasphone.pbk");

    internal static void ValidateCredentials(string username,string password)
    {
        if(string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password) ||
            username.Length>272 || password.Length>256 || username.Contains('\0') || password.Contains('\0'))
            throw new ArgumentException("Enter a valid VPN username and password (up to 256 characters for the password).");
        var parts=username.Trim().Split('\\');
        if(parts.Length>2 || parts.Any(string.IsNullOrWhiteSpace) || parts[^1].Length>256 || (parts.Length==2 && parts[0].Length>15))
            throw new ArgumentException("Enter a valid VPN username, or DOMAIN\\username.");
    }

    internal static RasDialParameters BuildDialParameters(string username,string password)
    {
        ValidateCredentials(username,password);
        var parts=username.Trim().Split('\\');
        return new RasDialParameters{Size=(uint)Marshal.SizeOf<RasDialParameters>(),Entry=ProfileName,
            Username=parts[^1],Password=password,Domain=parts.Length==2?parts[0]:"",
            Phone="",Callback="",SubEntry=0};
    }

    // No shell, command-line password or native credential prompt.
    internal static Task<uint> ConnectAsync(string username,string password) => Task.Run(() =>
    {
        var data=BuildDialParameters(username,password);
        int size=Marshal.SizeOf<RasDialParameters>();
        IntPtr buffer=Marshal.AllocHGlobal(size),connection=IntPtr.Zero;
        try
        {
            Marshal.StructureToPtr(data,buffer,false);
            uint result=RasDial(IntPtr.Zero,Phonebook,buffer,0,IntPtr.Zero,ref connection);
            if(result!=0 && connection!=IntPtr.Zero)RasHangUp(connection);
            return result;
        }
        finally
        {
            for(int i=0;i<size;i++)Marshal.WriteByte(buffer,i,0);
            Marshal.FreeHGlobal(buffer);
        }
    });

    // A read-only native ABI check against the profile, without dialing.
    internal static uint CheckDialParameters()
    {
        var data=BuildDialParameters("smoke-user","smoke-only");
        int size=Marshal.SizeOf<RasDialParameters>();
        IntPtr buffer=Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(data,buffer,false);
            return RasGetEntryDialParams(Phonebook,buffer,out _);
        }
        finally
        {
            for(int i=0;i<size;i++)Marshal.WriteByte(buffer,i,0);
            Marshal.FreeHGlobal(buffer);
        }
    }
}