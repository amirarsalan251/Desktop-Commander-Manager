using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace DesktopCommanderManager;

public sealed partial class MainForm : Form
{
    readonly Label status = new() { Text = "Disconnected", AutoSize = true, Font = new("Segoe UI", 20, FontStyle.Bold), ForeColor = Color.FromArgb(71,85,105) };
    readonly Panel statusDot = new() { Width = 58, Height = 58, BackColor = Color.FromArgb(148,163,184), Margin = new Padding(0,4,18,0) };
    readonly Label detail = new() { Text = "Agent is not running", AutoSize = true };
    readonly Label device = new() { Text = "-", AutoSize = true };
    readonly Label session = new() { Text = "-", AutoSize = true };
    readonly Label server = new() { Text = "mcp.desktopcommander.app", AutoSize = true };
    readonly Label computerName = new() { Text = Environment.MachineName, AutoSize = true };
    readonly Label windowsUser = new() { Text = Environment.UserName, AutoSize = true };
    readonly Label mcpUser = new() { Text = "-", AutoSize = true };
    readonly RichTextBox log = new() { Dock = DockStyle.Fill, ReadOnly = true, BackColor = Color.FromArgb(20,28,38), ForeColor = Color.Gainsboro, Font = new("Consolas", 10), BorderStyle = BorderStyle.None };
    readonly Button start = new() { Text = "Start", Width = 140, Height = 44 };
    readonly Button stop = new() { Text = "Stop", Width = 140, Height = 44, Enabled = false };
    readonly Button restart = new() { Text = "Restart", Width = 140, Height = 44 };
    readonly CheckBox autoRecover = new() { Text = "Auto recover on exit", AutoSize = true, Margin = new Padding(6,12,4,0) };
    readonly Label creditLabel = new() { Text = "Credit: unavailable", AutoSize = true, Font = new("Segoe UI",10,FontStyle.Bold), Margin = new Padding(6,12,8,0) };
    readonly ProgressBar creditBar = new() { Width = 95, Height = 20, Margin = new Padding(0,12,6,0) };
    readonly Label creditTime = new() { Text = "", AutoSize = true, Margin = new Padding(0,12,8,0) };
    readonly Label probeLabel = new() { Text = "Not tested", AutoSize = true, Margin = new Padding(4,12,0,0) };
    readonly Button probeButton = new() { Text = "Test network", Width = 110, Height = 34, Margin = new Padding(4,5,0,0) };
    readonly string creditPath = Path.Combine(AppContext.BaseDirectory, "usage.json");
    readonly Label creditDetails=new() {Text="Open Usage dashboard to sync",Font=new("Segoe UI",8.5f),AutoEllipsis=true,Dock=DockStyle.Fill,Margin=new Padding(0,2,0,0),ForeColor=Color.FromArgb(71,85,105)};
    UsageDashboardForm? usageDashboard;
    bool usageAutoRefresh;
    string usageSyncStatus="Open Usage dashboard to sync";
    readonly string logDirectory = Path.Combine(AppContext.BaseDirectory, "logs");
    DateTimeOffset nextRecovery = DateTimeOffset.MaxValue;
    DateTimeOffset stateSince = DateTimeOffset.UtcNow;
    int recoveryAttempts;
    bool starting, closing, probing, recoverySuppressed;
    DateTimeOffset lastCreditRead = DateTimeOffset.MinValue;
    readonly TextBox agentVersion = new() { Text = "0.3.5", Width = 92, Margin = new Padding(4,9,4,0) };
    readonly Label operational = new() { Text = "Offline", AutoSize = false, Width = 190, Height = 42, TextAlign = ContentAlignment.MiddleCenter, Font = new("Segoe UI",9,FontStyle.Bold), Margin = new Padding(10,8,0,0) };
    readonly CheckBox useProxy = new() { Text = "Use proxy for Desktop Commander", AutoSize = true };
    readonly ComboBox proxyScheme = new() { Width = 90, DropDownStyle = ComboBoxStyle.DropDownList };
    readonly TextBox proxyHost = new() { Width = 180, Text = "" };
    readonly NumericUpDown proxyPort = new() { Width = 90, Minimum = 1, Maximum = 65535, Value = 8080 };
    readonly TextBox proxyUser = new() { Width = 170 };
    readonly TextBox proxyPassword = new() { Width = 170, UseSystemPasswordChar = true };
    readonly Button testProxy = new() { Text = "Test proxy", Width = 120 };
    readonly Label proxyTest = new() { AutoSize = true, Text = "Not tested" };
    readonly Label uptime = new() { AutoSize = true, Text = "Uptime: 00:00:00", ForeColor = Color.FromArgb(71,85,105) };
    readonly Label footerState = new() { AutoSize = true, Text = "Disconnected", ForeColor = Color.FromArgb(71,85,105), Font = new("Segoe UI", 9, FontStyle.Bold) };
    readonly Label footerUptime = new() { AutoSize = true, Text = "Uptime: 00:00:00", ForeColor = Color.FromArgb(100,116,139) };
    readonly Label systemHealth = new() { AutoSize = true, Text = "Offline", ForeColor = Color.FromArgb(71,85,105), Font = new("Segoe UI", 9, FontStyle.Bold) };
    internal const string DeveloperGithubUrl="https://github.com/amirarsalan251";
    readonly LinkLabel footerAuthor=new() {Text="Amir Ghadimi",AutoSize=true,LinkColor=Color.FromArgb(37,99,235),ActiveLinkColor=Color.FromArgb(29,78,216),Font=new("Segoe UI",9,FontStyle.Bold)};
    readonly Label footerProxy = new() { AutoSize = true, Text = "Proxy: Direct", ForeColor = Color.FromArgb(100,116,139) };
    FlowLayoutPanel? browserTabStrip;
    Button? browserAddTab;
    Panel? browserContentHost;
    TextBox? browserAddress;
    Button? browserProxyToggle;
    bool browserProxyEnabled;
    Label? browserState;
    readonly List<BrowserTab> browserTabs = new();
    BrowserTab? activeBrowserTab;
    int browserTabCounter;
    readonly System.Windows.Forms.Timer timer = new() { Interval = 1000 };
    Process? agent;
    AgentProcessJob? agentJob;
    bool agentHostStarted, agentHostAssigned, agentCleanupPending;
    int agentStartGeneration;
    DateTime? startedAt;
    readonly string settingsPath = Path.Combine(AppContext.BaseDirectory, "settings.json");

    public MainForm()
    {
        Text = "Desktop Commander Manager";
        using (var iconStream = typeof(MainForm).Assembly.GetManifestResourceStream("DesktopCommanderManager.AppIcon.ico"))
        {
            if (iconStream is not null)
            {
                using var appIcon = new Icon(iconStream);
                Icon = (Icon)appIcon.Clone();
            }
        }
        MinimumSize = new Size(980, 700);
        Size = new Size(1150, 780);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new("Segoe UI", 10);
        BuildUi();
        proxyScheme.Items.AddRange(["http", "https"]);
        proxyScheme.SelectedIndex = 0;
        InitializeConnectionControls();
        LoadSettings();
        start.Click += async (_, _) => await StartAgentAsync();
        stop.Click += (_, _) => StopAgent();
        restart.Click += async (_, _) => { if (!StopAgent()) return; await Task.Delay(700); if (!closing) await StartAgentAsync(); };
        testProxy.Click += async (_, _) => await TestProxyAsync();
        timer.Tick += async (_, _) =>
        {
            UpdateUptime();
            await MonitorVpnReconnectAsync();
            await MonitorRoutesAsync();
            if(closing)return;
            if (DateTimeOffset.UtcNow - lastCreditRead > TimeSpan.FromSeconds(15)) LoadCredit();
            if (!closing && autoRecover.Checked && !recoverySuppressed && agent == null && !starting && DateTimeOffset.UtcNow >= nextRecovery)
            {
                nextRecovery = DateTimeOffset.MaxValue;
                await StartAgentAsync(true);
            }
        };
        FormClosing += (_, e) => { if(vpnDialing){e.Cancel=true;vpnStatus.Text="Wait for VPN connection verification before closing.";return;} closing = true; DisarmVpnRecovery(); if (!StopAgent()) { closing = false; e.Cancel = true; return; } SaveSettings(); usageDashboard?.Shutdown(); timer.Stop(); };
        probeButton.Click += async (_, _) => await ProbeNetworkAsync();
        autoRecover.CheckedChanged += (_, _) => { if (!autoRecover.Checked) nextRecovery = DateTimeOffset.MaxValue; };
        LoadCredit();
        Shown+=async (_,_)=>{if(usageAutoRefresh&&!closing)await OpenUsageDashboardAsync(false,false);};
        timer.Start();
        // Route-mode events are registered by InitializeConnectionControls.
        proxyHost.TextChanged += (_, _) => UpdateProxyFooter();
        proxyPort.ValueChanged += (_, _) => UpdateProxyFooter();
        proxyScheme.SelectedIndexChanged += (_, _) => UpdateProxyFooter();
        UpdateProxyControls();
        UpdateProxyFooter();
    }

    readonly ToolTip statusTips = new() { ShowAlways = true };
    readonly Label quickSummary = new() { AutoSize = false, TextAlign = ContentAlignment.MiddleRight };
    readonly Label networkSummary = new() { AutoSize = false, TextAlign = ContentAlignment.MiddleRight };
    readonly Label activitySummary = new() { AutoSize = false, TextAlign = ContentAlignment.MiddleRight };
    readonly Label deviceCreditSummary = new() { AutoSize=false, TextAlign=ContentAlignment.MiddleRight };
    Action<bool>? openDeviceCredit, openQuick, openNetwork, openLog;

