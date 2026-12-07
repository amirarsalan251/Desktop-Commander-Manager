using DesktopCommanderManager;
using System.Reflection;
using System.Net;
using System.Text.Json;
using System.Xml.Linq;
using System.Diagnostics;

internal static class Smoke
{
    [STAThread] static void Main(string[] args)
    {
        if (AgentHost.IsHostRequest(args)) { Environment.Exit(AgentHost.RunAsync().GetAwaiter().GetResult()); return; }
        int checks=0;
        void Check(bool condition,string text)
        {
            if(!condition)throw new Exception("FAIL: "+text);
            Console.WriteLine("PASS: "+text);checks++;
        }
        AgentStopSmoke.Run(Check);
        if (args.Contains("--agent-stop-only"))
        {
            ApplicationConfiguration.Initialize();
            AgentStopSmoke.CheckButton(Check);
            Console.WriteLine($"AGENT STOP SMOKE PASS: {checks} checks; no real Agent or VPN changed.");
            return;
        }
        var primary=new ProxyRoute("Primary","http","127.0.0.1",8888,"a@b","p:@/ ?%");
        var backup=new ProxyRoute("Backup","https","backup.example.test",443,"","");

        Check(primary.Endpoint.Host=="127.0.0.1" && primary.Endpoint.Port==8888,"primary endpoint");
        Check(backup.Endpoint.Scheme=="https" && backup.Endpoint.Port==443,"backup independent protocol and port");
        Check(Uri.UnescapeDataString(new Uri(primary.EnvironmentUri).UserInfo)=="a@b:p:@/ ?%","URL credential encoding");
        Check(!primary.ToString().Contains("p:@"),"proxy display excludes credentials");
        try{_=new ProxyRoute("Bad","http","example.com/path",80,"","").Endpoint;throw new Exception("invalid host accepted");}catch(InvalidOperationException){Check(true,"invalid host rejected");}
        Check(ConnectionRoutes.IsReachableStatus(HttpStatusCode.Unauthorized),"origin authentication response is reachable, not MCP verified");
        Check(!ConnectionRoutes.IsReachableStatus(HttpStatusCode.ProxyAuthenticationRequired),"proxy auth failure");
        Check(!ConnectionRoutes.IsReachableStatus(HttpStatusCode.BadGateway),"gateway failure");
        var attempted=new List<string>();
        Task<RouteProbe> Probe(ProxyRoute r,bool one,bool two){attempted.Add(r.Name);return Task.FromResult(new RouteProbe(r.Name=="Primary"?one:two,"test")); }
        var routes=new[]{primary,backup};
        var result=ConnectionRoutes.SelectAsync(routes,r=>Probe(r,true,true)).GetAwaiter().GetResult();
        Check(ReferenceEquals(result,primary) && attempted.SequenceEqual(new[]{"Primary"}),"healthy primary preferred");
        attempted.Clear();result=ConnectionRoutes.SelectAsync(routes,r=>Probe(r,false,true)).GetAwaiter().GetResult();
        Check(ReferenceEquals(result,backup) && attempted.SequenceEqual(new[]{"Primary","Backup"}),"failed primary falls back to healthy backup");
        attempted.Clear();result=ConnectionRoutes.SelectAsync(routes,r=>Probe(r,false,false)).GetAwaiter().GetResult();
        Check(result is null && attempted.Count==2,"both failed: no direct fallback");
        Check(ConnectionRoutes.FailoverThreshold==3,"three consecutive failures before switch");
        var request=AgentLogParser.Parse("[12:17:18] 📥 Received tool call abc123: start_process {\"command\":\"connection lost channel closed no response from device MQTT warning secret-test\"} metadata: {\"transport\":\"broadcast_v1\"}");
        Check(request?.Signal==AgentSignal.ToolReceived && request.Message=="Tool received: start_process","tool request envelope ignores status keywords and secret payload");
        var complete=AgentLogParser.Parse("[12:17:18] ✓ Tool call start_process completed:");
        Check(complete?.Signal==AgentSignal.ToolCompleted && complete.Level=="SUCCESS","timestamped real tool completion restores live state");
        Check(AgentLogParser.Parse("[12:17:18] {\"content\":[{\"text\":\"channel closed, no response from device, MQTT error, secret-result\"}]}")==null,"JSON tool result never changes status or appears in Activity Log");
        Check(AgentLogParser.Parse("  {\"isError\":true,\"content\":[{\"text\":\"Device ready\"}]}")==null,"error payload and fake readiness ignored");
        Check(AgentLogParser.Parse("[12:17:18] ✗ Tool call read_file failed: connection lost: password=secret-test") is {Signal:AgentSignal.None,Message:"Tool failed: read_file"},"individual tool failure not misclassified as network outage");
        Check(AgentLogParser.Parse("[12:17:18] - Retrying in the background; commands start working once you see \"Device ready\".")?.Signal==AgentSignal.None,"quoted readiness is not a real readiness event");
        Check(AgentLogParser.Parse("[12:17:18] ✅ Device ready:")?.Signal==AgentSignal.Ready,"native device readiness event recognized");
        Check(AgentLogParser.Parse("[12:17:18] ⚠️ Channel closed - test")?.Signal==AgentSignal.Degraded,"actual channel closure still degrades status");
        Check(AgentLogParser.Parse("[12:17:18] 🔄 Recreating channel... (attempt 2)")?.Signal==AgentSignal.Connecting,"actual channel reconnect still changes state");
        Check(AgentLogParser.Parse("[12:17:18] ✅ Device ready (device dummy)")?.Signal==AgentSignal.Ready,"recovered channel can restore readiness");
        Check(AgentLogParser.Parse("[12:17:18] [MQTT] Capability update failed")?.Signal==AgentSignal.None,"optional MQTT diagnostic does not falsely imply disconnected");
        Check(AgentLogParser.Parse("Presence not acknowledged (TIMED_OUT) - retrying in ~1 min; tool calls are unaffected")?.Signal==AgentSignal.None,"presence warning is not a tool-channel outage");
        Check(AgentLogParser.Parse("[DEBUG] Failed to update call result: failure")?.Signal==AgentSignal.Degraded,"real result-delivery failure degrades status");
        Check(AgentLogParser.Parse("[DEBUG] Tool call error details: private result")==null,"raw debug details suppressed");
        Check(AgentLogParser.Parse("[12:17:18] - User: sample@example.invalid") is {Signal:AgentSignal.Identity,IdentityKey:"User",IdentityValue:"sample@example.invalid",Message:"User received"},"identity preserved in UI but not logged as payload");
        Check(AgentLogParser.Parse("Output contains channel closed and connection lost")?.Signal==AgentSignal.None,"arbitrary log text cannot drive state");
        var quotaNow=DateTimeOffset.UtcNow;
        var quota=UsageCardParser.Parse("Tool calls 15%\n1,490 of 10,000 this month\nResets on Jan 1",quotaNow);
        Check(quota is {Used:1490,Limit:10000,Percent:85,Reset:"Jan 1"},"official Usage card extracts exact count, limit, reset and remaining percentage");
        Check(UsageCardParser.Parse("Tool calls 100% 10,000 of 10,000 this month",quotaNow)?.Percent==0,"quota exhausted displays zero remaining");
        Check(UsageCardParser.Parse("Tool calls 0% 0 of 10,000 this month",quotaNow)?.Percent==100,"unused quota displays full remaining");
        Check(UsageCardParser.Parse("Tool calls 15%",quotaNow)==null,"percentage only does not invent counts");
        Check(UsageCardParser.Parse("Tool calls 1,490 of 0 this month",quotaNow)==null,"invalid zero limit rejected");
        Check(UsageCardParser.Parse("Other data 1,490 of 10,000 this month",quotaNow)==null,"non-usage card ignored");
        Check(UsageCardParser.Parse("Tool calls 1 of 10,000 this month and 2 of 20,000 this month",quotaNow)==null,"ambiguous card rejected");
        Check(!new UsageSnapshot(85,quotaNow.AddMonths(-1),"old").IsCurrentMonth(quotaNow),"previous calendar month quota is not current");
        string quotaTemp=Path.Combine(Path.GetTempPath(),"DCM-usage-test-"+Guid.NewGuid().ToString("N")+".json");
        try
        {
            quota!.Save(quotaTemp);
            Check(UsageSnapshot.Read(quotaTemp,quotaNow)==quota,"quota snapshot atomic round-trip");
            File.WriteAllText(quotaTemp,JsonSerializer.Serialize(new {Percent=85,UpdatedUtc=quotaNow,Source="Official who_am_i"}));
            Check(UsageSnapshot.Read(quotaTemp,quotaNow) is {Percent:85,Used:null,Limit:null},"legacy percentage-only cache remains readable");
            File.WriteAllText(quotaTemp,JsonSerializer.Serialize(new {Percent=85,UpdatedUtc=quotaNow,Source="invalid",Used=10000,Limit=10000}));
            Check(UsageSnapshot.Read(quotaTemp,quotaNow)==null,"inconsistent snapshot rejected");
        }
        finally{File.Delete(quotaTemp);}
        ApplicationConfiguration.Initialize();
        // Real WebView2 DOM extraction in a disposable local fixture. The
        // official origin is mapped only inside this test browser; no account,
        // cookies, network access or dashboard login is touched.
        string fixtureRoot=Path.Combine(Path.GetTempPath(),"DCM-usage-web-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(fixtureRoot);
        string site=Path.Combine(fixtureRoot,"site");Directory.CreateDirectory(site);
        File.WriteAllText(Path.Combine(site,"index.html"),"<html><body><div><h3>Tool calls</h3><span>15%</span><div>1,490 of 10,000 this month</div><p>Resets on Jan 1</p></div></body></html>");
        try
        {
            using var fixtureForm=new Form{ShowInTaskbar=false,Opacity=0,Size=new Size(600,450)};
            using var fixtureView=new Microsoft.Web.WebView2.WinForms.WebView2{Dock=DockStyle.Fill};
            fixtureForm.Controls.Add(fixtureView);
            async Task BrowserChecks()
            {
                var env=await Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateAsync(null,Path.Combine(fixtureRoot,"profile"));
                await fixtureView.EnsureCoreWebView2Async(env);
                var core=fixtureView.CoreWebView2;
                core.SetVirtualHostNameToFolderMapping("mcp.desktopcommander.app",site,Microsoft.Web.WebView2.Core.CoreWebView2HostResourceAccessKind.DenyCors);
                core.SetVirtualHostNameToFolderMapping("not-official.invalid",site,Microsoft.Web.WebView2.Core.CoreWebView2HostResourceAccessKind.DenyCors);
                async Task Navigate(string origin)
                {
                    var ready=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    EventHandler<Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs>? done=null;
                    done=(_,e)=>{core.NavigationCompleted-=done;ready.TrySetResult(e.IsSuccess);};
                    core.NavigationCompleted+=done;core.Navigate(origin+"/index.html");
                    if(!await ready.Task.WaitAsync(TimeSpan.FromSeconds(20)))throw new Exception("Fixture navigation failed");
                }
                await Navigate("https://mcp.desktopcommander.app");
                var raw=JsonSerializer.Deserialize<string?>(await core.ExecuteScriptAsync(UsageDashboardForm.ReadCardScript));
                Check(UsageCardParser.Parse(raw,quotaNow) is {Used:1490,Limit:10000,Percent:85},"WebView2 extracts screenshot-shaped rendered official card");
                fixtureForm.Hide();
                raw=JsonSerializer.Deserialize<string?>(await core.ExecuteScriptAsync(UsageDashboardForm.ReadCardScript));
                Check(UsageCardParser.Parse(raw,quotaNow)?.Used==1490,"background hidden WebView2 can read rendered card");
                await Navigate("https://not-official.invalid");
                Check(JsonSerializer.Deserialize<string?>(await core.ExecuteScriptAsync(UsageDashboardForm.ReadCardScript)) is null,"WebView2 refuses extraction from nonofficial origins");
            }
            Exception? browserFailure=null;
            using var watchdog=new System.Windows.Forms.Timer{Interval=75000};
            watchdog.Tick+=(_,_)=>{watchdog.Stop();browserFailure=new TimeoutException("Usage WebView2 fixture timed out");fixtureForm.Close();};
            fixtureForm.Shown+=async (_,_)=>{try{await BrowserChecks();}catch(Exception ex){browserFailure=ex;}finally{watchdog.Stop();if(!fixtureForm.IsDisposed)fixtureForm.Close();}};
            watchdog.Start();Application.Run(fixtureForm);
            if(browserFailure is not null)throw browserFailure;
        }
        finally{try{Directory.Delete(fixtureRoot,true);}catch{}}
        string settings=Path.Combine(AppContext.BaseDirectory,"settings.json");
        var original=File.Exists(settings)?File.ReadAllBytes(settings):null;
        try
        {
            File.WriteAllText(settings,"{\"UseProxy\":true,\"Scheme\":\"http\",\"Host\":\"old.example.test\",\"Port\":3128,\"User\":\"olduser\",\"AgentVersion\":\"0.3.5\",\"AutoRecover\":false}");
            using(var f=new MainForm())
            {
                f.Show();Application.DoEvents();
                T Field<T>(string name) where T:class => (T)typeof(MainForm).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(f)!;
                var useProxy=Field<CheckBox>("useProxy");var useBackup=Field<CheckBox>("useBackup");var useVpn=Field<CheckBox>("useVpn");
                var quotaPath=Path.Combine(AppContext.BaseDirectory,"usage.json");
                var oldQuota=File.Exists(quotaPath)?File.ReadAllBytes(quotaPath):null;
                try
                {
                    quota!.Save(quotaPath);
                    var loadCredit=typeof(MainForm).GetMethod("LoadCredit",BindingFlags.NonPublic|BindingFlags.Instance)!;
                    loadCredit.Invoke(f,null);
                    Check(Field<Label>("creditLabel").Text.Contains("85% remaining") && Field<ProgressBar>("creditBar").Value==85,"quota percentage displayed in real UI");
                    Check(Field<Label>("creditDetails").Text.Contains("1,490") && Field<Label>("creditDetails").Text.Contains("10,000") && Field<Label>("creditDetails").Text.Contains("Jan 1"),"counts and reset displayed in real UI");
                    new UsageSnapshot(85,quotaNow.AddMonths(-1),"old").Save(quotaPath);
                    loadCredit.Invoke(f,null);
                    Check(Field<Label>("creditLabel").Text=="Credit: unavailable","old-month snapshot not displayed as current");
                }
                finally{if(oldQuota is null)File.Delete(quotaPath);else File.WriteAllBytes(quotaPath,oldQuota);}

                var setState=typeof(MainForm).GetMethod("SetState",BindingFlags.NonPublic|BindingFlags.Instance,null,new[]{typeof(string),typeof(string)},null)!;
                setState.Invoke(f,new object[]{"Connected","Agent reports ready"});
                Check(Field<Label>("operational").Text=="Agent online" && Field<Label>("operational").BackColor==Color.FromArgb(220,252,231),"connected status badge is green");
                setState.Invoke(f,new object[]{"Degraded","Real warning"});
                Check(Field<Label>("operational").Text=="Degraded" && Field<Label>("operational").BackColor==Color.FromArgb(254,243,199),"real degraded status remains amber");
                var agentField=typeof(MainForm).GetField("agent",BindingFlags.NonPublic|BindingFlags.Instance)!;
                var handleLine=typeof(MainForm).GetMethod("HandleLine",BindingFlags.NonPublic|BindingFlags.Instance)!;
                // Use this test process only as an identity token; no real Agent is launched.
                using(var mock=Process.GetCurrentProcess())
                {
                    agentField.SetValue(f,mock);
                    try
                    {
                        void Line(string text){handleLine.Invoke(f,new object[]{mock,text});Application.DoEvents();}
                        Line("[12:17:18] 📥 Received tool call dummy: start_process {\"command\":\"channel closed private-input\"}");
                        Line("[12:17:18] {\"content\":[{\"text\":\"connection lost private-output\"}]}");
                        Check(Field<Label>("status").Text=="Connected" && !Field<RichTextBox>("log").Text.Contains("private-input") && !Field<RichTextBox>("log").Text.Contains("private-output"),"live UI ignores raw tool payload while showing connected");
                        Line("[12:17:18] ⚠ Channel closed - test");
                        Check(Field<Label>("status").Text=="Degraded","live UI retains genuine channel error");
                        Line("[12:17:18] ✓ Tool call start_process completed:");
                        Check(Field<Label>("status").Text=="Connected" && Field<RichTextBox>("log").Text.Contains("Tool completed locally: start_process"),"live UI recovers after real tool activity");
                    }
                    finally{agentField.SetValue(f,null);}
                }
                setState.Invoke(f,new object[]{"Disconnected","Agent not running"});
                var primaryHost=Field<TextBox>("proxyHost");var backupHost=Field<TextBox>("backupHost");
                Check(useProxy.Checked && primaryHost.Text=="old.example.test" && Field<NumericUpDown>("proxyPort").Value==3128 && !useBackup.Checked && !useVpn.Checked,"legacy settings migrate without enabling fallback or VPN");
                useBackup.Checked=true;backupHost.Text="backup.example.test";Field<NumericUpDown>("backupPort").Value=8443;Field<ComboBox>("backupScheme").SelectedItem="https";
                Field<TextBox>("backupUser").Text="backup-user";Field<TextBox>("backupPassword").Text="very-secret-backup";Field<TextBox>("proxyPassword").Text="very-secret-primary";
                var save=typeof(MainForm).GetMethod("SaveSettings",BindingFlags.NonPublic|BindingFlags.Instance)!;
                Check((bool)save.Invoke(f,null)!,"settings write succeeds");
                var raw=File.ReadAllText(settings);
                using(var doc=JsonDocument.Parse(raw))
                {
                    var root=doc.RootElement;
                    Check(root.GetProperty("UseBackup").GetBoolean() && root.GetProperty("BackupHost").GetString()=="backup.example.test" && root.GetProperty("BackupPort").GetInt32()==8443,"backup persisted independently");
                    Check(root.GetProperty("Host").GetString()=="old.example.test" && root.GetProperty("BackupUser").GetString()=="backup-user","primary and backup retained");
                }
                Check(!raw.Contains("very-secret-") && !raw.Contains("Password",StringComparison.OrdinalIgnoreCase),"neither password saved");
                var redact=typeof(MainForm).GetMethod("RedactRouteSecrets",BindingFlags.NonPublic|BindingFlags.Instance)!;
                string redacted=(string)redact.Invoke(f,new object[]{"http://user:very-secret-primary@host / very-secret-backup"})!;
                Check(!redacted.Contains("very-secret-"),"agent log credentials redacted");
                useVpn.Checked=true;
                Check(!useProxy.Checked && useVpn.Checked,"VPN mode and proxy mode mutually exclusive");
                var vpnUser=Field<TextBox>("vpnUsername");var vpnPassword=Field<TextBox>("vpnPassword");var remember=Field<CheckBox>("rememberVpn");
                Check(vpnUser.Enabled && vpnPassword.Enabled && vpnPassword.UseSystemPasswordChar && !remember.Checked,"VPN fields enabled, password masked, persistence opt-in");
                var autoVpn=Field<CheckBox>("vpnAutoReconnect");
                Check(autoVpn.Enabled && autoVpn.Checked && autoVpn.Text.Contains("3 s"),"legacy settings default to optional three-second VPN recovery");
                autoVpn.Checked=false;
                vpnUser.Text="test-vpn-user";vpnPassword.Text="test-vpn-secret";
                Check((bool)save.Invoke(f,null)! && !File.ReadAllText(settings).Contains("test-vpn-secret"),"VPN secret never written to settings");
                using(var opts=JsonDocument.Parse(File.ReadAllText(settings)))Check(!opts.RootElement.GetProperty("VpnAutoReconnect").GetBoolean(),"VPN auto reconnect opt-out saved");
                var author=Field<LinkLabel>("footerAuthor");
                Check(author.Text=="Amir Ghadimi" && (string?)author.Links[0].LinkData=="https://github.com/amirarsalan251","footer opens developer GitHub profile");
                useProxy.Checked=true;Check(!useVpn.Checked && useProxy.Checked,"proxy mode replaces VPN mode");
                Check(useBackup.Checked,"backup config retained while switching modes");
                // Select Proxy page without triggering VPN commands; checked controls are real WinForms controls.
                var rootPanel=f.Controls.OfType<TableLayoutPanel>().Single();
                var host=rootPanel.GetControlFromPosition(1,0)!;
                var page=host.Controls.OfType<Panel>().Single(p=>p.Controls.OfType<TableLayoutPanel>().Any(t=>t.Controls.OfType<TableLayoutPanel>().Any(c=>c.Controls.OfType<TableLayoutPanel>().Any(card=>card.Controls.OfType<TextBox>().Any(x=>ReferenceEquals(x,primaryHost))))));
                foreach(Control other in host.Controls)other.Visible=ReferenceEquals(other,page);
                page.BringToFront();
                foreach(var size in new[]{new Size(1050,680),new Size(1250,760),new Size(1500,900)})
                {
                    f.Size=size;f.PerformLayout();Application.DoEvents();
                    var p=primaryHost.PointToScreen(Point.Empty);var b=backupHost.PointToScreen(Point.Empty);
                    Check(primaryHost.Visible && backupHost.Visible && p.Y==b.Y && p.X<b.X && primaryHost.Width>100 && backupHost.Width>100,"side by side proxy controls "+size);
                    Check(Field<Button>("testProxy").Visible && Field<Button>("testBackup").Visible && Field<Button>("saveConnection").Visible,"test and save controls "+size);
                    Check(autoVpn.Visible && autoVpn.Left>=remember.Right && autoVpn.Top==remember.Top && autoVpn.Right<=autoVpn.Parent!.ClientSize.Width,"reconnect toggle fits credentials row "+size);
                }
                f.Size=new Size(1250,760);Application.DoEvents();
                using var screenshot=new Bitmap(f.Width,f.Height);f.DrawToBitmap(screenshot,new Rectangle(0,0,screenshot.Width,screenshot.Height));screenshot.Save(Path.Combine(AppContext.BaseDirectory,"connection-smoke.png"));
                f.Close();
            }
            using(var f=new MainForm())
            {
                T Field<T>(string name) where T:class => (T)typeof(MainForm).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(f)!;
                Check(Field<CheckBox>("useBackup").Checked && Field<TextBox>("backupHost").Text=="backup.example.test" && Field<ComboBox>("backupScheme").Text=="https","backup reloaded after restart");
                Check(Field<TextBox>("proxyPassword").Text=="" && Field<TextBox>("backupPassword").Text=="","passwords blank after restart");
                Check(!Field<CheckBox>("vpnAutoReconnect").Checked,"VPN reconnect opt-out reloaded");
            }
            // Read-only native profile enumeration (never dial or change the network).
            if (args.Contains("--skip-live-vpn")) Console.WriteLine("SKIP: read-only Windows VPN provider enumeration (requested offline regression mode).");
            else {
            var reader=typeof(MainForm).GetMethod("ReadVpnProfilesAsync",BindingFlags.NonPublic|BindingFlags.Static)!;
                        var items=Task.Run(async ()=>{
                var task=(Task)reader.Invoke(null,null)!;await task.ConfigureAwait(false);
                return (Array)task.GetType().GetProperty("Result")!.GetValue(task)!;
            }).GetAwaiter().GetResult();
            Check(true,"read-only application VPN profile enumeration completed; profile count "+items.Length);
            }
            // Pure profile tests: fail closed if scope, route, or app identity changes.
            var apps=PerAppVpn.Apps;
            var policy=PerAppVpn.BuildProfileXml(PerAppVpn.ProfileName,"vpn.example.invalid","smoke-dummy-no-real-secret",apps);
            Check(PerAppVpn.VerifyProfileXml(policy,apps),"generated policy has exact app filters and split default");
            var dial=PerAppVpn.BuildDialParameters(@"TEST\demo","fake-vpn-test-password");
            Check(dial.Entry==PerAppVpn.ProfileName && dial.Username=="demo" && dial.Domain=="TEST" && dial.Password=="fake-vpn-test-password","dial parameters preserve credentials, exact managed profile and domain");
            try{PerAppVpn.ValidateCredentials("","test");throw new Exception("Empty user accepted");}catch(ArgumentException){Check(true,"empty VPN username rejected");}
            Check(PerAppVpn.ManagerPath.EndsWith("ConnectionSmoke.exe",StringComparison.OrdinalIgnoreCase),"vault smoke uses only test executable identity");
            Check(VpnCredentials.Read()==null,"test-specific credential initially absent");
            try
            {
                VpnCredentials.Save("smoke-user","test-only-credential");
                var saved=VpnCredentials.Read();
                Check(saved.HasValue && saved.Value.Username=="smoke-user" && saved.Value.Password=="test-only-credential","native vault dummy credential round-trip");
            }
            finally{VpnCredentials.Forget();}
            Check(VpnCredentials.Read()==null,"dummy credential securely removed");
            var providerPolicy=XElement.Parse(policy);
            foreach(var filter in providerPolicy.Elements("TrafficFilter"))filter.Add(new XElement("Direction","Outbound"));
            Check(PerAppVpn.VerifyProfileXml(providerPolicy.ToString(),apps),"accept native provider's outbound filter normalization");
            providerPolicy.Elements("TrafficFilter").First().Element("Direction")!.Value="Inbound";
            Check(!PerAppVpn.VerifyProfileXml(providerPolicy.ToString(),apps),"reject inbound-only app filter");
            Check(apps.Length==2 && apps[0].EndsWith("ConnectionSmoke.exe",StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(apps[1],PerAppVpn.SystemNode,StringComparison.OrdinalIgnoreCase),"private Node path does not include shared system Node");
            var policyRoot=XElement.Parse(policy);policyRoot.Add(new XElement("Route",new XElement("Address","0.0.0.0"),new XElement("PrefixSize",0)));
            Check(!PerAppVpn.VerifyProfileXml(policyRoot.ToString(),apps),"reject global route override");
            policyRoot=XElement.Parse(policy);policyRoot.Element("NativeProfile")!.Element("RoutingPolicyType")!.Value="ForceTunnel";
            Check(!PerAppVpn.VerifyProfileXml(policyRoot.ToString(),apps),"reject global ForceTunnel profile");
            policyRoot=XElement.Parse(policy);policyRoot.Elements("TrafficFilter").Last().Element("App")!.Element("Id")!.Value=PerAppVpn.SystemNode;
            Check(!PerAppVpn.VerifyProfileXml(policyRoot.ToString(),apps),"reject shared Node path");
            policyRoot=XElement.Parse(policy);policyRoot.Add(new XElement("TrafficFilter",new XElement("App",new XElement("Id",@"C:\Windows\System32\notepad.exe")),new XElement("RoutingPolicyType","ForceTunnel")));
            Check(!PerAppVpn.VerifyProfileXml(policyRoot.ToString(),apps),"reject extra application identity");
            policyRoot=XElement.Parse(policy);policyRoot.Element("AlwaysOn")!.Value="true";
            Check(!PerAppVpn.VerifyProfileXml(policyRoot.ToString(),apps),"reject always-on behavior");
            Check(!new AppVpnState(true,true,"Disconnected",false).Ready && !new AppVpnState(true,true,"Connected",false).Ready && new AppVpnState(true,true,"Connected",true).Ready,"start requires connected verified policy and safe routes");
            var reconnect=new VpnReconnectPolicy();
            reconnect.Schedule(1000);
            Check(!reconnect.Due(100000),"no unattended dial before manual connection");
            reconnect.Arm();reconnect.Schedule(1000);
            Check(!reconnect.Due(3999) && reconnect.Due(4000),"reconnect exactly 3 seconds after detected drop");
            Check(reconnect.SecondsLeft(1000)==3 && reconnect.SecondsLeft(2001)==2 && reconnect.SecondsLeft(3999)==1,"reconnect countdown");
            reconnect.Schedule(5000);
            Check(!reconnect.Due(7999) && reconnect.Due(8000),"retry after previous failure waits another 3 seconds");
            reconnect.Disarm();
            Check(!reconnect.Armed && !reconnect.Waiting && !reconnect.Due(long.MaxValue),"manual disconnect cancels queued retry");
            reconnect.Arm();reconnect.Schedule(1000);reconnect.Arm();
            Check(reconnect.Armed && !reconnect.Waiting,"successful reconnect clears pending retry");
            Check(VpnReconnectPolicy.CanRetry(809) && VpnReconnectPolicy.CanRetry(628) && !VpnReconnectPolicy.CanRetry(691) && !VpnReconnectPolicy.CanRetry(812) && !VpnReconnectPolicy.CanRetry(648),"transient vs authentication and policy failures");
            Check(VpnReconnectPolicy.HasActiveProfile("Connected to:\r\n  DCM-AppOnly-ABC\r\nCommand completed successfully.","DCM-AppOnly-ABC") && !VpnReconnectPolicy.HasActiveProfile("DCM-AppOnly-ABCD","DCM-AppOnly-ABC"),"native active connection exact entry match");
            var pending=new AppVpnState(true,true,"Connected",false);
            var safe=new AppVpnState(true,true,"Connected",true);
            var unsafeRoute=new AppVpnState(true,true,"Connected",false,true);
            int reads=0;
            var recovered=VpnReconnectPolicy.WaitForReadyAsync(()=>Task.FromResult(++reads==1?pending:safe),()=>false,()=>Task.CompletedTask).GetAwaiter().GetResult();
            Check(recovered.Ready && reads==2,"wait for VPN interface and route provider to settle");
            reads=0;
            var unsafeResult=VpnReconnectPolicy.WaitForReadyAsync(()=>{reads++;return Task.FromResult(unsafeRoute);},()=>false,()=>Task.CompletedTask).GetAwaiter().GetResult();
            Check(!unsafeResult.Ready && reads==1,"never accept or wait through a global VPN default route");
            reads=0;
            VpnReconnectPolicy.WaitForReadyAsync(()=>{reads++;return Task.FromResult(pending);},()=>true,()=>Task.CompletedTask).GetAwaiter().GetResult();
            Check(reads==1,"manual cancellation stops verification retries");
            reads=0;
            var timeoutResult=VpnReconnectPolicy.WaitForReadyAsync(()=>{reads++;return Task.FromResult(pending);},()=>false,()=>Task.CompletedTask).GetAwaiter().GetResult();
            Check(reads==5 && !timeoutResult.Ready,"bounded verification wait fails closed");
            PerAppVpn.PreparePrivateNode();
            var psi=new ProcessStartInfo("cmd.exe") {UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
            PerAppVpn.ConfigureLauncher(psi,"0.3.5");
            Check(psi.FileName==PerAppVpn.PrivateNode && psi.ArgumentList.Contains("@wonderwhy-er/desktop-commander@0.3.5") && psi.Environment["PATH"]!.StartsWith(PerAppVpn.NodeRoot+Path.PathSeparator,StringComparison.OrdinalIgnoreCase),"agent launcher uses dedicated Node and private PATH");
            psi.ArgumentList.Clear();psi.ArgumentList.Add(PerAppVpn.NpxCli);psi.ArgumentList.Add("--version");
            using(var process=Process.Start(psi)!)
            {
                var version=process.StandardOutput.ReadToEnd();var err=process.StandardError.ReadToEnd();process.WaitForExit();
                Check(process.ExitCode==0 && !string.IsNullOrWhiteSpace(version),"private Node can launch npm/npx CLI without contacting network");
            }
            // Provision a temporary, disconnected profile for the test executable only.
            // No VPN dial, no credentials of the user, no route changes.
            if(args.Contains("--skip-live-vpn")) Console.WriteLine("SKIP: native VPN profile provisioning, inspection and removal (requested offline regression mode).");
            else
            Task.Run(async()=>{
                var prior=await PerAppVpn.InspectAsync();
                Check(!prior.Exists,"temporary profile name initially absent");
                try
                {
                    var created=await PerAppVpn.CreateAsync("vpn.example.invalid","test-only-dummy-key");
                    Check(created.Exists && created.Verified && created.Status=="Disconnected","Windows accepted and returned the exact application-only filters");
                    Check(!created.Ready,"disconnected profile cannot start Agent");
                    var rasResult=PerAppVpn.CheckDialParameters();
                    Check(rasResult==0,"native RAS read-only ABI check (error "+rasResult+")");
                }
                finally
                {
                    var now=await PerAppVpn.InspectAsync();
                    if(now.Verified && now.Status=="Disconnected")await PerAppVpn.RemoveAsync();
                    var after=await PerAppVpn.InspectAsync();
                    Check(!after.Exists,"temporary VPN profile removed cleanly");
                }
            }).GetAwaiter().GetResult();
        }
        finally
        {
            if(original is null){if(File.Exists(settings))File.Delete(settings);}
            else File.WriteAllBytes(settings,original);
        }
        Console.WriteLine($"CONNECTION SMOKE PASS: {checks} checks; no agent or VPN connection changed.");
    }
}