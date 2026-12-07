using System.Diagnostics;
using System.Text.Json;

namespace DesktopCommanderManager;

public sealed partial class MainForm
{
    readonly CheckBox useBackup=new() { Text="Enable backup / automatic failover",AutoSize=true };
    readonly ComboBox backupScheme=new() { Width=100,DropDownStyle=ComboBoxStyle.DropDownList };
    readonly TextBox backupHost=new() { Width=180 };
    readonly NumericUpDown backupPort=new() { Width=100,Minimum=1,Maximum=65535,Value=8080 };
    readonly TextBox backupUser=new() { Width=180 };
    readonly TextBox backupPassword=new() { Width=180,UseSystemPasswordChar=true };
    readonly Button testBackup=new() { Text="Test backup",Width=116 };
    readonly Label backupTest=new() { Text="Not tested",AutoSize=false,Height=32,AutoEllipsis=true };
    readonly CheckBox useVpn=new() { Text="Use L2TP — Application Only",AutoSize=true };
    readonly ComboBox vpnProfiles=new() { DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill };
    readonly Button refreshVpn=new() { Text="Refresh VPN",Width=108 };
    readonly Button connectVpn=new() { Text="Connect",Width=94 };
    readonly Button disconnectVpn=new() { Text="Disconnect",Width=105 };
    readonly Button vpnSettings=new() { Text="Create profile",Width=125 };
    readonly Button removeVpn=new() { Text="Remove profile",Width=125 };
    readonly Label vpnStatus=new() { Text="Create an application-only L2TP profile (no global default route)",AutoSize=false,Height=35,AutoEllipsis=true };
    readonly TextBox vpnUsername=new() { MaxLength=272 };
    readonly TextBox vpnPassword=new() { UseSystemPasswordChar=true,MaxLength=256 };
    readonly CheckBox rememberVpn=new() {Text="Remember credentials securely",AutoSize=true};
    readonly CheckBox vpnAutoReconnect=new() {Text="Auto reconnect (3 s)",AutoSize=true,Checked=true};
    readonly VpnReconnectPolicy vpnReconnect=new();
    bool vpnResumeAgent,vpnMonitorBusy,vpnCancelRequested;
    bool vpnCredentialsLoaded;
    bool vpnDialing;
    readonly Button saveConnection=new() { Text="Save settings",Width=126 };
    string savedVpnName="";
    bool savedVpnAllUsers;
    bool vpnBusy;
    bool routeMonitorBusy;
    int routeFailures,routeSwitches;
    DateTimeOffset nextRouteCheck=DateTimeOffset.MaxValue;
    ProxyRoute? activeProxyRoute, lastExitedRoute;
    ProxyRoute[] agentProxyRoutes=[];
    VpnProfile? agentVpnProfile;

    ProxyRoute PrimaryProxy() => new("Primary",proxyScheme.Text,proxyHost.Text.Trim(),(int)proxyPort.Value,proxyUser.Text,proxyPassword.Text);
    ProxyRoute BackupProxy() => new("Backup",backupScheme.Text,backupHost.Text.Trim(),(int)backupPort.Value,backupUser.Text,backupPassword.Text);

    void InitializeConnectionControls()
    {
        backupScheme.Items.AddRange(["http","https"]); backupScheme.SelectedIndex=0;
        useProxy.CheckedChanged += (_,_) => { if(useProxy.Checked) useVpn.Checked=false; UpdateProxyControls(); UpdateProxyFooter(); };
        useVpn.CheckedChanged += (_,_) => { if(useVpn.Checked) useProxy.Checked=false; else DisarmVpnRecovery(); UpdateProxyControls(); UpdateProxyFooter(); };
        vpnAutoReconnect.CheckedChanged += (_,_) => { if(!vpnAutoReconnect.Checked)DisarmVpnRecovery(); };
        useBackup.CheckedChanged += (_,_) => { UpdateProxyControls(); UpdateProxyFooter(); };
        backupHost.TextChanged += (_,_) => UpdateProxyFooter();
        backupPort.ValueChanged += (_,_) => UpdateProxyFooter();
        vpnProfiles.SelectedIndexChanged += (_,_) => {
            if(vpnProfiles.SelectedItem is VpnProfile p) { savedVpnName=p.Name; savedVpnAllUsers=p.AllUsers; vpnStatus.Text=$"{p.Status} | Application-only policy verified"+(p.Status=="Connected"?(p.SafeRoutes?" | No global VPN default route":" | Route verification failed"):""); }
            UpdateProxyControls(); UpdateProxyFooter();
        };
        testBackup.Click += async (_,_) => await TestProxyRouteAsync(BackupProxy(),backupTest,testBackup);
        refreshVpn.Click += async (_,_) => await RefreshVpnProfilesAsync();
        connectVpn.Click += async (_,_) => await ChangeVpnAsync(true);
        disconnectVpn.Click += async (_,_) => await ChangeVpnAsync(false);
        vpnSettings.Click += async (_,_) => await CreateAppVpnAsync();
        removeVpn.Click += async (_,_) => await RemoveAppVpnAsync();
        saveConnection.Click += (_,_) => {
            if(!SaveSettings()){vpnStatus.Text="Could not save settings.";return;}
            try {
                PersistVpnCredentials();
                vpnStatus.Text=rememberVpn.Checked?"Settings and VPN credentials saved securely.":"Settings saved. Passwords not saved.";
            }
            catch {vpnStatus.Text="Settings saved, but VPN credentials could not be saved. Check the profile and fields.";}
        };
    }