    void BuildUi()
    {
        BackColor = Color.FromArgb(240,244,250);
        Font = new Font("Segoe UI", 10F);
        MinimumSize = new Size(1050, 680);
        Size = new Size(1250, 760);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 2, Margin = Padding.Empty, Padding = Padding.Empty, BackColor = BackColor };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 218));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute,38));

        var side = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(235,241,250), ColumnCount = 1, RowCount = 5, Padding = new Padding(14), Margin = Padding.Empty };
        side.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        side.RowStyles.Add(new RowStyle(SizeType.Absolute,124));
        side.RowStyles.Add(new RowStyle(SizeType.Absolute,184));
        side.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        side.RowStyles.Add(new RowStyle(SizeType.Absolute,48));
        side.RowStyles.Add(new RowStyle(SizeType.Absolute,48));
        var branding = new Panel { Dock = DockStyle.Fill };
        var logo = new Label { Text = "DC", Font = new("Segoe UI",13,FontStyle.Bold), BackColor = Color.FromArgb(37,99,235), ForeColor = Color.White, TextAlign = ContentAlignment.MiddleCenter, Size = new Size(42,42), Location = new Point(0,4) };
        Round(logo,9);
        branding.Controls.Add(logo);
        branding.Controls.Add(new Label { Text = "Desktop" + Environment.NewLine + "Commander Manager", Font = new("Segoe UI",10,FontStyle.Bold), ForeColor = Color.FromArgb(15,23,42), Location = new Point(49,4), Size = new Size(134,60) });
        branding.Controls.Add(new Label { Text = "Manage your remote MCP\nconnection", ForeColor = Color.FromArgb(71,85,105), Font = new("Segoe UI",9), Location = new Point(0,65), Size = new Size(180,43) });
        side.Controls.Add(branding,0,0);
        var nav = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = Padding.Empty };
        var navStatus = MakeNav("\u2302  Status",true);
        var navProxy = MakeNav("\u2194  Proxy",false);
        var navChrome = MakeNav("\u25CE  Chrome",false);

        var navAbout = MakeNav("\u24D8  About",false);
        var navigation = new[] { navStatus,navProxy,navChrome,navAbout };
        foreach (var b in navigation) { b.Width = 184; b.Height = 42; b.Margin = new Padding(0,1,0,2); Round(b,7); nav.Controls.Add(b); }
        side.Controls.Add(nav,0,1);

        StyleAction(start,Color.FromArgb(22,163,74),Color.White);
        StyleAction(stop,Color.FromArgb(203,213,225),Color.FromArgb(51,65,85));
        start.Text = "\u25B6  Start"; stop.Text = "\u25A0  Stop";
        foreach(var b in new[] {start,stop}) { b.Dock = DockStyle.None; b.Anchor = AnchorStyles.None; b.Size = new Size(170,40); b.Margin = Padding.Empty; b.TextAlign = ContentAlignment.MiddleCenter; Round(b,8); }
        stop.EnabledChanged += (_,_) => { stop.BackColor = stop.Enabled ? Color.FromArgb(254,226,226) : Color.FromArgb(203,213,225); stop.ForeColor = stop.Enabled ? Color.FromArgb(185,28,28) : Color.FromArgb(100,116,139); };
        side.Controls.Add(start,0,3); side.Controls.Add(stop,0,4);
        root.Controls.Add(side,0,0); root.SetRowSpan(side,2);

        var host = new Panel { Dock = DockStyle.Fill, BackColor = BackColor, Padding = new Padding(16,12,16,0), Margin = Padding.Empty };
        var statusPage = BuildStatusPage();
        var proxyPage = BuildProxyPanel();
        var chromePage = BuildChromePanel();
        foreach(var p in new[] {statusPage,proxyPage,chromePage}) { p.Dock = DockStyle.Fill; host.Controls.Add(p); }
        Button activeNav = navStatus;
        void SelectPage(Control page, Button active)
        {
            activeNav=active;
            foreach(var b in navigation) { b.BackColor=Color.Transparent; b.ForeColor=Color.FromArgb(71,85,105); }
            active.BackColor=Color.FromArgb(215,229,255); active.ForeColor=Color.FromArgb(29,78,216);
            foreach (var candidate in new[] {statusPage,proxyPage,chromePage}) candidate.Visible = ReferenceEquals(candidate,page);
            page.BringToFront();
        }
        SelectPage(statusPage,navStatus);
        navStatus.Click += (_,_) => SelectPage(statusPage,navStatus);
        navProxy.Click += async (_,_) => { SelectPage(proxyPage,navProxy); await RefreshVpnProfilesAsync(); };
        navChrome.Click += async (_,_) => { SelectPage(chromePage,navChrome); await InitializeBrowserAsync(); };

        navAbout.Click += (_,_) => { MessageBox.Show(this,"Desktop Commander Manager\nVersion " + (typeof(MainForm).Assembly.GetName().Version?.ToString() ?? "2.0") + "\nWindows Forms remote Agent manager\nDeveloped by Amir Ghadimi","About",MessageBoxButtons.OK,MessageBoxIcon.Information); activeNav.Focus(); };
        root.Controls.Add(host,1,0);

        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, BackColor = BackColor, Padding = new Padding(18,8,12,0), Margin = Padding.Empty };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerState.Margin=new Padding(0,0,18,0); footerUptime.Margin=new Padding(0,0,18,0);
        footer.Controls.Add(footerState,0,0); footer.Controls.Add(footerUptime,1,0); footer.Controls.Add(footerProxy,2,0);
        footerAuthor.Links.Clear();footerAuthor.Links.Add(0,footerAuthor.Text.Length,DeveloperGithubUrl);
        footerAuthor.LinkClicked+=(_,e)=>{try{Process.Start(new ProcessStartInfo(DeveloperGithubUrl){UseShellExecute=true});}catch{MessageBox.Show(this,"Unable to open GitHub.","GitHub",MessageBoxButtons.OK,MessageBoxIcon.Information);}};
        statusTips.SetToolTip(footerAuthor,DeveloperGithubUrl);
        footer.Controls.Add(footerAuthor,3,0);
        root.Controls.Add(footer,1,1);
        Controls.Add(root);
    }

    Control BuildStatusPage()
    {
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = BackColor };
        var page = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount=1, RowCount=5, BackColor=BackColor, Padding=Padding.Empty, Margin=Padding.Empty };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute,48));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute,109));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute,54));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute,64));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute,54));
        scroll.Controls.Add(page);
        var title = new FlowLayoutPanel { Dock=DockStyle.Fill, WrapContents=false, Margin=Padding.Empty };
        title.Controls.Add(new Label { Text="\u2302  Status", AutoSize=true, Font=new("Segoe UI",19,FontStyle.Bold), ForeColor=Color.FromArgb(15,23,42), Margin=new Padding(2,1,12,0) });
        title.Controls.Add(new Label { Text="Monitor and control your remote MCP agent.", AutoSize=true, ForeColor=Color.FromArgb(71,85,105), Margin=new Padding(0,13,0,0) });
        page.Controls.Add(title,0,0);

        var card = new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=1, RowCount=1, BackColor=Color.White, Padding=new Padding(12,8,12,8), Margin=new Padding(0,0,0,10) };
        card.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        Round(card,12); PaintCardOutline(card,12);
        var top = new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=3, BackColor=Color.FromArgb(244,248,255), Margin=Padding.Empty, Padding=new Padding(8,5,8,5) };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,70)); top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,172));
        statusDot.Size = new Size(52,52); statusDot.Margin=new Padding(4,7,8,0); Round(statusDot,10);
        statusDot.Paint += (_,e) => { e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias; using var pen=new Pen(Color.White,2); int x=(statusDot.Width-28)/2,y=(statusDot.Height-22)/2; e.Graphics.DrawRectangle(pen,x,y,28,19); e.Graphics.DrawLine(pen,x+14,y+19,x+14,y+25); e.Graphics.DrawLine(pen,x+7,y+25,x+21,y+25); };
        top.Controls.Add(statusDot,0,0);
        var stateText = new TableLayoutPanel { Dock=DockStyle.Fill, RowCount=3, ColumnCount=1, Margin=Padding.Empty };
        stateText.RowStyles.Add(new RowStyle(SizeType.Absolute,30)); stateText.RowStyles.Add(new RowStyle(SizeType.Absolute,20)); stateText.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        status.Font=new("Segoe UI",18,FontStyle.Bold); status.Dock=DockStyle.Fill; status.AutoEllipsis=true; status.Margin=Padding.Empty;
        detail.Dock=DockStyle.Fill; detail.AutoSize=false; detail.AutoEllipsis=true; detail.Margin=Padding.Empty; detail.ForeColor=Color.FromArgb(51,65,85);
        detail.TextChanged += (_,_) => statusTips.SetToolTip(detail,detail.Text);
        uptime.Margin=Padding.Empty;
        stateText.Controls.Add(status,0,0); stateText.Controls.Add(detail,0,1); stateText.Controls.Add(uptime,0,2); top.Controls.Add(stateText,1,0);
        operational.Dock=DockStyle.Fill; operational.Margin=new Padding(3,15,3,15); operational.AutoEllipsis=true;
        operational.BackColor=Color.FromArgb(226,232,240); operational.ForeColor=Color.FromArgb(71,85,105); Round(operational,8);
        operational.Anchor=AnchorStyles.Right; operational.Dock=DockStyle.None; operational.Size=new Size(152,34); top.Controls.Add(operational,2,0); card.Controls.Add(top,0,0);

        var info = new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=5, Margin=new Padding(0,5,0,2), BackColor=Color.White };
        foreach(var width in new[] {17f,17f,20f,26f,20f}) info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,width));
        info.Controls.Add(MakeCompactInfo("Computer",computerName),0,0);
        info.Controls.Add(MakeCompactInfo("Windows user",windowsUser),1,0);
        info.Controls.Add(MakeCompactInfo("MCP user",mcpUser),2,0);
        info.Controls.Add(MakeCompactInfo("MCP server",server),3,0);
        info.Controls.Add(MakeCompactInfo("Device ID",device),4,0);
        page.Controls.Add(card,0,1);

        var usage = new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=2, RowCount=1, Padding=new Padding(4,2,4,0), Margin=Padding.Empty };
        usage.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,42)); usage.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,58));
        var meter = new TableLayoutPanel { Dock=DockStyle.Fill, RowCount=3, ColumnCount=2, Margin=Padding.Empty };
        meter.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,52)); meter.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,48));
        meter.RowStyles.Add(new RowStyle(SizeType.Absolute,27)); meter.RowStyles.Add(new RowStyle(SizeType.Absolute,21)); meter.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        creditLabel.Dock=DockStyle.Fill; creditLabel.Margin=new Padding(0,3,0,0); creditLabel.AutoSize=false; creditLabel.AutoEllipsis=true;
        creditTime.Dock=DockStyle.Fill; creditTime.Margin=new Padding(0,4,0,0); creditTime.AutoSize=false; creditTime.AutoEllipsis=true; creditTime.Font=new("Segoe UI",8.5f);
        creditBar.Dock=DockStyle.Top; creditBar.Height=14; creditBar.Margin=new Padding(0,2,8,3);
        meter.Controls.Add(creditLabel,0,0); meter.Controls.Add(creditTime,1,0); meter.Controls.Add(creditBar,0,1); meter.SetColumnSpan(creditBar,2);
        meter.Controls.Add(creditDetails,0,2);meter.SetColumnSpan(creditDetails,2);
        usage.Controls.Add(meter,0,0);
        var usageActions = new FlowLayoutPanel { Dock=DockStyle.Fill, WrapContents=true, FlowDirection=FlowDirection.LeftToRight, Margin=Padding.Empty, Padding=new Padding(5,4,0,0) };
        var dashboard=MakeButton("Usage dashboard",Color.White,Color.FromArgb(29,78,216),128);
        var refreshCredit=MakeButton("Refresh usage",Color.White,Color.FromArgb(51,65,85),105);
        var editCredit=MakeButton("Manual entry",Color.White,Color.FromArgb(51,65,85),128);
        foreach(var b in new[]{dashboard,refreshCredit,editCredit}) { b.Height=32; b.Margin=new Padding(2); b.Font=new("Segoe UI",8.5f,FontStyle.Bold); usageActions.Controls.Add(b); }
        dashboard.Click += async (_,_) => await OpenUsageDashboardAsync(true,false);
        refreshCredit.Click += async (_,_) => await OpenUsageDashboardAsync(usageDashboard is null || !usageAutoRefresh,true); editCredit.Click += (_,_) => EnterCredit();
        usage.Controls.Add(usageActions,1,0);
        var deviceCreditBody = new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=1, RowCount=2, BackColor=Color.White, Padding=new Padding(8,2,8,4), Margin=Padding.Empty };
        deviceCreditBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        deviceCreditBody.RowStyles.Add(new RowStyle(SizeType.Absolute,61));
        deviceCreditBody.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        deviceCreditBody.Controls.Add(info,0,0);
        deviceCreditBody.Controls.Add(usage,0,1);
        void RefreshDeviceCreditSummary()
        {
            deviceCreditSummary.Text=creditLabel.Text+(string.IsNullOrWhiteSpace(creditTime.Text)?"":"   |   "+creditTime.Text);
            deviceCreditSummary.ForeColor=creditLabel.ForeColor;
            statusTips.SetToolTip(deviceCreditSummary,deviceCreditSummary.Text);
        }
        creditLabel.TextChanged += (_,_) => RefreshDeviceCreditSummary();
        creditLabel.ForeColorChanged += (_,_) => RefreshDeviceCreditSummary();
        creditTime.TextChanged += (_,_) => RefreshDeviceCreditSummary();
        RefreshDeviceCreditSummary();
        openDeviceCredit=AddAccordion(page,2,"Device & Credit",deviceCreditSummary,deviceCreditBody,154);

        // A shared row with two independently sized accordion cards.
        var middle = new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=2, RowCount=1, Margin=Padding.Empty, Padding=Padding.Empty, BackColor=BackColor };
        middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        middle.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        page.Controls.Add(middle,0,3);
        int quickHeight=64, networkHeight=64;
        void ResizeMiddle()
        {
            page.RowStyles[3].Height=Math.Max(quickHeight,networkHeight);
            page.PerformLayout();
            middle.PerformLayout();
        }

        var quick = new FlowLayoutPanel { Dock=DockStyle.Fill, WrapContents=true, Padding=new Padding(8,4,8,3), Margin=Padding.Empty };
        StyleAction(restart,Color.White,Color.FromArgb(30,41,59)); restart.Height=32; restart.Width=110; restart.Text="\u21BB  Restart";
        quick.Controls.Add(new Label { Text="Agent version",AutoSize=true,Margin=new Padding(4,10,2,0) });
        agentVersion.Width=100; agentVersion.Margin=new Padding(4,5,12,0); quick.Controls.Add(agentVersion); quick.Controls.Add(restart);
        quick.SetFlowBreak(restart,true);
        var quickNote=new Label { Text="Select an exact version or latest.",AutoSize=false,Height=30,AutoEllipsis=true,ForeColor=Color.FromArgb(100,116,139),Margin=new Padding(4,4,0,0) };
        quick.Controls.Add(quickNote);
        quick.SizeChanged += (_,_) => quickNote.Width=Math.Max(0,quick.ClientSize.Width-quick.Padding.Horizontal-quickNote.Margin.Horizontal);
        statusTips.SetToolTip(quickNote,quickNote.Text);
        quickSummary.Text="Agent version: "+agentVersion.Text;
        agentVersion.TextChanged += (_,_) => quickSummary.Text="Agent version: "+agentVersion.Text;
        openQuick=AddAccordion(middle,0,"Quick Info",quickSummary,quick,96,0,h => { quickHeight=h; ResizeMiddle(); });

        var network=new FlowLayoutPanel { Dock=DockStyle.Fill, WrapContents=true, Padding=new Padding(8,4,8,3), Margin=Padding.Empty };
        autoRecover.Margin=new Padding(4,11,12,0); probeButton.Margin=new Padding(3,4,8,0);
        probeLabel.AutoSize=false; probeLabel.Height=30; probeLabel.AutoEllipsis=true; probeLabel.Margin=new Padding(3,4,0,0);
        probeLabel.TextChanged += (_,_) => statusTips.SetToolTip(probeLabel,probeLabel.Text);
        network.Controls.Add(autoRecover); network.Controls.Add(probeButton);
        network.SetFlowBreak(probeButton,true);
        network.Controls.Add(probeLabel);
        network.SizeChanged += (_,_) => probeLabel.Width=Math.Max(0,network.ClientSize.Width-network.Padding.Horizontal-probeLabel.Margin.Horizontal);
        void RefreshNetworkSummary() => networkSummary.Text="Auto recover: "+(autoRecover.Checked?"On":"Off")+"   |   "+(useVpn.Checked?"L2TP VPN":useProxy.Checked?(useBackup.Checked?"Proxy: Failover":"Proxy: Primary"):"Proxy: Direct");
        autoRecover.CheckedChanged += (_,_) => RefreshNetworkSummary(); useProxy.CheckedChanged += (_,_) => RefreshNetworkSummary(); useBackup.CheckedChanged += (_,_) => RefreshNetworkSummary(); useVpn.CheckedChanged += (_,_) => RefreshNetworkSummary(); RefreshNetworkSummary();
        openNetwork=AddAccordion(middle,0,"Recovery & Network",networkSummary,network,96,1,h => { networkHeight=h; ResizeMiddle(); });

        var logCard=new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=1, RowCount=2, Padding=new Padding(8,2,8,8), Margin=Padding.Empty, BackColor=Color.White };
        logCard.RowStyles.Add(new RowStyle(SizeType.Absolute,38)); logCard.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        var logBar=new FlowLayoutPanel { Dock=DockStyle.Fill, FlowDirection=FlowDirection.RightToLeft, WrapContents=false, Margin=Padding.Empty };
        var clear=MakeButton("Clear",Color.White,Color.FromArgb(51,65,85),74); clear.Height=30; clear.Click += (_,_) => log.Clear();
        var copy=MakeButton("Copy",Color.White,Color.FromArgb(51,65,85),74); copy.Height=30; copy.Click += (_,_) => { if(log.TextLength>0) Clipboard.SetText(log.Text); };
        logBar.Controls.Add(clear); logBar.Controls.Add(copy);
        logCard.Controls.Add(logBar,0,0); log.BackColor=Color.FromArgb(18,27,38); log.ForeColor=Color.FromArgb(226,232,240); log.Font=new("Consolas",9.5f);
        logCard.Controls.Add(log,0,1);
        activitySummary.Text="0 items";
        log.TextChanged += (_,_) => activitySummary.Text=log.TextLength==0?"0 items":Math.Max(1,log.GetLineFromCharIndex(log.TextLength-1)+1)+" lines";
        openLog=AddAccordion(page,4,"Activity Log",activitySummary,logCard,270);
        return scroll;
    }

    void PaintCardOutline(Control control, int radius)
    {
        control.Paint += (_,e) =>
        {
            if (control.Width<3 || control.Height<3) return;
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var pen=new Pen(Color.FromArgb(207,218,234));
            using var path=RoundedRect(new Rectangle(0,0,control.Width-1,control.Height-1),radius);
            e.Graphics.DrawPath(pen,path);
        };
    }

    Control MakeCompactInfo(string caption, Label value)
    {
        var cell=new TableLayoutPanel { Dock=DockStyle.Fill, RowCount=2, ColumnCount=1, Margin=new Padding(2), Padding=new Padding(12,2,3,0), BackColor=Color.White };
        cell.Paint += (_,e) => { using var pen=new Pen(Color.FromArgb(219,227,239)); e.Graphics.DrawLine(pen,cell.Width-1,8,cell.Width-1,Math.Max(8,cell.Height-8)); };
        cell.RowStyles.Add(new RowStyle(SizeType.Absolute,19)); cell.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        cell.Controls.Add(new Label { Text=caption, Dock=DockStyle.Fill, AutoEllipsis=true, ForeColor=Color.FromArgb(71,85,105), Font=new("Segoe UI",8.5f), Margin=Padding.Empty },0,0);
        value.AutoSize=false; value.Dock=DockStyle.Fill; value.AutoEllipsis=true; value.MaximumSize=Size.Empty; value.Margin=Padding.Empty; value.Font=new("Segoe UI",9,FontStyle.Bold); value.ForeColor=Color.FromArgb(15,23,42);
        void UpdateTip() => statusTips.SetToolTip(value,value.Text);
        value.TextChanged += (_,_) => UpdateTip(); UpdateTip();
        cell.Controls.Add(value,0,1); return cell;
    }

    Action<bool> AddAccordion(TableLayoutPanel page,int row,string title,Label summary,Control content,int expandedHeight,int column=0,Action<int>? onHeightChanged=null)
    {
        bool compact=onHeightChanged is not null;
        int baseHeight=compact?64:54, headerHeight=compact?54:44;
        var panel=new TableLayoutPanel { Dock=compact?DockStyle.Top:DockStyle.Fill, Height=baseHeight-8, ColumnCount=1, RowCount=2, BackColor=Color.White, Margin=compact?(column==0?new Padding(0,0,4,8):new Padding(4,0,0,8)):new Padding(0,0,0,8), Padding=new Padding(1) };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); panel.RowStyles.Add(new RowStyle(SizeType.Absolute,headerHeight)); panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        Round(panel,9); PaintCardOutline(panel,9);
        var header=new TableLayoutPanel { Dock=DockStyle.Fill, Height=headerHeight, RowCount=compact?2:1, ColumnCount=compact?2:3, Margin=Padding.Empty, Padding=new Padding(8,0,8,0), BackColor=Color.FromArgb(250,252,255) };
        if(compact)
        {
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            header.RowStyles.Add(new RowStyle(SizeType.Absolute,32));
            header.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        }
        else
        {
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,48));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,52));
        }
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,30));
        var button=new Button { Name="Accordion_"+title.Replace(" ",""), Text=(title=="Device & Credit"?"\u25A3  ":title=="Quick Info"?"\u26A1  ":title=="Recovery & Network"?"\u2692  ":"\u2637  ")+title, UseMnemonic=false, Dock=DockStyle.Fill, FlatStyle=FlatStyle.Flat, TextAlign=ContentAlignment.MiddleLeft, Font=new("Segoe UI",11,FontStyle.Bold), ForeColor=Color.FromArgb(15,23,42), BackColor=Color.Transparent, Cursor=Cursors.Hand, Margin=Padding.Empty };
        button.FlatAppearance.BorderSize=0;
        summary.Dock=DockStyle.Fill; summary.Font=new("Segoe UI",9); if(title!="Device & Credit") summary.ForeColor=Color.FromArgb(71,85,105); summary.AutoEllipsis=true; summary.Cursor=Cursors.Hand;
        var chevron=new Button { Text="\u2304", AccessibleName="Expand "+title, Dock=DockStyle.Fill, FlatStyle=FlatStyle.Flat, ForeColor=Color.FromArgb(51,65,85), Font=new("Segoe UI Symbol",13), Margin=Padding.Empty, Cursor=Cursors.Hand }; chevron.FlatAppearance.BorderSize=0;
        header.Controls.Add(button,0,0);
        if(compact)
        {
            summary.TextAlign=ContentAlignment.MiddleLeft;
            summary.Margin=new Padding(4,0,0,0);
            header.Controls.Add(chevron,1,0);
            header.Controls.Add(summary,0,1);
            header.SetColumnSpan(summary,2);
        }
        else
        {
            header.Controls.Add(summary,1,0);
            header.Controls.Add(chevron,2,0);
        }
        summary.TextChanged += (_,_) => statusTips.SetToolTip(summary,summary.Text);
        statusTips.SetToolTip(summary,summary.Text);
        content.Dock=DockStyle.Fill; content.Margin=Padding.Empty; panel.Controls.Add(header,0,0); panel.Controls.Add(content,0,1);
        page.Controls.Add(panel,column,row);
        bool expanded=false;
        void SetExpanded(bool value)
        {
            expanded=value; content.Visible=value; chevron.Text=value?"\u2303":"\u2304"; chevron.AccessibleName=(value?"Collapse ":"Expand ")+title;
            int height=baseHeight+(value?expandedHeight:0);
            if(compact)
            {
                if(!value) panel.Height=height-panel.Margin.Vertical;
                onHeightChanged!(height);
                if(value) panel.Height=height-panel.Margin.Vertical;
            }
            else page.RowStyles[row].Height=height;
            page.PerformLayout(); panel.PerformLayout(); content.PerformLayout();
        }
        button.Click += (_,_) => SetExpanded(!expanded); chevron.Click += (_,_) => SetExpanded(!expanded); summary.Click += (_,_) => SetExpanded(!expanded);
        SetExpanded(false); return SetExpanded;
    }


    Control BuildChromePanel()
    {
        var page = new TableLayoutPanel { RowCount = 3, ColumnCount = 1, BackColor = Color.FromArgb(248,250,253), Padding = new Padding(0) };
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var tabBar = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(242,246,252), Padding = new Padding(10,6,10,0) };
        browserTabStrip = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoScroll = false,
            BackColor = Color.Transparent,
            Padding = new Padding(0),
            Margin = new Padding(0)
        };
        browserAddTab = new Button
        {
            Text = "+", Width = 42, Height = 36, FlatStyle = FlatStyle.Flat,
            BackColor = Color.Transparent, ForeColor = Color.FromArgb(51,65,85),
            Font = new Font("Segoe UI",17,FontStyle.Regular), Cursor = Cursors.Hand,
            Margin = new Padding(4,1,2,0), TabStop = false
        };
        browserAddTab.FlatAppearance.BorderSize = 0;
        browserAddTab.Click += async (_,_) => await AddBrowserTabAsync("https://www.google.com", true);
        browserTabStrip.Controls.Add(browserAddTab);
        tabBar.Controls.Add(browserTabStrip);
        page.Controls.Add(tabBar,0,0);

        var toolbar = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(10,8,10,8) };
        var back = MakeChromeNavButton("\u2190");
        var forward = MakeChromeNavButton("\u2192");
        var refresh = MakeChromeNavButton("\u21bb");
        var addressShell = new Panel { Height = 40, BackColor = Color.FromArgb(239,243,249) };
        addressShell.Paint += (_,e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var pen = new Pen(Color.FromArgb(217,225,236));
            using var path = RoundedRect(new Rectangle(0,0,addressShell.Width-1,addressShell.Height-1), 19);
            e.Graphics.DrawPath(pen,path);
        };
        addressShell.Resize += (_,_) => ApplyRoundedRegion(addressShell,19);

        var siteIcon = new Label { Text="\u2630", AutoSize=false, Width=34, Height=38, TextAlign=ContentAlignment.MiddleCenter, ForeColor=Color.FromArgb(71,85,105), Font=new("Segoe UI",10), Location=new Point(6,1) };
        browserAddress = new TextBox { BorderStyle=BorderStyle.None, Font=new("Segoe UI",10.5f), BackColor=addressShell.BackColor, ForeColor=Color.FromArgb(30,41,59), Text="https://www.google.com" };
        var search = MakeChromeInlineButton("\u2315");
        var star = MakeChromeInlineButton("\u2606");
        addressShell.Controls.Add(siteIcon); addressShell.Controls.Add(browserAddress); addressShell.Controls.Add(search); addressShell.Controls.Add(star);
        void LayoutAddress()
        {
            star.Location = new Point(Math.Max(44,addressShell.Width-38),4);
            search.Location = new Point(Math.Max(44,addressShell.Width-74),4);
            browserAddress.Location = new Point(42,10);
            browserAddress.Width = Math.Max(80,addressShell.Width-124);
            browserAddress.Height = 22;
        }
        addressShell.Resize += (_,_) => LayoutAddress();

        browserProxyEnabled = useProxy.Checked;
        browserProxyToggle = new Button { Height=40, Width=112, FlatStyle=FlatStyle.Flat, Cursor=Cursors.Hand, Font=new("Segoe UI",9,FontStyle.Bold), TabStop=false };
        browserProxyToggle.FlatAppearance.BorderSize = 0;
        UpdateBrowserProxyToggleVisual();
        var menu = MakeChromeNavButton("...");
        menu.Font = new Font("Segoe UI",11,FontStyle.Bold);
        browserState = new Label { Text="Ready", AutoSize=false, Width=64, Height=40, TextAlign=ContentAlignment.MiddleCenter, ForeColor=Color.FromArgb(100,116,139), Font=new("Segoe UI",8.5f) };

        toolbar.Controls.Add(back); toolbar.Controls.Add(forward); toolbar.Controls.Add(refresh); toolbar.Controls.Add(addressShell); toolbar.Controls.Add(browserProxyToggle); toolbar.Controls.Add(menu); toolbar.Controls.Add(browserState);
        void LayoutToolbar()
        {
            int y = 2;
            back.Location = new Point(8,y); forward.Location = new Point(50,y); refresh.Location = new Point(92,y);
            int right = toolbar.ClientSize.Width - 10;
            browserState.Location = new Point(right-64,y); right -= 70;
            menu.Location = new Point(right-36,y); right -= 44;
            browserProxyToggle.Location = new Point(right-112,y); right -= 120;
            addressShell.Location = new Point(140,y);
            addressShell.Width = Math.Max(260,right-140);
            LayoutAddress();
        }
        toolbar.Resize += (_,_) => LayoutToolbar();
        page.Controls.Add(toolbar,0,1);

        browserContentHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(0,1,0,0) };
        page.Controls.Add(browserContentHost,0,2);

        back.Click += (_,_) => { var w=ActiveWebView(); if (w?.CoreWebView2?.CanGoBack == true) w.GoBack(); };
        forward.Click += (_,_) => { var w=ActiveWebView(); if (w?.CoreWebView2?.CanGoForward == true) w.GoForward(); };
        refresh.Click += (_,_) => ActiveWebView()?.Reload();
        search.Click += (_,_) => NavigateActiveBrowser(browserAddress.Text);
        star.Click += (_,_) => { };
        browserAddress.KeyDown += (_,e) => { if (e.KeyCode==Keys.Enter) { e.SuppressKeyPress=true; NavigateActiveBrowser(browserAddress.Text); } };
        browserProxyToggle.Click += async (_,_) =>
        {
            browserProxyEnabled = !browserProxyEnabled;
            UpdateBrowserProxyToggleVisual();
            if (activeBrowserTab is not null && activeBrowserTab.View is not null) await RecreateActiveBrowserAsync();
        };
        menu.Click += (_,_) => ShowBrowserMenu(menu);
        toolbar.HandleCreated += (_,_) => LayoutToolbar();
        return page;
    }

    static Button MakeChromeNavButton(string text)
    {
        var b = new Button { Text=text, Width=40, Height=40, FlatStyle=FlatStyle.Flat, BackColor=Color.White, ForeColor=Color.FromArgb(71,85,105), Cursor=Cursors.Hand, Font=new("Segoe UI",11), TabStop=false };
        b.FlatAppearance.BorderSize=0;
        b.FlatAppearance.MouseOverBackColor=Color.FromArgb(241,245,249);
        return b;
    }

    static Button MakeChromeInlineButton(string text)
    {
        var b = new Button { Text=text, Width=32, Height=32, FlatStyle=FlatStyle.Flat, BackColor=Color.Transparent, ForeColor=Color.FromArgb(71,85,105), Cursor=Cursors.Hand, Font=new("Segoe UI",11), TabStop=false };
        b.FlatAppearance.BorderSize=0;
        b.FlatAppearance.MouseOverBackColor=Color.FromArgb(226,232,240);
        return b;
    }

    void UpdateBrowserProxyToggleVisual()
    {
        if (browserProxyToggle is null) return;
        browserProxyToggle.Text = browserProxyEnabled ? "Proxy  ON" : "Proxy  OFF";
        browserProxyToggle.BackColor = browserProxyEnabled ? Color.FromArgb(220,252,231) : Color.FromArgb(241,245,249);
        browserProxyToggle.ForeColor = browserProxyEnabled ? Color.FromArgb(21,128,61) : Color.FromArgb(71,85,105);
        browserProxyToggle.FlatAppearance.BorderColor = browserProxyEnabled ? Color.FromArgb(134,239,172) : Color.FromArgb(203,213,225);
        browserProxyToggle.FlatAppearance.BorderSize = 1;
        ApplyRoundedRegion(browserProxyToggle,18);
    }

    static System.Drawing.Drawing2D.GraphicsPath RoundedRect(Rectangle rect, int radius)
    {
        var path = new System.Drawing.Drawing2D.GraphicsPath();
        int d = radius * 2;
        path.AddArc(rect.X,rect.Y,d,d,180,90);
        path.AddArc(rect.Right-d,rect.Y,d,d,270,90);
        path.AddArc(rect.Right-d,rect.Bottom-d,d,d,0,90);
        path.AddArc(rect.X,rect.Bottom-d,d,d,90,90);
        path.CloseFigure();
        return path;
    }

    static void ApplyRoundedRegion(Control control, int radius)
    {
        if (control.Width <= 0 || control.Height <= 0) return;
        using var path = RoundedRect(new Rectangle(0,0,control.Width,control.Height), radius);
        control.Region?.Dispose();
        control.Region = new Region(path);
    }

    static Button MakeChromeTopButton(string text)
    {
        var b = new Button { Text=text, Dock=DockStyle.Fill, FlatStyle=FlatStyle.Flat, BackColor=Color.Transparent, ForeColor=Color.FromArgb(51,65,85), Cursor=Cursors.Hand, Margin=new Padding(2) };
        b.FlatAppearance.BorderSize=0; return b;
    }

    static Button MakeBrowserButton(string text)
    {
        var b = new Button { Text = text, Dock = DockStyle.Fill, Margin = new Padding(3), FlatStyle = FlatStyle.Flat, BackColor = Color.White, ForeColor = Color.FromArgb(51,65,85), Font = new("Segoe UI",9,FontStyle.Bold), Cursor = Cursors.Hand };
        b.FlatAppearance.BorderColor = Color.FromArgb(226,232,240);
        return b;
    }

    async Task InitializeBrowserAsync()
    {
        if (browserTabs.Count == 0 && browserContentHost is not null)
            await AddBrowserTabAsync("https://www.google.com", true);
    }

    async Task AddBrowserTabAsync(string url, bool activate)
    {
        if (browserContentHost is null || browserTabStrip is null) return;
        var tab = new BrowserTab { Id = ++browserTabCounter, Url = url, Title = "New tab" };
        tab.Page = new Panel { Dock=DockStyle.Fill, BackColor=Color.White, Visible=false };
        browserContentHost.Controls.Add(tab.Page);
        tab.Header = BuildBrowserTabHeader(tab);
        browserTabStrip.Controls.Add(tab.Header);
        if (browserAddTab is not null && browserTabStrip.Controls.Contains(browserAddTab))
            browserTabStrip.Controls.SetChildIndex(tab.Header, Math.Max(0, browserTabStrip.Controls.Count - 2));
        browserTabs.Add(tab);
        if (activate) ActivateBrowserTab(tab);
        await InitializeBrowserTabAsync(tab);
    }

    Panel BuildBrowserTabHeader(BrowserTab tab)
    {
        var panel = new Panel { Width=220, Height=38, Margin=new Padding(2,1,2,0), BackColor=Color.FromArgb(231,238,248), Cursor=Cursors.Hand };
        var icon = new Label { Text="G", AutoSize=false, Width=28, Height=38, TextAlign=ContentAlignment.MiddleCenter, ForeColor=Color.FromArgb(37,99,235), Font=new("Segoe UI",10,FontStyle.Bold), Location=new Point(4,0) };
        tab.TitleLabel = new Label { Text="New tab", AutoEllipsis=true, Width=144, Height=38, TextAlign=ContentAlignment.MiddleLeft, ForeColor=Color.FromArgb(30,41,59), Font=new("Segoe UI",9.5f), Location=new Point(32,0), Cursor=Cursors.Hand };
        var close = new Button { Text="x", Width=30, Height=30, Location=new Point(186,4), FlatStyle=FlatStyle.Flat, BackColor=Color.Transparent, ForeColor=Color.FromArgb(71,85,105), Cursor=Cursors.Hand, Font=new("Segoe UI",9,FontStyle.Bold), TabStop=false };
        close.FlatAppearance.BorderSize=0;
        panel.Controls.Add(icon); panel.Controls.Add(tab.TitleLabel); panel.Controls.Add(close);
        panel.Click += (_,_) => ActivateBrowserTab(tab); icon.Click += (_,_) => ActivateBrowserTab(tab); tab.TitleLabel.Click += (_,_) => ActivateBrowserTab(tab);
        close.Click += (_,_) => CloseBrowserTab(tab);
        return panel;
    }

    void ActivateBrowserTab(BrowserTab tab)
    {
        if (!browserTabs.Contains(tab)) return;
        activeBrowserTab = tab;
        foreach (var t in browserTabs)
        {
            if (t.Page is not null) t.Page.Visible = ReferenceEquals(t,tab);
            if (t.Header is not null) t.Header.BackColor = ReferenceEquals(t,tab) ? Color.White : Color.FromArgb(231,238,248);
        }
        tab.Page?.BringToFront();
        if (browserAddress is not null) browserAddress.Text = tab.View?.Source?.ToString() ?? tab.Url;
        if (tab.View?.CoreWebView2 is not null) { browserProxyEnabled = tab.ProxyEnabled; UpdateBrowserProxyToggleVisual(); }
        if (browserState is not null) browserState.Text = tab.View?.CoreWebView2 is null ? "Starting..." : "Ready";
    }

    void CloseBrowserTab(BrowserTab tab)
    {
        if (!browserTabs.Contains(tab)) return;
        var index = browserTabs.IndexOf(tab);
        try { tab.View?.Dispose(); } catch { }
        tab.Page?.Dispose(); tab.Header?.Dispose(); browserTabs.Remove(tab);
        if (browserTabs.Count == 0)
        {
            activeBrowserTab = null;
            _ = AddBrowserTabAsync("https://www.google.com", true);
        }
        else if (ReferenceEquals(activeBrowserTab,tab))
            ActivateBrowserTab(browserTabs[Math.Min(index,browserTabs.Count-1)]);
    }

    async Task InitializeBrowserTabAsync(BrowserTab tab)
    {
        if (tab.Initializing || tab.View is not null || tab.Page is null) return;
        tab.Initializing=true;
        if (ReferenceEquals(activeBrowserTab,tab) && browserState is not null) browserState.Text="Starting...";
        try
        {
            var useConfiguredProxy = browserProxyEnabled;
            tab.ProxyEnabled = useConfiguredProxy;
            var args = useConfiguredProxy ? $"--proxy-server={proxyScheme.Text}://{proxyHost.Text.Trim()}:{proxyPort.Value}" : "";
            var options = new CoreWebView2EnvironmentOptions(args);
            var profileName = useConfiguredProxy ? "Proxy" : "Direct";
            var userData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DesktopCommanderManager", "BrowserData", profileName);
            Directory.CreateDirectory(userData);
            var env = await CoreWebView2Environment.CreateAsync(null,userData,options);
            var view = new WebView2 { Dock=DockStyle.Fill, BackColor=Color.White };
            tab.View=view; tab.Page.Controls.Add(view);
            await view.EnsureCoreWebView2Async(env);
            view.CoreWebView2.Settings.AreDefaultContextMenusEnabled=true;
            view.CoreWebView2.Settings.AreDevToolsEnabled=true;
            view.CoreWebView2.BasicAuthenticationRequested += (_,e) =>
            {
                if (!string.IsNullOrWhiteSpace(proxyUser.Text)) { e.Response.UserName=proxyUser.Text; e.Response.Password=proxyPassword.Text; }
            };
            view.SourceChanged += (_,_) =>
            {
                tab.Url=view.Source?.ToString() ?? tab.Url;
                if (ReferenceEquals(activeBrowserTab,tab) && browserAddress is not null) browserAddress.Text=tab.Url;
            };
            view.CoreWebView2.DocumentTitleChanged += (_,_) =>
            {
                var title=view.CoreWebView2.DocumentTitle;
                tab.Title=string.IsNullOrWhiteSpace(title) ? "New tab" : title;
                if (tab.TitleLabel is not null) tab.TitleLabel.Text=tab.Title;
            };
            view.NavigationCompleted += (_,e) =>
            {
                if (ReferenceEquals(activeBrowserTab,tab) && browserState is not null)
                {
                    browserState.Text=e.IsSuccess ? (tab.ProxyEnabled ? "Proxy" : "Direct") : "Load failed";
                    browserState.ForeColor=e.IsSuccess ? Color.FromArgb(21,128,61) : Color.Firebrick;
                }
            };
            view.CoreWebView2.NewWindowRequested += (_,e) =>
            {
                e.Handled=true;
                BeginInvoke(async () => await AddBrowserTabAsync(e.Uri,true));
            };
            view.CoreWebView2.Navigate(NormalizeBrowserTarget(tab.Url));
        }
        catch(Exception ex)
        {
            if (tab.Page is not null) tab.Page.Controls.Add(new Label { Text="WebView2 could not start.\n"+ex.Message, Dock=DockStyle.Fill, TextAlign=ContentAlignment.MiddleCenter, ForeColor=Color.Firebrick, Font=new("Segoe UI",11) });
            if (ReferenceEquals(activeBrowserTab,tab) && browserState is not null) { browserState.Text="Browser error"; browserState.ForeColor=Color.Firebrick; }
        }
        finally { tab.Initializing=false; }
    }

    async Task RecreateActiveBrowserAsync()
    {
        var tab=activeBrowserTab; if (tab is null || tab.Page is null) return;
        tab.Url=tab.View?.Source?.ToString() ?? tab.Url;
        try { tab.View?.Dispose(); } catch { }
        tab.View=null; tab.Page.Controls.Clear();
        await InitializeBrowserTabAsync(tab);
        ActivateBrowserTab(tab);
    }

    WebView2? ActiveWebView() => activeBrowserTab?.View;

    void NavigateActiveBrowser(string? value)
    {
        var tab=activeBrowserTab; var view=tab?.View;
        if (tab is null || view?.CoreWebView2 is null || string.IsNullOrWhiteSpace(value)) return;
        var target=NormalizeBrowserTarget(value);
        tab.Url=target;
        try { view.CoreWebView2.Navigate(target); } catch { }
    }

    static string NormalizeBrowserTarget(string value)
    {
        var target=value.Trim();
        if (target.Contains(' ') || (!target.Contains('.') && !target.Contains("://")))
            return "https://www.google.com/search?q="+Uri.EscapeDataString(target);
        if (!target.Contains("://")) return "https://"+target;
        return target;
    }

    void ShowBrowserMenu(Control anchor)
    {
        var menu=new ContextMenuStrip();
        menu.Items.Add("New tab",null,async (_,_) => await AddBrowserTabAsync("https://www.google.com",true));
        menu.Items.Add("Duplicate tab",null,async (_,_) => await AddBrowserTabAsync(activeBrowserTab?.Url ?? "https://www.google.com",true));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Developer tools",null,(_,_) => ActiveWebView()?.CoreWebView2?.OpenDevToolsWindow());
        menu.Show(anchor,new Point(0,anchor.Height));
    }

    sealed class BrowserTab
    {
        public int Id { get; set; }
        public string Url { get; set; } = "https://www.google.com";
        public string Title { get; set; } = "New tab";
        public bool ProxyEnabled { get; set; }
        public bool Initializing { get; set; }
        public Panel? Header { get; set; }
        public Label? TitleLabel { get; set; }
        public Panel? Page { get; set; }
        public WebView2? View { get; set; }
    }

    Control BuildProxyPanel() => BuildConnectionPanel();

    static void AddField(TableLayoutPanel form, int row, string text, Control c)
    {
        var lbl = new Label { Text = text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.FromArgb(71,85,105), Font = new("Segoe UI",10,FontStyle.Bold) };
        c.Margin = new Padding(0,6,0,6); c.Height = 34; form.Controls.Add(lbl,0,row); form.Controls.Add(c,1,row);
    }

    static Panel MakeInfoCard(string caption, Label value)
    {
        var p = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(4), Padding = new Padding(14,10,10,8) };
        p.Paint += (_,e) => { using var pen=new Pen(Color.FromArgb(226,232,240)); e.Graphics.DrawRectangle(pen,0,0,p.Width-1,p.Height-1); };
        p.Controls.Add(new Label { Text = caption, AutoSize = true, ForeColor = Color.FromArgb(100,116,139), Font = new("Segoe UI",9), Location = new Point(14,11) });
        value.Font = new("Segoe UI",9.5f,FontStyle.Bold); value.ForeColor = Color.FromArgb(30,41,59); value.Location = new Point(14,39); value.MaximumSize = new Size(240,0); p.Controls.Add(value); return p;
    }

    static Button MakeButton(string text, Color back, Color fore, int width)
    {
        var b = new Button { Text=text, Width=width, Height=40, FlatStyle=FlatStyle.Flat, BackColor=back, ForeColor=fore, Font=new("Segoe UI",10,FontStyle.Bold), Cursor=Cursors.Hand, Margin=new Padding(4) };
        b.FlatAppearance.BorderColor = Color.FromArgb(203,213,225); b.FlatAppearance.BorderSize = back==Color.White ? 1 : 0; return b;
    }

    static Button MakeNav(string text, bool selected)
    {
        var b=MakeButton(text, selected?Color.FromArgb(232,241,255):Color.Transparent, selected?Color.FromArgb(37,99,235):Color.FromArgb(51,65,85), 150);
        b.Height=48; b.TextAlign=ContentAlignment.MiddleLeft; b.Padding=new Padding(18,0,0,0); b.FlatAppearance.BorderSize=0; return b;
    }

    static void SetNav(Button active, Button inactive)
    {
        active.BackColor=Color.FromArgb(232,241,255); active.ForeColor=Color.FromArgb(37,99,235);
        inactive.BackColor=Color.Transparent; inactive.ForeColor=Color.FromArgb(51,65,85);
    }

    static Button MakeTextTool(string text)
    {
        var b = new Button { Text=text, AutoSize=true, Height=30, FlatStyle=FlatStyle.Flat, BackColor=Color.White, ForeColor=Color.FromArgb(51,65,85), Font=new("Segoe UI",9.5f), Cursor=Cursors.Hand, Margin=new Padding(6,1,0,1) };
        b.FlatAppearance.BorderSize=0; return b;
    }

    static void StyleAction(Button b, Color back, Color fore)
    {
        b.BackColor=back; b.ForeColor=fore; b.FlatStyle=FlatStyle.Flat; b.FlatAppearance.BorderColor=Color.FromArgb(203,213,225); b.FlatAppearance.BorderSize=back==Color.White?1:0; b.Font=new("Segoe UI",10,FontStyle.Bold); b.Cursor=Cursors.Hand; b.Height=44; b.Margin=new Padding(4,0,4,0);
    }

    static void Round(Control control, int radius)
    {
        void apply()
        {
            if (control.Width<=0 || control.Height<=0) return;
            using var path = new System.Drawing.Drawing2D.GraphicsPath();
            int d=radius*2; var r=new Rectangle(0,0,control.Width,control.Height);
            path.AddArc(r.X,r.Y,d,d,180,90); path.AddArc(r.Right-d,r.Y,d,d,270,90); path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90); path.AddArc(r.X,r.Bottom-d,d,d,90,90); path.CloseFigure();
            control.Region = new Region(path);
        }
        control.Resize += (_,_) => apply(); apply();
    }

    async Task StartAgentAsync(bool recovering = false, ProxyRoute? forcedRoute = null)
    {
        if (closing || starting || vpnBusy || vpnReconnect.Waiting || agent is not null || agentJob is not null) return;
        var generation = ++agentStartGeneration;
        starting = true; start.Enabled = false; restart.Enabled = false; stop.Enabled = true;
        if (!recovering) { recoveryAttempts = 0; recoverySuppressed = false; }
        nextRecovery = DateTimeOffset.MaxValue;
        SaveSettings();
        SetState("Connecting", "Starting Desktop Commander remote agent...");
        Append("INFO", "Starting Desktop Commander through npx");
        try
        {
            var externalAgent = await ExternalAgentExistsAsync();
            if (closing || generation != agentStartGeneration) return;
            if (externalAgent)
                throw new InvalidOperationException("An external Desktop Commander remote Agent is already running. Stop it yourself before starting Manager.");
            var npxPath = @"C:\Program Files\nodejs\npx.cmd";
            if (!File.Exists(npxPath))
                throw new FileNotFoundException("npx.cmd was not found. Node.js must be installed.", npxPath);

            var version = agentVersion.Text.Trim();
            if (!System.Text.RegularExpressions.Regex.IsMatch(version, @"\A(?:latest|[0-9]+\.[0-9]+\.[0-9]+)\z"))
                throw new InvalidOperationException("Use an exact Agent version (e.g. 0.3.5) or latest.");
            var command = $"\"{npxPath}\" --yes @wonderwhy-er/desktop-commander@{version} remote";
            Append("INFO", $"Requested Agent version: {version}");
            var psi = new ProcessStartInfo("cmd.exe", $"/d /s /c \"{command}\"")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                CreateNoWindow = true,
                WorkingDirectory = AppContext.BaseDirectory
            };
            Append("INFO", $"Launcher: {npxPath}");
            var selectedRoute=await ResolveAgentRouteAsync(recovering,forcedRoute);
            if(closing || generation != agentStartGeneration) return;
            activeProxyRoute=selectedRoute;
            nextRouteCheck=DateTimeOffset.UtcNow.AddSeconds(agentVpnProfile is not null?10:30);
            if(agentVpnProfile is not null)
            {
                PerAppVpn.PreparePrivateNode();
                PerAppVpn.ConfigureLauncher(psi,version);
                Append("INFO","Using dedicated Node runtime under the application-only VPN policy.");
            }
            UpdateProxyFooter();
            if (selectedRoute is not null)
            {
                var uri = selectedRoute.EnvironmentUri;
                psi.Environment.Remove("ALL_PROXY"); psi.Environment.Remove("all_proxy");
                psi.Environment["NODE_USE_ENV_PROXY"] = "1";
                psi.Environment["NODE_USE_SYSTEM_CA"] = "1";
                psi.Environment["HTTP_PROXY"] = uri;
                psi.Environment["HTTPS_PROXY"] = uri;
                psi.Environment["http_proxy"] = uri;
                psi.Environment["https_proxy"] = uri;
                psi.Environment["npm_config_proxy"] = uri;
                psi.Environment["npm_config_https_proxy"] = uri;
                psi.Environment["NO_PROXY"] = "localhost,127.0.0.1,::1";
                psi.Environment["no_proxy"] = "localhost,127.0.0.1,::1";
                Append("INFO", $"Proxy enabled: {selectedRoute.DisplayName}");
            }
            else
            {
                psi.Environment.Remove("HTTP_PROXY"); psi.Environment.Remove("HTTPS_PROXY");
                psi.Environment.Remove("http_proxy"); psi.Environment.Remove("https_proxy");
                psi.Environment.Remove("ALL_PROXY"); psi.Environment.Remove("all_proxy");
                psi.Environment["NO_PROXY"] = "*"; psi.Environment["no_proxy"] = "*";
                psi.Environment["npm_config_proxy"] = "";
                psi.Environment["npm_config_https_proxy"] = "";
                psi.Environment["NODE_USE_ENV_PROXY"] = "0";
                Append("INFO", agentVpnProfile is not null ? "Windows L2TP application-only policy verified; managed runtime selected." : "Proxy disabled for agent");
            }

            agentJob = new AgentProcessJob();
            var process = new Process { StartInfo = AgentHost.Build(psi), EnableRaisingEvents = true };
            agent = process;
            process.OutputDataReceived += (_, e) => { if (e.Data != null) HandleLine(process, e.Data); };
            process.ErrorDataReceived += (_, e) => { if (e.Data != null) HandleLine(process, e.Data); };
            process.Exited += (_, _) =>
            {
                if (IsDisposed || !IsHandleCreated) return;
                try { BeginInvoke(() =>
                {
                    if (!ReferenceEquals(agent, process)) return;
                    var code = process.ExitCode;
                    var exitedRoute = activeProxyRoute;
                    Append("WARN", $"Agent host exited (code {code}); verifying entire process tree.");
                    if (!TryClearAgent()) return;
                    lastExitedRoute=code!=0?exitedRoute:null;
                    FinishStopped("Agent exited (code " + code + "); no owned processes remain.", false);
                    if (!closing && autoRecover.Checked && !recoverySuppressed && code != 0 && recoveryAttempts < 3)
                    {
                        var delay = 15 * (1 << recoveryAttempts++);
                        nextRecovery = DateTimeOffset.UtcNow.AddSeconds(delay);
                        SetState("Degraded", $"Agent exited; retry in {delay}s ({recoveryAttempts}/3)");
                    }
                }); } catch (InvalidOperationException) { }
            };
            if (!process.Start()) throw new InvalidOperationException("Could not start the Agent host.");
            agentHostStarted = true;
            agentJob.Assign(process);
            agentHostAssigned = true;
            process.BeginOutputReadLine(); process.BeginErrorReadLine();
            AgentHost.Release(process, psi);
            startedAt = DateTime.Now; timer.Start();
            start.Enabled = false; stop.Enabled = true; UpdateProxyFooter();
            Append("INFO", "Agent process tree is protected by a Windows Job Object.");
        }
        catch (Exception ex)
        {
            if (closing || generation != agentStartGeneration) return;
            Append("ERROR", ex.Message);
            if (TryClearAgent())
            {
                FinishStopped("Agent did not start; no owned processes remain.", false);
                SetState("Error", ex.Message);
            }
        }
        finally
        {
            starting = false;
            if (generation != agentStartGeneration && agent is null)
            {
                activeProxyRoute=null; agentVpnProfile=null; UpdateProxyFooter();
            }
            start.Enabled = !closing && agent is null && agentJob is null;
            restart.Enabled = !closing && !agentCleanupPending;
        }
    }

    // Do not discard the job or claim Disconnected until the kernel confirms zero members.
    bool TryClearAgent()
    {
        agentCleanupPending = true;
        try
        {
            if (agentJob is not null && !agentJob.TerminateAndWait(TimeSpan.FromSeconds(5)))
                throw new InvalidOperationException("Agent processes are still stopping. Click Stop again.");
            // If assignment failed, the launch gate was never released: only the host can exist.
            if (agentHostStarted && !agentHostAssigned && agent is not null && !agent.HasExited)
            {
                agent.Kill();
                if (!agent.WaitForExit(3000)) throw new InvalidOperationException("Agent host is still stopping. Click Stop again.");
            }
            agentJob?.Dispose(); agentJob = null;
            agent?.Dispose(); agent = null;
            agentHostStarted = agentHostAssigned = agentCleanupPending = false;
            return true;
        }
        catch (Exception ex)
        {
            recoverySuppressed = true; nextRecovery = DateTimeOffset.MaxValue;
            Append("ERROR", "Stop not verified: " + ex.Message);
            SetState("Error", "Agent cleanup not verified. Click Stop again; restart is blocked.");
            start.Enabled = false; stop.Enabled = true; restart.Enabled = false;
            return false;
        }
    }

    void FinishStopped(string message, bool vpnRecoveryStop)
    {
        startedAt = null; activeProxyRoute=null; agentVpnProfile=null; UpdateProxyFooter();
        start.Enabled = !starting && !closing; stop.Enabled = vpnRecoveryStop && vpnResumeAgent;
        restart.Enabled = !starting && !closing;
        SetState("Disconnected", message);
        device.Text = "-"; session.Text = "-"; mcpUser.Text = "-"; uptime.Text = footerUptime.Text = "Uptime: 00:00:00";
    }

    bool StopAgent(bool vpnRecoveryStop=false)
    {
        if(!vpnRecoveryStop)vpnResumeAgent=false;
        ++agentStartGeneration; // Cancel an in-flight asynchronous startup before it releases the launch gate.
        recoverySuppressed = true; nextRecovery = DateTimeOffset.MaxValue;
        if (agent is not null || agentJob is not null) Append("INFO", "Stopping complete Agent process tree...");
        if (!TryClearAgent()) return false;
        FinishStopped("Agent stopped; zero owned processes remain.", vpnRecoveryStop);
        Append("SUCCESS", "Agent stopped; zero owned processes remain.");
        return true;
    }

    void HandleLine(Process source, string raw)
    {
        var entry = AgentLogParser.Parse(raw);
        if (entry is null || IsDisposed || !IsHandleCreated) return;
        try { BeginInvoke(() =>
        {
            if (!ReferenceEquals(agent, source) || agentCleanupPending) return;
            Append(entry.Level, entry.Message);
            switch(entry.Signal)
            {
                case AgentSignal.Ready:
                    SetState("Connected", "Agent reports ready; waiting for remote tool activity");
                    break;
                case AgentSignal.ToolReceived:
                    SetState("Connected", "Remote tool request received; Agent is reachable");
                    break;
                case AgentSignal.ToolCompleted:
                    SetState("Connected", "Remote tool executed locally at " + DateTime.Now.ToString("HH:mm:ss"));
                    break;
                case AgentSignal.Connecting:
                    SetState("Connecting", "Remote channel is connecting...");
                    break;
                case AgentSignal.Degraded:
                    SetState("Degraded", "Agent reports a communication problem; inspect the activity log");
                    WriteDiagnostic("Agent reported a channel or result-delivery warning");
                    break;
                case AgentSignal.Identity:
                    switch(entry.IdentityKey?.ToUpperInvariant())
                    {
                        case "DEVICE ID": device.Text=entry.IdentityValue; break;
                        case "DEVICE NAME": computerName.Text=entry.IdentityValue; break;
                        case "USER": mcpUser.Text=entry.IdentityValue; break;
                    }
                    break;
                case AgentSignal.SessionRestored:
                    session.Text="Restored";
                    break;
            }
        }); } catch (InvalidOperationException) { }
    }

    void Append(string level, string message)
    {
        message=RedactRouteSecrets(message);
        var time = DateTime.Now.ToString("HH:mm:ss");
        if (log.TextLength > 250000) { log.Select(0,50000); log.SelectedText = ""; }
        log.SelectionStart = log.TextLength; log.SelectionLength = 0; log.SelectionColor = Color.FromArgb(203,213,225);
        log.AppendText(time + "  ");
        log.SelectionColor = level switch { "SUCCESS" => Color.FromArgb(34,197,94), "WARN" => Color.FromArgb(245,158,11), "ERROR" => Color.FromArgb(248,113,113), _ => Color.FromArgb(56,189,248) };
        log.AppendText($"[{level,-7}] ");
        log.SelectionColor = Color.FromArgb(226,232,240); log.AppendText(message + Environment.NewLine);
        log.SelectionStart = log.TextLength; log.ScrollToCaret();
    }

    void SetState(string value, string sub)
    {
        if (status.Text != value) { stateSince = DateTimeOffset.UtcNow; WriteDiagnostic("State: " + value); }
        status.Text = value; detail.Text = sub; footerState.Text = value;
        systemHealth.Text = value == "Connected" ? "Agent online" : value;
        operational.Text = systemHealth.Text;
        operational.BackColor = value == "Connected" ? Color.FromArgb(220,252,231) : value is "Connecting" or "Degraded" ? Color.FromArgb(254,243,199) : Color.FromArgb(226,232,240);
        operational.ForeColor = value == "Connected" ? Color.FromArgb(21,128,61) : value is "Connecting" or "Degraded" ? Color.FromArgb(146,64,14) : Color.FromArgb(71,85,105);
        status.ForeColor = value switch { "Connected" => Color.FromArgb(22,163,74), "Connecting" or "Degraded" => Color.FromArgb(217,119,6), "Error" => Color.FromArgb(220,38,38), _ => Color.FromArgb(71,85,105) };
        statusDot.BackColor = value switch { "Connected" => Color.FromArgb(34,197,94), "Connecting" or "Degraded" => Color.FromArgb(245,158,11), "Error" => Color.FromArgb(239,68,68), _ => Color.FromArgb(148,163,184) };
    }

    void UpdateUptime()
    {
        if (startedAt is null) { uptime.Text = footerUptime.Text = "Uptime: 00:00:00"; return; }
        if (status.Text == "Connecting" && DateTimeOffset.UtcNow - stateSince > TimeSpan.FromMinutes(2))
            SetState("Degraded", "Agent readiness not confirmed; inspect log (no forced restart)");
        var elapsed = DateTime.Now - startedAt.Value;
        var u = $"{(int)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}"; uptime.Text = "Uptime: " + u; footerUptime.Text = "Uptime: " + u;
    }

    async Task<bool> ExternalAgentExistsAsync()
    {
        var psi = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        psi.ArgumentList.Add("-NoProfile"); psi.ArgumentList.Add("-NonInteractive"); psi.ArgumentList.Add("-Command");
        psi.ArgumentList.Add("$ErrorActionPreference='Stop'; @(Get-CimInstance Win32_Process -Filter \"Name='node.exe'\" | Where-Object { $_.CommandLine -match 'desktop-commander' -and $_.CommandLine -match '(?i)(^|\\s)remote(\\s|$)' }).Count");
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("Cannot check existing Agent.");
        var output = p.StandardOutput.ReadToEndAsync(); var errors = p.StandardError.ReadToEndAsync();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        try { await p.WaitForExitAsync(cts.Token); }
        catch (OperationCanceledException) { try { p.Kill(); } catch { } throw new InvalidOperationException("Agent duplicate check timed out."); }
        await errors;
        if (p.ExitCode != 0 || !int.TryParse((await output).Trim(), out var count)) throw new InvalidOperationException("Could not verify whether another Agent is active.");
        return count > 0;
    }

    void WriteDiagnostic(string message)
    {
        try
        {
            Directory.CreateDirectory(logDirectory);
            var file = Path.Combine(logDirectory, "manager-" + DateTime.Now.ToString("yyyy-MM-dd") + ".log");
            File.AppendAllText(file, DateTimeOffset.Now.ToString("O") + " " + message + Environment.NewLine);
        }
        catch { }
    }

    async Task ProbeNetworkAsync()
    {
        if(probing) return;
        probing=true;probeButton.Enabled=false;probeLabel.Text="Testing HTTPS...";
        try
        {
            var route=agent is {HasExited:false}?activeProxyRoute:(useProxy.Checked?PrimaryProxy():null);
            if((agent is {HasExited:false} && agentVpnProfile is not null) || (agent is null && useVpn.Checked))
            {
                var target=agent is {HasExited:false}?agentVpnProfile:null;
                var profile=(await ReadVpnProfilesAsync()).SingleOrDefault(p=>p.Name==(target?.Name??savedVpnName) && p.AllUsers==(target?.AllUsers??savedVpnAllUsers));
                if(profile is null || !profile.Ready)
                    throw new InvalidOperationException("VPN unavailable");
                route=null;
            }
            var result=await ConnectionRoutes.ProbeAsync(route);
            probeLabel.Text=result.Message+"; MCP unverified";
            probeLabel.ForeColor=result.Reachable?Color.ForestGreen:Color.Firebrick;
            WriteDiagnostic(result.Message+"; HTTPS only");
        }
        catch {probeLabel.Text="HTTPS failed; MCP unverified";probeLabel.ForeColor=Color.Firebrick;WriteDiagnostic("HTTPS failed");}
        finally {probing=false;probeButton.Enabled=true;}
    }

    async Task OpenUsageDashboardAsync(bool show,bool refresh)
    {
        if(closing)return;
        try
        {
            if(usageDashboard is null)
            {
                // Use the selected Agent proxy endpoint (credentials are never passed
                // into the browser command line; the browser handles its own sign-in).
                string? endpoint=useProxy.Checked?(activeProxyRoute??PrimaryProxy()).Endpoint.GetLeftPart(UriPartial.Authority):null;
                usageDashboard=new UsageDashboardForm(endpoint,value=>{if(!closing){value.Save(creditPath);LoadCredit();}},
                    message=>{if(!closing){usageSyncStatus=message;LoadCredit();}},
                    enabled=>{usageAutoRefresh=enabled;SaveSettings();});
                if(show){usageAutoRefresh=true;SaveSettings();}
            }
            if(show)
            {
                if(!usageDashboard.Visible)usageDashboard.Show(this);
                else usageDashboard.Activate();
            }
            await usageDashboard.InitializeAsync();
            if(refresh)await usageDashboard.RefreshAsync();
        }
        catch {usageSyncStatus="Usage browser unavailable; check network or proxy.";LoadCredit();}
    }

    void LoadCredit()
    {
        lastCreditRead=DateTimeOffset.UtcNow;
        var value=UsageSnapshot.Read(creditPath,lastCreditRead);
        if(value is null || !value.IsCurrentMonth(lastCreditRead))
        {
            creditLabel.Text="Credit: unavailable";creditBar.Value=0;creditTime.Text="";creditLabel.ForeColor=Color.DimGray;
            creditDetails.Text=value is not null?"Previous month; refresh official Usage":usageSyncStatus;
            statusTips.SetToolTip(creditDetails,creditDetails.Text);
            return;
        }
        var age=lastCreditRead-value.UpdatedUtc;
        creditLabel.Text=$"Credit: {value.Percent}% remaining";
        creditBar.Value=value.Percent;
        creditTime.Text=value.UpdatedUtc.ToLocalTime().ToString("MM-dd HH:mm")+(age.TotalMinutes>15?" / stale":"");
        creditLabel.ForeColor=age.TotalMinutes>15?Color.DarkOrange:value.Percent<=20?Color.Firebrick:Color.FromArgb(21,128,61);
        if(value.HasCounts)
        {
            creditDetails.Text=$"{value.Used:N0} / {value.Limit:N0} used ({100-value.Percent}%)"+(string.IsNullOrWhiteSpace(value.Reset)?"":" | Resets "+value.Reset);
        }
        else creditDetails.Text=value.Source.StartsWith("Manual",StringComparison.OrdinalIgnoreCase)?"Manually saved percentage; refresh Usage for counts":"Official saved percentage; open Usage for exact counts";
        statusTips.SetToolTip(creditDetails,creditDetails.Text+" | "+value.Source+" | "+usageSyncStatus);
    }

    void EnterCredit()
    {
        using var dialog = new Form { Text = "Enter remaining % from official Usage", Width = 380, Height = 160, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false };
        var number = new NumericUpDown { Minimum = 0, Maximum = 100, Value = creditBar.Value, Left = 20, Top = 15, Width = 100 };
        var ok = new Button { Text = "Save", DialogResult = DialogResult.OK, Left = 150, Top = 15 };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Left = 235, Top = 15 };
        dialog.Controls.Add(number); dialog.Controls.Add(ok); dialog.Controls.Add(cancel); dialog.AcceptButton = ok; dialog.CancelButton = cancel;
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try { new UsageSnapshot((int)number.Value,DateTimeOffset.UtcNow,"Manual dashboard entry").Save(creditPath);LoadCredit(); }
        catch (Exception ex) { MessageBox.Show(this,ex.Message,"Cannot save usage"); }
    }

    Task TestProxyAsync() => TestProxyRouteAsync(PrimaryProxy(),proxyTest,testProxy);

    void UpdateProxyControls()
    {
        foreach(var c in new Control[]{proxyScheme,proxyHost,proxyPort,proxyUser,proxyPassword,testProxy,useBackup}) c.Enabled=useProxy.Checked;
        foreach(var c in new Control[]{backupScheme,backupHost,backupPort,backupUser,backupPassword,testBackup}) c.Enabled=useProxy.Checked && useBackup.Checked;
        useVpn.Enabled=useProxy.Enabled=!vpnBusy;
        vpnUsername.Enabled=vpnPassword.Enabled=rememberVpn.Enabled=vpnAutoReconnect.Enabled=!vpnBusy && useVpn.Checked;
        saveConnection.Enabled=!vpnBusy;
        vpnProfiles.Enabled=!vpnBusy;
        refreshVpn.Enabled=!vpnBusy;
        connectVpn.Enabled=!vpnBusy && vpnProfiles.SelectedItem is VpnProfile;
        disconnectVpn.Enabled=vpnDialing || (!vpnBusy && vpnProfiles.SelectedItem is VpnProfile);
        vpnSettings.Enabled=!vpnBusy; removeVpn.Enabled=!vpnBusy && vpnProfiles.SelectedItem is VpnProfile {Status:"Disconnected"};
    }

    void UpdateProxyFooter()
    {
        string configured=useVpn.Checked?(vpnReconnect.Waiting?"L2TP reconnecting":vpnReconnect.Armed?"L2TP VPN connected":"L2TP app-only configured"):useProxy.Checked?(useBackup.Checked?"Primary + Backup":"Primary"):"Direct";
        footerProxy.Text=agent is {HasExited:false} && activeProxyRoute is not null
            ? "Route: "+activeProxyRoute.Name
            : agent is {HasExited:false} && agentVpnProfile is not null ? "Route: L2TP (App Only)" : "Route: "+configured;
        statusTips.SetToolTip(footerProxy,footerProxy.Text);
    }

    bool SaveSettings()
    {
        try
        {
            var s = new Settings(useProxy.Checked, proxyScheme.Text, proxyHost.Text.Trim(), (int)proxyPort.Value, proxyUser.Text, agentVersion.Text.Trim(), autoRecover.Checked, useBackup.Checked, backupScheme.Text, backupHost.Text.Trim(), (int)backupPort.Value, backupUser.Text, useVpn.Checked, savedVpnName, savedVpnAllUsers,vpnAutoReconnect.Checked,usageAutoRefresh);
            var temporary=settingsPath+".tmp";
            File.WriteAllText(temporary,JsonSerializer.Serialize(s,new JsonSerializerOptions {WriteIndented=true}));
            File.Move(temporary,settingsPath,true);
            return true;
        }
        catch { return false; }
    }

    void LoadSettings()
    {
        try
        {
            if (!File.Exists(settingsPath)) return;
            var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(settingsPath));
            if (s is null) return;
            useProxy.Checked = s.UseProxy;
            proxyScheme.SelectedItem = s.Scheme;
            proxyHost.Text = s.Host;
            if (s.Port is > 0 and <= 65535) proxyPort.Value = s.Port;
            proxyUser.Text = s.User ?? "";
            agentVersion.Text = string.IsNullOrWhiteSpace(s.AgentVersion) ? "0.3.5" : s.AgentVersion;
            autoRecover.Checked = s.AutoRecover;
            proxyPassword.Text = "";
            useBackup.Checked=s.UseBackup;
            backupScheme.SelectedItem=s.BackupScheme is "http" or "https"?s.BackupScheme:"http";
            backupHost.Text=s.BackupHost??"";
            if(s.BackupPort is >0 and <=65535) backupPort.Value=s.BackupPort;
            backupUser.Text=s.BackupUser??"";
            backupPassword.Text="";
            savedVpnName=s.VpnName??"";savedVpnAllUsers=s.VpnAllUsers;useVpn.Checked=s.UseVpn;vpnAutoReconnect.Checked=s.VpnAutoReconnect;usageAutoRefresh=s.UsageAutoRefresh;
        }
        catch { }
    }

    static string CleanLogLine(string raw)
    {
        var text = StripAnsi(raw).Trim();
        text = System.Text.RegularExpressions.Regex.Replace(text, @"^[^\x20-\x7E]+", "").TrimStart();
        return text;
    }

    static string? ExtractValue(string line, string marker)
    {
        var index = line.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (index < 0) return null;
        var value = line[(index + marker.Length)..].Trim();
        return value.Length == 0 ? null : value;
    }

    static string StripAnsi(string text) => System.Text.RegularExpressions.Regex.Replace(text, @"\x1B\[[0-?]*[ -/]*[@-~]", "");
    sealed record Settings(bool UseProxy,string Scheme,string Host,int Port,string? User,string? AgentVersion=null,bool AutoRecover=false,
        bool UseBackup=false,string? BackupScheme="http",string? BackupHost="",int BackupPort=8080,string? BackupUser="",
        bool UseVpn=false,string? VpnName="",bool VpnAllUsers=false,bool VpnAutoReconnect=true,bool UsageAutoRefresh=false);
}
