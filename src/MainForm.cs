using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace DesktopCommanderManager;

public sealed class MainForm : Form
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
    DateTime? startedAt;
    readonly string settingsPath = Path.Combine(AppContext.BaseDirectory, "settings.json");

    public MainForm()
    {
        Text = "Desktop Commander Manager";
        MinimumSize = new Size(980, 700);
        Size = new Size(1150, 780);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new("Segoe UI", 10);
        BuildUi();
        proxyScheme.Items.AddRange(["http", "https"]);
        proxyScheme.SelectedIndex = 0;
        LoadSettings();
        start.Click += async (_, _) => await StartAgentAsync();
        stop.Click += (_, _) => StopAgent();
        restart.Click += async (_, _) => { StopAgent(); await Task.Delay(700); await StartAgentAsync(); };
        testProxy.Click += async (_, _) => await TestProxyAsync();
        timer.Tick += (_, _) => UpdateUptime();
        FormClosing += (_, _) => { SaveSettings(); StopAgent(); };
        useProxy.CheckedChanged += (_, _) => { UpdateProxyControls(); UpdateProxyFooter(); };
        proxyHost.TextChanged += (_, _) => UpdateProxyFooter();
        proxyPort.ValueChanged += (_, _) => UpdateProxyFooter();
        proxyScheme.SelectedIndexChanged += (_, _) => UpdateProxyFooter();
        UpdateProxyControls();
        UpdateProxyFooter();
    }

    void BuildUi()
    {
        BackColor = Color.FromArgb(244,247,251);
        Font = new Font("Segoe UI", 10F, FontStyle.Regular, GraphicsUnit.Point);
        MinimumSize = new Size(1120, 720);
        Size = new Size(1480, 900);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, BackColor = BackColor };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 102));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

        var header = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
        var logo = new Label { Text = "DC", TextAlign = ContentAlignment.MiddleCenter, Font = new("Segoe UI", 13, FontStyle.Bold), ForeColor = Color.White, BackColor = Color.FromArgb(37,99,235), Size = new Size(52,52), Location = new Point(30,24) };
        header.Controls.Add(logo);
        header.Controls.Add(new Label { Text = "Desktop Commander Manager", Font = new("Segoe UI", 21, FontStyle.Bold), AutoSize = true, ForeColor = Color.FromArgb(15,23,42), Location = new Point(102,20) });
        header.Controls.Add(new Label { Text = "Manage your Desktop Commander MCP connection", Font = new("Segoe UI", 10), AutoSize = true, ForeColor = Color.FromArgb(100,116,139), Location = new Point(105,58) });
        root.Controls.Add(header,0,0);

        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = BackColor };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var side = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(14,22,14,0), BackColor = Color.FromArgb(248,250,253) };
        var navStatus = MakeNav("Status", true);
        var navProxy = MakeNav("Proxy", false);
        var navChrome = MakeNav("Chrome", false);
        side.Controls.Add(navStatus); side.Controls.Add(navProxy); side.Controls.Add(navChrome);
        body.Controls.Add(side,0,0);

        var host = new Panel { Dock = DockStyle.Fill, BackColor = BackColor, Padding = new Padding(18) };
        var statusPage = BuildStatusPage();
        var proxyPage = BuildProxyPanel();
        var chromePage = BuildChromePanel();
        statusPage.Dock = DockStyle.Fill; proxyPage.Dock = DockStyle.Fill; chromePage.Dock = DockStyle.Fill;
        host.Controls.Add(chromePage); host.Controls.Add(proxyPage); host.Controls.Add(statusPage);
        statusPage.BringToFront();

        void SelectPage(Control page, Button active)
        {
            foreach (var b in new[] { navStatus, navProxy, navChrome })
            {
                b.BackColor = Color.Transparent; b.ForeColor = Color.FromArgb(71,85,105);
            }
            active.BackColor = Color.FromArgb(232,241,255); active.ForeColor = Color.FromArgb(29,78,216);
            page.BringToFront();
        }
        navStatus.Click += (_,_) => SelectPage(statusPage, navStatus);
        navProxy.Click += (_,_) => SelectPage(proxyPage, navProxy);
        navChrome.Click += async (_,_) => { SelectPage(chromePage, navChrome); await InitializeBrowserAsync(); };

        body.Controls.Add(host,1,0);
        root.Controls.Add(body,0,1);

        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.White, ColumnCount = 4, Padding = new Padding(22,9,22,0) };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerState.Margin = new Padding(0,0,24,0); footerUptime.Margin = new Padding(0,0,24,0);
        footer.Controls.Add(footerState,0,0); footer.Controls.Add(footerUptime,1,0); footer.Controls.Add(footerProxy,2,0);
        footer.Controls.Add(new Label { Text = "Amir Ghadimi", AutoSize = true, ForeColor = Color.FromArgb(51,65,85), Font = new("Segoe UI",9,FontStyle.Bold) },3,0);
        root.Controls.Add(footer,0,2);
        Controls.Add(root);
    }

    Control BuildStatusPage()
    {
        var page = new TableLayoutPanel { RowCount = 3, ColumnCount = 1, BackColor = BackColor, Padding = new Padding(0) };
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 205));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));
        page.RowStyles.Add(new RowStyle(SizeType.Percent,100));

        var card = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(22), Margin = new Padding(0,0,0,10) };
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 76, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
        statusDot.Width = 62; statusDot.Height = 62;
        statusDot.Resize += (_,_) => { using var gp = new System.Drawing.Drawing2D.GraphicsPath(); gp.AddEllipse(0,0,statusDot.Width-1,statusDot.Height-1); statusDot.Region = new Region(gp); };
        top.Controls.Add(statusDot);
        var stateText = new FlowLayoutPanel { Width = 620, Height = 74, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        stateText.Controls.Add(status); stateText.Controls.Add(detail); stateText.Controls.Add(uptime); top.Controls.Add(stateText);
        var operational = new Label { Text = "All systems operational", AutoSize = false, Width = 190, Height = 42, TextAlign = ContentAlignment.MiddleCenter, BackColor = Color.FromArgb(231,248,237), ForeColor = Color.FromArgb(21,128,61), Font = new("Segoe UI",9,FontStyle.Bold), Margin = new Padding(10,8,0,0) };
        top.Controls.Add(operational); card.Controls.Add(top);

        var info = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 94, ColumnCount = 5, RowCount = 1, Padding = new Padding(0,5,0,0) };
        info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,19)); info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,19)); info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,22)); info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,20)); info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,20));
        info.Controls.Add(MakeInfoCard("COMPUTER", computerName),0,0); info.Controls.Add(MakeInfoCard("WINDOWS USER", windowsUser),1,0); info.Controls.Add(MakeInfoCard("MCP USER", mcpUser),2,0); info.Controls.Add(MakeInfoCard("MCP SERVER", server),3,0); info.Controls.Add(MakeInfoCard("DEVICE ID", device),4,0);
        card.Controls.Add(info); page.Controls.Add(card,0,0);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(0,9,0,8), FlowDirection = FlowDirection.LeftToRight };
        StyleAction(start, Color.FromArgb(22,163,74), Color.White); StyleAction(stop, Color.FromArgb(226,232,240), Color.FromArgb(100,116,139)); StyleAction(restart, Color.White, Color.FromArgb(30,41,59));
        start.Width = stop.Width = restart.Width = 140;
        start.Height = stop.Height = restart.Height = 44;
        start.Margin = stop.Margin = restart.Margin = new Padding(4,0,4,0);
        var clear = MakeButton("Clear log", Color.White, Color.FromArgb(51,65,85), 140); clear.Height = 44; clear.Margin = new Padding(4,0,4,0); clear.Click += (_,_) => log.Clear();
        actions.Controls.Add(start); actions.Controls.Add(stop); actions.Controls.Add(restart); actions.Controls.Add(clear); page.Controls.Add(actions,0,1);

        var logCard = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.White, RowCount = 2, ColumnCount = 1, Padding = new Padding(10), Margin = new Padding(0) };
        logCard.RowStyles.Add(new RowStyle(SizeType.Absolute,44)); logCard.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        var logBar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, BackColor = Color.White };
        logBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); logBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,80)); logBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,80));
        logBar.Controls.Add(new Label { Text = "Activity log", AutoSize = true, Font = new("Segoe UI",10,FontStyle.Bold), ForeColor = Color.FromArgb(30,41,59), Margin = new Padding(5,10,0,0) },0,0);
        var copy = MakeButton("Copy", Color.White, Color.FromArgb(51,65,85), 76); copy.Height=34; copy.Click += (_,_) => { if (log.TextLength>0) Clipboard.SetText(log.Text); };
        var clear2 = MakeButton("Clear", Color.White, Color.FromArgb(51,65,85),76); clear2.Height=34; clear2.Click += (_,_) => log.Clear();
        logBar.Controls.Add(copy,1,0); logBar.Controls.Add(clear2,2,0); logCard.Controls.Add(logBar,0,0);
        log.BackColor = Color.FromArgb(18,27,38); log.ForeColor = Color.FromArgb(226,232,240); log.Font = new("Consolas",9.5f); logCard.Controls.Add(log,0,1);
        page.Controls.Add(logCard,0,2); return page;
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

    Control BuildProxyPanel()
    {
        var outer = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(28) };
        outer.Controls.Add(new Label { Text = "Built-in Proxy", Font = new("Segoe UI",16,FontStyle.Bold), AutoSize = true, ForeColor = Color.FromArgb(15,23,42), Location = new Point(28,22) });
        outer.Controls.Add(new Label { Text = "Proxy settings apply only to Desktop Commander. Windows proxy is not changed.", AutoSize = true, ForeColor = Color.FromArgb(100,116,139), Location = new Point(30,58) });
        var form = new TableLayoutPanel { Location = new Point(28,96), Width = 720, Height = 305, ColumnCount = 2, RowCount = 7, BackColor = Color.White };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,220)); form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        form.Controls.Add(useProxy,0,0); form.SetColumnSpan(useProxy,2);
        AddField(form,1,"Protocol",proxyScheme); AddField(form,2,"Proxy host",proxyHost); AddField(form,3,"Proxy port",proxyPort); AddField(form,4,"Username (optional)",proxyUser); AddField(form,5,"Password (optional)",proxyPassword);
        var testRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
        StyleAction(testProxy,Color.FromArgb(37,99,235),Color.White); testRow.Controls.Add(testProxy); testRow.Controls.Add(proxyTest); form.Controls.Add(testRow,1,6);
        outer.Controls.Add(form); return outer;
    }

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

    async Task StartAgentAsync()
    {
        if (agent is { HasExited: false }) return;
        SaveSettings();
        SetState("Connecting", "Starting Desktop Commander remote agent...");
        Append("INFO", "Starting Desktop Commander through npx");
        try
        {
            var npxPath = @"C:\Program Files\nodejs\npx.cmd";
            if (!File.Exists(npxPath))
                throw new FileNotFoundException("npx.cmd was not found. Node.js must be installed.", npxPath);

            var command = $"\"{npxPath}\" --yes @wonderwhy-er/desktop-commander@latest remote";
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
            if (useProxy.Checked)
            {
                var uri = BuildProxyUri();
                psi.Environment["NODE_USE_ENV_PROXY"] = "1";
                psi.Environment["NODE_USE_SYSTEM_CA"] = "1";
                psi.Environment["HTTP_PROXY"] = uri;
                psi.Environment["HTTPS_PROXY"] = uri;
                psi.Environment["NO_PROXY"] = "localhost,127.0.0.1,::1";
                Append("INFO", $"Proxy enabled: {proxyScheme.Text}://{proxyHost.Text}:{proxyPort.Value}");
            }
            else
            {
                psi.Environment.Remove("HTTP_PROXY"); psi.Environment.Remove("HTTPS_PROXY");
                psi.Environment.Remove("http_proxy"); psi.Environment.Remove("https_proxy");
                psi.Environment["NO_PROXY"] = "*";
                psi.Environment["NODE_USE_ENV_PROXY"] = "0";
                Append("INFO", "Proxy disabled for agent");
            }

            agent = new Process { StartInfo = psi, EnableRaisingEvents = true };
            agent.OutputDataReceived += (_, e) => { if (e.Data != null) HandleLine(e.Data); };
            agent.ErrorDataReceived += (_, e) => { if (e.Data != null) HandleLine(e.Data); };
            agent.Exited += (_, _) => BeginInvoke(() => { SetState("Disconnected", $"Agent exited (code {agent?.ExitCode})"); start.Enabled = true; stop.Enabled = false; timer.Stop(); });
            if (!agent.Start()) throw new InvalidOperationException("Could not start the agent.");
            agent.BeginOutputReadLine(); agent.BeginErrorReadLine();
            startedAt = DateTime.Now; timer.Start();
            start.Enabled = false; stop.Enabled = true;
            await Task.CompletedTask;
        }
        catch (Exception ex)
        {
            Append("ERROR", ex.Message);
            SetState("Error", ex.Message);
            start.Enabled = true; stop.Enabled = false;
        }
    }

    void StopAgent()
    {
        try
        {
            if (agent is { HasExited: false })
            {
                Append("INFO", "Stopping agent...");
                agent.Kill(entireProcessTree: true);
                agent.WaitForExit(3000);
            }
        }
        catch (Exception ex) { Append("ERROR", ex.Message); }
        finally
        {
            agent?.Dispose(); agent = null; timer.Stop(); startedAt = null;
            start.Enabled = true; stop.Enabled = false;
            SetState("Disconnected", "Agent is not running");
            device.Text = "-"; session.Text = "-"; mcpUser.Text = "-"; uptime.Text = "Uptime: 00:00:00"; footerUptime.Text = "Uptime: 00:00:00"; footerUptime.Text = "Uptime: 00:00:00";
        }
    }

    void HandleLine(string raw)
    {
        var line = CleanLogLine(raw);
        if (line.Length == 0) return;
        BeginInvoke(() =>
        {
            var level = line.Contains("error", StringComparison.OrdinalIgnoreCase) || line.Contains("failed", StringComparison.OrdinalIgnoreCase) ? "ERROR"
                : line.Contains("online", StringComparison.OrdinalIgnoreCase) || line.Contains("Device ready", StringComparison.OrdinalIgnoreCase) ? "SUCCESS"
                : line.Contains("closed", StringComparison.OrdinalIgnoreCase) || line.Contains("retry", StringComparison.OrdinalIgnoreCase) ? "WARN" : "INFO";
            Append(level, line);
            if (line.Contains("Device ready", StringComparison.OrdinalIgnoreCase) || line.Contains("marked as online", StringComparison.OrdinalIgnoreCase))
                SetState("Connected", "Remote MCP is online and ready");
            else if (line.Contains("Recreating channel", StringComparison.OrdinalIgnoreCase) || line.Contains("Connecting to Remote MCP", StringComparison.OrdinalIgnoreCase))
                SetState("Connecting", "Remote channel is connecting...");
            var deviceIdValue = ExtractValue(line, "Device ID:");
            if (deviceIdValue is not null) device.Text = deviceIdValue;

            var deviceNameValue = ExtractValue(line, "Device Name:");
            if (deviceNameValue is not null) computerName.Text = deviceNameValue;

            var userValue = ExtractValue(line, "User:");
            if (userValue is not null) mcpUser.Text = userValue;

            if (line.Contains("Session restored", StringComparison.OrdinalIgnoreCase)) session.Text = "Restored";
        });
    }

    void Append(string level, string message)
    {
        var time = DateTime.Now.ToString("HH:mm:ss");
        log.SelectionStart = log.TextLength; log.SelectionLength = 0; log.SelectionColor = Color.FromArgb(203,213,225);
        log.AppendText(time + "  ");
        log.SelectionColor = level switch { "SUCCESS" => Color.FromArgb(34,197,94), "WARN" => Color.FromArgb(245,158,11), "ERROR" => Color.FromArgb(248,113,113), _ => Color.FromArgb(56,189,248) };
        log.AppendText($"[{level,-7}] ");
        log.SelectionColor = Color.FromArgb(226,232,240); log.AppendText(message + Environment.NewLine);
        log.SelectionStart = log.TextLength; log.ScrollToCaret();
    }

    void SetState(string value, string sub)
    {
        status.Text = value; detail.Text = sub; footerState.Text = value; systemHealth.Text = value == "Connected" ? "All systems operational" : value == "Connecting" ? "Connecting..." : "Offline";
        status.ForeColor = value switch { "Connected" => Color.FromArgb(22,163,74), "Connecting" => Color.FromArgb(217,119,6), "Error" => Color.FromArgb(220,38,38), _ => Color.FromArgb(71,85,105) };
        statusDot.BackColor = value switch { "Connected" => Color.FromArgb(34,197,94), "Connecting" => Color.FromArgb(245,158,11), "Error" => Color.FromArgb(239,68,68), _ => Color.FromArgb(148,163,184) };
    }

    void UpdateUptime()
    {
        if (startedAt is null) return;
        var u = (DateTime.Now - startedAt.Value).ToString(@"hh\:mm\:ss"); uptime.Text = "Uptime: " + u; footerUptime.Text = "Uptime: " + u;
    }

    async Task TestProxyAsync()
    {
        proxyTest.Text = "Testing...";
        try
        {
            var handler = new HttpClientHandler { Proxy = new WebProxy(BuildProxyUri()), UseProxy = true };
            using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(12) };
            using var res = await client.GetAsync("https://mcp.desktopcommander.app/api/mcp-info");
            proxyTest.Text = $"OK - HTTP {(int)res.StatusCode}";
            proxyTest.ForeColor = Color.ForestGreen;
        }
        catch (Exception ex)
        {
            proxyTest.Text = "Failed - " + ex.Message;
            proxyTest.ForeColor = Color.Firebrick;
        }
    }

    string BuildProxyUri()
    {
        var host = proxyHost.Text.Trim();
        if (string.IsNullOrWhiteSpace(host)) throw new InvalidOperationException("Proxy host is empty.");
        var auth = "";
        if (!string.IsNullOrWhiteSpace(proxyUser.Text))
            auth = Uri.EscapeDataString(proxyUser.Text) + ":" + Uri.EscapeDataString(proxyPassword.Text) + "@";
        return $"{proxyScheme.Text}://{auth}{host}:{proxyPort.Value}";
    }

    void UpdateProxyControls()
    {
        foreach (var c in new Control[] { proxyScheme, proxyHost, proxyPort, proxyUser, proxyPassword, testProxy }) c.Enabled = useProxy.Checked;
    }

    void UpdateProxyFooter()
    {
        footerProxy.Text = useProxy.Checked ? $"Proxy: {proxyHost.Text.Trim()}:{proxyPort.Value} (Enabled)" : "Proxy: Direct";
    }

    void SaveSettings()
    {
        try
        {
            var s = new Settings(useProxy.Checked, proxyScheme.Text, proxyHost.Text.Trim(), (int)proxyPort.Value, proxyUser.Text);
            File.WriteAllText(settingsPath, JsonSerializer.Serialize(s, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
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
            proxyPassword.Text = "";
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
    sealed record Settings(bool UseProxy, string Scheme, string Host, int Port, string? User);
}