    Control BuildConnectionPanel()
    {
        var outer=new Panel { Dock=DockStyle.Fill,AutoScroll=true,BackColor=BackColor };
        var stack=new TableLayoutPanel { Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,RowCount=5,Padding=new Padding(0,0,4,8),Margin=Padding.Empty };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        foreach(var h in new[]{60,42,292,219,52}) stack.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
        var heading=new FlowLayoutPanel { Dock=DockStyle.Fill,Margin=Padding.Empty,FlowDirection=FlowDirection.TopDown,WrapContents=false };
        heading.Controls.Add(new Label { Text="Connection routes",Font=new("Segoe UI",19,FontStyle.Bold),AutoSize=true,ForeColor=Color.FromArgb(15,23,42) });
        heading.Controls.Add(new Label { Text="Primary then backup, or an isolated L2TP profile for Manager and its private Agent runtime.",Font=new("Segoe UI",9),AutoSize=true,ForeColor=Color.FromArgb(71,85,105) });
        stack.Controls.Add(heading,0,0);
        var options=new FlowLayoutPanel { Dock=DockStyle.Fill,BackColor=Color.White,Padding=new Padding(10,4,5,0),Margin=new Padding(0,0,0,6),WrapContents=false };
        useProxy.Text="Use proxy for Agent"; options.Controls.Add(useProxy); options.Controls.Add(useBackup); stack.Controls.Add(options,0,1);
        var cards=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty };
        cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50)); cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        Control Card(string title,Control scheme,Control host,Control port,Control user,Control password,Button test,Label result)
        {
            var grid=new TableLayoutPanel { Dock=DockStyle.Fill,BackColor=Color.White,ColumnCount=2,RowCount=8,Padding=new Padding(12,7,12,7),Margin=new Padding(0,0,4,6) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,116)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            foreach(var h in new[]{31,35,35,35,35,35,37,30}) grid.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
            var titleLabel=new Label { Text=title,Font=new("Segoe UI",12,FontStyle.Bold),ForeColor=Color.FromArgb(30,64,175),Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Margin=Padding.Empty };
            grid.Controls.Add(titleLabel,0,0);grid.SetColumnSpan(titleLabel,2);
            foreach(var c in new[]{scheme,host,port,user,password}) { c.Dock=DockStyle.Fill; c.Margin=new Padding(0,4,0,4); }
            void Field(int row,string label,Control c) { grid.Controls.Add(new Label { Text=label,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Color.FromArgb(71,85,105),Margin=Padding.Empty },0,row);grid.Controls.Add(c,1,row); }
            Field(1,"Protocol",scheme);Field(2,"Host",host);Field(3,"Port",port);Field(4,"Username",user);Field(5,"Password",password);
            StyleAction(test,Color.FromArgb(37,99,235),Color.White);test.Height=32;test.Margin=Padding.Empty;grid.Controls.Add(test,1,6);
            result.Dock=DockStyle.Fill;result.AutoSize=false;result.Margin=Padding.Empty;result.AutoEllipsis=true;grid.Controls.Add(result,0,7);grid.SetColumnSpan(result,2);
            return grid;
        }
        cards.Controls.Add(Card("01  Primary proxy",proxyScheme,proxyHost,proxyPort,proxyUser,proxyPassword,testProxy,proxyTest),0,0);
        cards.Controls.Add(Card("02  Backup proxy",backupScheme,backupHost,backupPort,backupUser,backupPassword,testBackup,backupTest),1,0);
        stack.Controls.Add(cards,0,2);
        var vpn=new TableLayoutPanel { Dock=DockStyle.Fill,BackColor=Color.White,ColumnCount=2,RowCount=6,Padding=new Padding(12,5,12,5),Margin=new Padding(0,0,0,6) };
        vpn.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,115));vpn.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        foreach(var h in new[]{31,34,35,27,39,34}) vpn.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
        vpn.Controls.Add(useVpn,0,0);vpn.SetColumnSpan(useVpn,2);
        vpn.Controls.Add(new Label { Text="L2TP profile",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft },0,1);vpn.Controls.Add(vpnProfiles,1,1);
        var credentials=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=4,RowCount=1,Margin=Padding.Empty};
        credentials.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,115));
        credentials.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        credentials.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,91));
        credentials.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        credentials.Controls.Add(new Label{Text="Username",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Margin=Padding.Empty},0,0);
        vpnUsername.Dock=DockStyle.Fill;vpnUsername.Margin=new Padding(0,4,8,4);credentials.Controls.Add(vpnUsername,1,0);
        credentials.Controls.Add(new Label{Text="Password",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Margin=Padding.Empty},2,0);
        vpnPassword.Dock=DockStyle.Fill;vpnPassword.Margin=new Padding(0,4,0,4);credentials.Controls.Add(vpnPassword,3,0);
        vpn.Controls.Add(credentials,0,2);vpn.SetColumnSpan(credentials,2);
        var vpnOptions=new FlowLayoutPanel {Dock=DockStyle.Fill,Margin=Padding.Empty,WrapContents=false};
        rememberVpn.Margin=new Padding(0,0,14,0);vpnAutoReconnect.Margin=Padding.Empty;
        vpnOptions.Controls.Add(rememberVpn);vpnOptions.Controls.Add(vpnAutoReconnect);vpn.Controls.Add(vpnOptions,1,3);
        statusTips.SetToolTip(vpnAutoReconnect,"Retry 3 seconds after a detected drop; stops on manual Disconnect, unsafe policy or authentication failure.");
        statusTips.SetToolTip(rememberVpn,"When checked, Save settings or a successful Connect saves credentials in Windows Credential Manager. Uncheck and Save settings to forget.");
        var actions=new FlowLayoutPanel { Dock=DockStyle.Fill,Margin=Padding.Empty,WrapContents=false };
        foreach(var b in new[]{vpnSettings,refreshVpn,connectVpn,disconnectVpn,removeVpn}){StyleAction(b,Color.White,Color.FromArgb(51,65,85));b.Height=32;b.Font=new("Segoe UI",9);b.Margin=new Padding(0,0,6,0);actions.Controls.Add(b);}
        vpn.Controls.Add(actions,0,4);vpn.SetColumnSpan(actions,2);
        vpnStatus.Dock=DockStyle.Fill;vpn.Controls.Add(vpnStatus,0,5);vpn.SetColumnSpan(vpnStatus,2);stack.Controls.Add(vpn,0,3);
        var bottom=new FlowLayoutPanel { Dock=DockStyle.Fill,Margin=Padding.Empty,WrapContents=false };
        StyleAction(saveConnection,Color.FromArgb(37,99,235),Color.White);saveConnection.Height=35;bottom.Controls.Add(saveConnection);
        bottom.Controls.Add(new Label { Text="VPN credentials: Windows Credential Manager. Chrome uses its separate proxy.",AutoSize=true,Font=new("Segoe UI",9),Margin=new Padding(5,9,0,0),ForeColor=Color.FromArgb(71,85,105) });
        stack.Controls.Add(bottom,0,4);outer.Controls.Add(stack);return outer;
    }

    async Task TestProxyRouteAsync(ProxyRoute route,Label result,Button button)
    {
        button.Enabled=false;result.Text="Testing...";
        try
        {
            _=route.Endpoint;
            var probe=await ConnectionRoutes.ProbeAsync(route);
            result.Text=probe.Message+" | MCP unverified";result.ForeColor=probe.Reachable?Color.ForestGreen:Color.Firebrick;
        }
        catch {result.Text="Invalid proxy host or protocol";result.ForeColor=Color.Firebrick;}
        finally {UpdateProxyControls();}
    }

    async Task<ProxyRoute?> ResolveAgentRouteAsync(bool recovering,ProxyRoute? forcedRoute)
    {
        if(!recovering)
        {
            routeFailures=routeSwitches=0;agentProxyRoutes=[];agentVpnProfile=null;lastExitedRoute=null;
            if(!useVpn.Checked)
            {
                // A connected native profile continues to apply its executable filters.
                var command="$ErrorActionPreference='Stop'; if(@(Get-VpnConnection | Where-Object {$_.Name -eq '"+PerAppVpn.ProfileName+"' -and $_.ConnectionStatus -eq 'Connected'}).Count -gt 0){'connected'}else{'disconnected'}";
                var native=await RunNetworkCommandAsync(Path.Combine(Environment.SystemDirectory,"WindowsPowerShell","v1.0","powershell.exe"),["-NoProfile","-NonInteractive","-Command",command],15);
                if(native.Code==0 && native.Output.Trim()=="connected")
                    throw new InvalidOperationException("Disconnect the application-only VPN before starting in Proxy or Direct mode.");
                if((native.Code!=0 || native.Output.Trim()!="disconnected") && savedVpnName==PerAppVpn.ProfileName)
                    throw new InvalidOperationException("Cannot verify application VPN is disconnected. Refresh the profile before changing routes.");
            }
            if(useVpn.Checked)
            {
                var profiles=await ReadVpnProfilesAsync();
                agentVpnProfile=profiles.SingleOrDefault(p=>p.Name==savedVpnName && p.AllUsers==savedVpnAllUsers);
                if(agentVpnProfile is null || !agentVpnProfile.Ready)
                    throw new InvalidOperationException("Create and connect the verified L2TP Application Only profile before starting the Agent.");
            }
            else if(useProxy.Checked)
            {
                agentProxyRoutes=useBackup.Checked?[PrimaryProxy(),BackupProxy()]:[PrimaryProxy()];
                foreach(var route in agentProxyRoutes) _=route.Endpoint;
            }
        }
        if(agentVpnProfile is not null)
        {
            var profile=(await ReadVpnProfilesAsync()).SingleOrDefault(p=>p.Name==agentVpnProfile.Name && p.AllUsers==agentVpnProfile.AllUsers);
            if(profile is null || !profile.Ready)
                throw new InvalidOperationException("L2TP application policy or route verification failed. Agent not started.");
            return null;
        }
        if(forcedRoute is not null) return forcedRoute;
        if(agentProxyRoutes.Length==0) return null;
        if(agentProxyRoutes.Length==1) return agentProxyRoutes[0];
        var ordered=recovering && lastExitedRoute is not null?agentProxyRoutes.OrderBy(r=>r.Name==lastExitedRoute.Name).ToArray():agentProxyRoutes;
        var selected=await ConnectionRoutes.SelectAsync(ordered,async route=>{
            var result=await ConnectionRoutes.ProbeAsync(route);
            Append(result.Reachable?"INFO":"WARN",$"{route.Name}: {result.Message} (HTTPS only)");
            return result;
        });
        return selected??throw new InvalidOperationException("Both proxy routes failed HTTPS verification. Direct fallback is disabled.");
    }

    async Task MonitorRoutesAsync()
    {
        if(routeMonitorBusy || closing || starting || agentCleanupPending || agent is not { HasExited:false } current || DateTimeOffset.UtcNow<nextRouteCheck) return;
        if(agentProxyRoutes.Length<2 && agentVpnProfile is null) return;
        routeMonitorBusy=true;nextRouteCheck=DateTimeOffset.UtcNow.AddSeconds(agentVpnProfile is not null?10:30);
        try
        {
            if(agentVpnProfile is not null)
            {
                if(vpnBusy)return;
                var state=await PerAppVpn.InspectAsync();
                if(!closing && ReferenceEquals(agent,current) && !state.Ready)
                {
                    if(state.Verified && state.Status!="Connected" && !state.UnsafeDefaultRoute && vpnReconnect.Armed)
                        MarkVpnLost();
                    else
                    {
                        DisarmVpnRecovery();
                        Append("WARN","L2TP application-only policy or connection no longer verified. Stopping managed Agent.");
                        StopAgent();SetState("Error","L2TP disconnected or isolation check failed.");
                    }
                }
                return;
            }
            var active=activeProxyRoute;
            if(active is null) return;
            var result=await ConnectionRoutes.ProbeAsync(active);
            if(closing || !ReferenceEquals(agent,current)) return;
            if(result.Reachable){routeFailures=0;return;}
            routeFailures=Math.Min(ConnectionRoutes.FailoverThreshold,routeFailures+1);
            Append("WARN",$"{active.Name} HTTPS check failed ({routeFailures}/{ConnectionRoutes.FailoverThreshold})");
            if(routeFailures<ConnectionRoutes.FailoverThreshold || routeSwitches>=3) return;
            var alternate=agentProxyRoutes.FirstOrDefault(r=>r.Name!=active.Name);
            if(alternate is null) return;
            var check=await ConnectionRoutes.ProbeAsync(alternate);
            if(closing || !ReferenceEquals(agent,current)) return;
            if(!check.Reachable){Append("WARN","Alternate proxy also unavailable. Keeping current Agent; no direct fallback.");return;}
            routeSwitches++;routeFailures=0;
            Append("WARN",$"Switching from {active.Name} to {alternate.Name} after consecutive HTTPS failures.");
            if (!StopAgent()) return;
            if(closing) return;
            recoverySuppressed=false;
            await StartAgentAsync(true,alternate);
        }
        catch
        {
            if(!closing && ReferenceEquals(agent,current))
            {
                if(agentVpnProfile is not null)
                {
                    Append("WARN","L2TP policy could not be verified; stopping managed Agent.");
                    DisarmVpnRecovery();StopAgent();SetState("Error","L2TP policy check failed.");
                }
                else Append("WARN","Route monitor could not verify the connection.");
            }
        }
        finally {routeMonitorBusy=false;}
    }

    string RedactRouteSecrets(string message)
    {
        message=System.Text.RegularExpressions.Regex.Replace(message,@"(?i)(https?://)[^/\s@]+@","$1[redacted]@");
        foreach(var password in new[]{proxyPassword.Text,backupPassword.Text}.Concat(agentProxyRoutes.Select(r=>r.Password)).Where(p=>!string.IsNullOrEmpty(p)).Distinct())
        {
            message=message.Replace(password,"[redacted]",StringComparison.Ordinal);
            message=message.Replace(Uri.EscapeDataString(password),"[redacted]",StringComparison.Ordinal);
        }
        return message;
    }

    static async Task<(int Code,string Output)> RunNetworkCommandAsync(string executable,IEnumerable<string> args,int timeoutSeconds)
    {
        var psi=new ProcessStartInfo(executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=System.Text.Encoding.UTF8,StandardErrorEncoding=System.Text.Encoding.UTF8};
        foreach(var arg in args) psi.ArgumentList.Add(arg);
        using var process=Process.Start(psi)??throw new InvalidOperationException("Windows network command could not start.");
        var output=process.StandardOutput.ReadToEndAsync();var errors=process.StandardError.ReadToEndAsync();
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
        try {await process.WaitForExitAsync(timeout.Token);}
        catch(OperationCanceledException){try {process.Kill();}catch{}throw new TimeoutException("Windows network command timed out.");}
        await errors;
        return(process.ExitCode,await output);
    }

    static async Task<VpnProfile[]> ReadVpnProfilesAsync()
    {
        var state=await PerAppVpn.InspectAsync();
        return state.Verified?[new VpnProfile(PerAppVpn.ProfileName,state.Status,false,true,true,state.SafeRoutes)]:[];
    }

    void PersistVpnCredentials()
    {
        if(vpnProfiles.SelectedItem is not VpnProfile selected || selected.Name!=PerAppVpn.ProfileName)
        {
            if(rememberVpn.Checked)throw new InvalidOperationException("Create and verify the application VPN first.");
            return;
        }
        if(rememberVpn.Checked)VpnCredentials.Save(vpnUsername.Text.Trim(),vpnPassword.Text);
        else VpnCredentials.Forget();
    }

    void LoadVpnCredentials()
    {
        if(vpnCredentialsLoaded)return;
        vpnCredentialsLoaded=true;
        try
        {
            var saved=VpnCredentials.Read();
            if(saved.HasValue && string.IsNullOrEmpty(vpnUsername.Text) && string.IsNullOrEmpty(vpnPassword.Text))
            {
                vpnUsername.Text=saved.Value.Username;vpnPassword.Text=saved.Value.Password;rememberVpn.Checked=true;
            }
        }
        catch {vpnStatus.Text="VPN profile verified; saved credentials could not be read.";}
    }

    async Task RefreshVpnProfilesAsync()
    {
        if(vpnBusy)return;
        vpnBusy=true;UpdateProxyControls();vpnStatus.Text="Reading application VPN policy...";
        try
        {
            var state=await PerAppVpn.InspectAsync();
            if(closing)return;
            vpnProfiles.Items.Clear();
            if(state.Verified)
            {
                DisplayVpnState(state);
                LoadVpnCredentials();
                if(vpnReconnect.Armed && state.Ready)vpnStatus.Text="Connected | Auto reconnect enabled (3 s)";
            }
            else vpnStatus.Text=state.Exists
                ?"An existing profile failed isolation verification. It cannot be connected here."
                :"No application VPN profile. Select Create profile.";
        }
        catch {vpnStatus.Text="VPN policy provider unavailable. Administrator rights may be required.";}
        finally {vpnBusy=false;UpdateProxyControls();UpdateProxyFooter();}
    }

    async Task CreateAppVpnAsync()
    {
        if(vpnBusy || starting || agent is not null || agentJob is not null){vpnStatus.Text="Stop the managed Agent before changing its VPN profile.";return;}
        DisarmVpnRecovery();
        using var dialog=new Form {Text="Create L2TP — Application Only",Size=new Size(520,265),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false };
        var host=new TextBox{Left=150,Top=22,Width=330};
        var psk=new TextBox{Left=150,Top=60,Width=330,UseSystemPasswordChar=true};
        dialog.Controls.Add(new Label{Text="VPN server / IP",Left=18,Top=25,AutoSize=true});
        dialog.Controls.Add(new Label{Text="IPsec shared key",Left=18,Top=63,AutoSize=true});
        dialog.Controls.Add(host);dialog.Controls.Add(psk);
        dialog.Controls.Add(new Label{Text="Windows creates a split-tunnel profile with exclusive filters for this Manager and its private Node runtime. After creating the profile, enter the username and password on the Proxy page.",Left=18,Top=100,Width=462,Height=65,ForeColor=Color.FromArgb(71,85,105)});
        var ok=new Button{Text="Create profile",DialogResult=DialogResult.OK,Left=235,Top=175,Width=120,Height=32};
        var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel,Left=365,Top=175,Width=115,Height=32};
        dialog.Controls.Add(ok);dialog.Controls.Add(cancel);dialog.AcceptButton=ok;dialog.CancelButton=cancel;
        if(dialog.ShowDialog(this)!=DialogResult.OK)return;
        vpnBusy=true;UpdateProxyControls();vpnStatus.Text="Creating exclusive VPN policy...";
        try
        {
            await PerAppVpn.CreateAsync(host.Text.Trim(),psk.Text);
            // Never reuse credentials from a profile that was removed outside this program.
            try{VpnCredentials.Forget();}catch{vpnCredentialsLoaded=true;}
            vpnCredentialsLoaded=true;vpnUsername.Clear();vpnPassword.Clear();rememberVpn.Checked=false;
            savedVpnName=PerAppVpn.ProfileName;savedVpnAllUsers=false;useVpn.Checked=true;SaveSettings();
        }
        catch(Exception ex){vpnStatus.Text=ex.Message;return;}
        finally {psk.Clear();vpnBusy=false;UpdateProxyControls();}
        await RefreshVpnProfilesAsync();
    }

    async Task RemoveAppVpnAsync()
    {
        if(vpnBusy || starting || agent is not null || agentJob is not null){vpnStatus.Text="Stop the managed Agent first.";return;}
        DisarmVpnRecovery();
        if(MessageBox.Show(this,"Remove only this installation's disconnected application VPN profile?","Remove application VPN",MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK)return;
        vpnBusy=true;UpdateProxyControls();
        try {await PerAppVpn.RemoveAsync();savedVpnName="";savedVpnAllUsers=false;SaveSettings();
            vpnUsername.Clear();vpnPassword.Clear();rememberVpn.Checked=false;vpnCredentialsLoaded=true;VpnCredentials.Forget();}
        catch(Exception ex){vpnStatus.Text=ex.Message;return;}
        finally{vpnBusy=false;UpdateProxyControls();}
        await RefreshVpnProfilesAsync();
    }

    async Task DisconnectAppVpnAsync()
    {
        var phonebook=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Microsoft","Network","Connections","Pbk","rasphone.pbk");
        var result=await RunNetworkCommandAsync(Path.Combine(Environment.SystemDirectory,"rasdial.exe"),[PerAppVpn.ProfileName,$"/phonebook:{phonebook}","/disconnect"],20);
        if(result.Code!=0 && await IsVpnActiveAsync()!=false)throw new InvalidOperationException("Disconnect failed; check the managed profile in Windows VPN settings.");
    }

    void DisplayVpnState(AppVpnState state)
    {
        vpnProfiles.Items.Clear();
        if(state.Verified)
        {
            vpnProfiles.Items.Add(new VpnProfile(PerAppVpn.ProfileName,state.Status,false,true,true,state.SafeRoutes));
            vpnProfiles.SelectedIndex=0;
        }
        UpdateProxyControls();UpdateProxyFooter();
    }

    void DisarmVpnRecovery()
    {
        vpnReconnect.Disarm();vpnResumeAgent=false;
        if(agent is null && agentJob is null && !starting)stop.Enabled=false;
    }

    void MarkVpnLost()
    {
        if(!vpnReconnect.Armed)return;
        if(!vpnReconnect.Waiting)
        {
            vpnReconnect.Schedule(Environment.TickCount64);
            Append("WARN","L2TP connection lost; reconnect scheduled in 3 seconds.");
        }
        if(agent is {HasExited:false} && agentVpnProfile is not null)
        {
            vpnResumeAgent=true;if(!StopAgent(true)){DisarmVpnRecovery();return;}
        }
        vpnStatus.Text=$"VPN disconnected | Retry in {vpnReconnect.SecondsLeft(Environment.TickCount64)} s";
        if(vpnResumeAgent)SetState("Degraded","L2TP disconnected; Agent paused for safe reconnect.");
        UpdateProxyFooter();
    }

    async Task<bool?> IsVpnActiveAsync()
    {
        var result=await RunNetworkCommandAsync(Path.Combine(Environment.SystemDirectory,"rasdial.exe"),[],5);
        return result.Code==0?VpnReconnectPolicy.HasActiveProfile(result.Output,PerAppVpn.ProfileName):null;
    }

    async Task MonitorVpnReconnectAsync()
    {
        if(closing || vpnMonitorBusy || vpnBusy || !useVpn.Checked || !vpnReconnect.Armed)return;
        vpnMonitorBusy=true;
        try
        {
            var active=await IsVpnActiveAsync();
            if(closing || vpnBusy || !vpnReconnect.Armed || !useVpn.Checked)return;
            if(active==null)return; // A read error is not proof of a disconnection.
            if(active==false)MarkVpnLost();
            // Also re-verify a connection that was restored externally before resuming the Agent.
            if(vpnReconnect.Due(Environment.TickCount64) && !starting && !routeMonitorBusy)
                await ChangeVpnAsync(true,true);
        }
        catch { /* Periodic query error: no blind dial; the route monitor still fails closed. */ }
        finally {vpnMonitorBusy=false;}
    }

    async Task ChangeVpnAsync(bool connect,bool automatic=false)
    {
        if(!connect)
        {
            DisarmVpnRecovery();
            if(vpnDialing){vpnCancelRequested=true;vpnStatus.Text="Disconnect requested; finishing current VPN operation...";return;}
        }
        if(vpnBusy || (!automatic && vpnProfiles.SelectedItem is not VpnProfile) ||
           (!automatic && vpnProfiles.SelectedItem is VpnProfile selected && selected.Name!=PerAppVpn.ProfileName))return;
        if(automatic && (!vpnReconnect.Armed || !useVpn.Checked))return;
        if(!connect && agent is not null && agentVpnProfile is not null && !StopAgent())return;
        if(starting || agent is not null || agentJob is not null)
        {
            vpnStatus.Text="Stop the managed Agent before changing the VPN connection.";return;
        }
        vpnBusy=true;vpnDialing=connect;vpnCancelRequested=false;UpdateProxyControls();
        bool dialed=false,connected=false,resume=false;
        try
        {
            vpnStatus.Text=automatic?"Reconnecting application-only VPN...":connect?"Checking VPN policy...":"Disconnecting VPN...";
            var prior=await PerAppVpn.InspectAsync();
            if(!prior.Verified || (connect && prior.UnsafeDefaultRoute)){DisarmVpnRecovery();throw new InvalidOperationException("VPN isolation filters or route check failed. No connection attempted.");}
            if(!connect)
            {
                if(prior.Status!="Disconnected")await DisconnectAppVpnAsync();
                DisplayVpnState(await PerAppVpn.InspectAsync());
                vpnStatus.Text="VPN disconnected | Auto reconnect stopped.";
                return;
            }
            if(vpnCancelRequested || (automatic && !vpnReconnect.Armed))
            {
                if(vpnCancelRequested && prior.Status!="Disconnected")await DisconnectAppVpnAsync();
                vpnStatus.Text="VPN reconnect cancelled.";return;
            }
            if(prior.Status!="Connected" && prior.Status!="Disconnected"){if(automatic)vpnReconnect.Schedule(Environment.TickCount64);vpnStatus.Text="Windows VPN is transitioning; wait for the current operation.";return;}
            var after=prior;
            if(prior.Status!="Connected")
            {
                var username=vpnUsername.Text.Trim();var password=vpnPassword.Text;
                try{PerAppVpn.ValidateCredentials(username,password);}
                catch {DisarmVpnRecovery();throw;}
                vpnStatus.Text=automatic?"Reconnecting application-only VPN...":"Connecting application-only VPN...";
                uint error=await PerAppVpn.ConnectAsync(username,password);
                if(error!=0)
                {
                    if(automatic && vpnReconnect.Armed && VpnReconnectPolicy.CanRetry(error))
                    {
                        vpnReconnect.Schedule(Environment.TickCount64);
                        vpnStatus.Text=$"VPN error {error} | Retry in 3 s";
                    }
                    else{DisarmVpnRecovery();vpnStatus.Text=$"VPN connection failed ({error}). Check server, VPN credentials and IPsec key.";}
                    Append("WARN",$"L2TP dial returned error {error}.");
                    return;
                }
                dialed=true;
            }
            // RAS can report Connected before the interface/route provider has caught up.
            // Wait briefly for verification; never start the Agent until isolation is proven.
            if(!after.Ready)after=await VpnReconnectPolicy.WaitForReadyAsync(PerAppVpn.InspectAsync,()=>vpnCancelRequested || closing);
            if(vpnCancelRequested || (automatic && !vpnReconnect.Armed))
            {
                if(after.Status!="Disconnected" || dialed)await DisconnectAppVpnAsync();
                vpnStatus.Text="VPN disconnected | Auto reconnect stopped.";return;
            }
            if(!after.Ready)
            {
                if(after.Verified && after.Status=="Disconnected" && !after.UnsafeDefaultRoute && (automatic || (dialed && vpnAutoReconnect.Checked)))
                {
                    useVpn.Checked=true;SaveSettings();vpnReconnect.Arm();vpnReconnect.Schedule(Environment.TickCount64);DisplayVpnState(after);
                    vpnStatus.Text="VPN dropped during setup | Retry in 3 s";
                    Append("WARN","L2TP dropped during initial route verification; retry scheduled.");
                    return;
                }
                DisarmVpnRecovery();
                throw new InvalidOperationException("Application-only route verification failed. Agent blocked.");
            }
            connected=true;
            savedVpnName=PerAppVpn.ProfileName;savedVpnAllUsers=false;useVpn.Checked=true;SaveSettings();
            DisplayVpnState(after);
            if(vpnAutoReconnect.Checked)
            {
                try {PerAppVpn.ValidateCredentials(vpnUsername.Text.Trim(),vpnPassword.Text);vpnReconnect.Arm();}
                catch {DisarmVpnRecovery();}
            }
            else DisarmVpnRecovery();
            resume=vpnResumeAgent;vpnResumeAgent=false;
            vpnStatus.Text=vpnReconnect.Armed?"Connected | Auto reconnect enabled (3 s)":"Connected | App-only routes verified";
            Append("INFO",automatic?"L2TP reconnected and application-only routes verified.":"L2TP connected and application-only routes verified.");
            if(!automatic)try{PersistVpnCredentials();}catch{vpnStatus.Text="VPN connected, but credential preference could not be saved.";}
        }
        catch(Exception ex)
        {
            DisarmVpnRecovery();
            if(dialed && !connected)
            {
                try {await DisconnectAppVpnAsync();}
                catch {vpnStatus.Text="VPN route check failed; disconnect could not be verified. Disconnect the managed VPN manually.";return;}
            }
            vpnStatus.Text=ex.Message;
        }
        finally{vpnDialing=false;vpnBusy=false;vpnCancelRequested=false;UpdateProxyControls();UpdateProxyFooter();}
        if(resume && connected && !closing && useVpn.Checked)
        {
            Append("INFO","Restarting the previously running Agent after verified VPN recovery.");
            await StartAgentAsync();
        }
    }
}
