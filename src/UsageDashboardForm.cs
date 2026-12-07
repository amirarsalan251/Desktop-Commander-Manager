using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Text.Json;

namespace DesktopCommanderManager;

// A normal first-party dashboard browser session. Only the rendered Tool calls
// card is read; no cookies, tokens, network interception or private API calls.
internal sealed class UsageDashboardForm : Form
{
    internal const string DashboardUrl="https://mcp.desktopcommander.app/";
    internal const string ReadCardScript="""
    (() => {
      if (location.origin !== 'https://mcp.desktopcommander.app') return null;
      const visible=e => e.getClientRects().length>0 && getComputedStyle(e).visibility!=='hidden' && getComputedStyle(e).display!=='none';
      const normalize=s => (s||'').replace(/\s+/g,' ').trim();
      const label=Array.from(document.querySelectorAll('h1,h2,h3,h4,h5,h6,p,span,div,label')).filter(e=>visible(e)&&normalize(e.innerText).toLowerCase()==='tool calls');
      for(const e of label) {
        let node=e;
        for(let i=0;i<7&&node&&node!==document.body;i++,node=node.parentElement) {
          const text=normalize(node.innerText);
          if(text.length>700) break;
          if(/\b\d[\d, ]*\s+of\s+\d[\d, ]*\s+this month\b/i.test(text)) return text;
        }
      }
      return null;
    })()
    """;
    const string OpenUsageScript="""
    (() => {
      if(location.origin!=='https://mcp.desktopcommander.app')return false;
      const matches=Array.from(document.querySelectorAll('a,button,[role=tab]')).filter(e=>e.getClientRects().length>0 && (e.innerText||'').trim().toLowerCase()==='usage' && !e.disabled);
      if(matches.length!==1)return false;
      matches[0].click();return true;
    })()
    """;
    readonly WebView2 view=new(){Dock=DockStyle.Fill};
    readonly Label state=new(){Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,Padding=new Padding(8,0,0,0)};
    readonly System.Windows.Forms.Timer poll=new(){Interval=5000};
    readonly Action<UsageSnapshot> saveSnapshot;
    readonly Action<string> report;
    readonly string? proxy;
    readonly string profile;
    bool initialized,initializing,polling,disposing,auto=true,seenCard,navigating;
    DateTimeOffset nextReload=DateTimeOffset.MaxValue,nextUsageClick=DateTimeOffset.MinValue;
    long pageVersion,lastSavedPage=-1;
    string? lastCard;

    internal UsageDashboardForm(string? proxyEndpoint,Action<UsageSnapshot> save,Action<string> reportStatus,Action<bool> changeAuto)
    {
        proxy=proxyEndpoint;saveSnapshot=save;report=reportStatus;
        profile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DesktopCommanderManager","UsageDashboard",proxy is null?"Direct":"Proxy");
        Text="Desktop Commander — Official Usage";Size=new Size(920,680);MinimumSize=new Size(640,480);
        StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=Padding.Empty};
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,42));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,34));
        var top=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Padding=new Padding(5,4,0,0)};
        var home=new Button{Text="Usage home",Width=100,Height=30};
        var refresh=new Button{Text="Refresh usage",Width=110,Height=30};
        var enable=new CheckBox{Text="Auto refresh (60 s)",Checked=true,AutoSize=true,Margin=new Padding(15,8,5,0)};
        top.Controls.Add(home);top.Controls.Add(refresh);top.Controls.Add(enable);
        top.Controls.Add(new Label{Text="Sign in with the same MCP account.",AutoSize=true,Margin=new Padding(6,8,0,0)});
        layout.Controls.Add(top,0,0);layout.Controls.Add(view,0,1);layout.Controls.Add(state,0,2);Controls.Add(layout);
        home.Click+=(_,_)=>{if(initialized)view.CoreWebView2.Navigate(DashboardUrl);};
        refresh.Click+=async (_,_)=>await RefreshAsync();
        enable.CheckedChanged+=(_,_)=>{auto=enable.Checked;changeAuto(auto);if(auto&&seenCard)nextReload=DateTimeOffset.UtcNow.AddMinutes(1);};
        poll.Tick+=async (_,_)=>await PollAsync();
        FormClosing+=(_,e)=>{if(!disposing && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}};
        SetStatus("Sign in and open Usage. The browser session stays on this computer.");
    }

    void SetStatus(string text)
    {
        if(disposing||IsDisposed)return;state.Text=text;report(text);
    }

    static bool IsOfficial(string? url)=>Uri.TryCreate(url,UriKind.Absolute,out var u)&&u.Scheme=="https"&&
        u.Host.Equals("mcp.desktopcommander.app",StringComparison.OrdinalIgnoreCase)&&u.IsDefaultPort;

    internal async Task InitializeAsync()
    {
        if(initialized||initializing||disposing)return;
        initializing=true;
        try
        {
            Directory.CreateDirectory(profile);
            var options=new CoreWebView2EnvironmentOptions(proxy is null?"":"--proxy-server="+proxy);
            // Explicitly create handles on the WinForms UI thread even for a hidden auto-sync window.
            _=Handle;_=view.Handle;
            var env=await CoreWebView2Environment.CreateAsync(null,profile,options);
            if(disposing)return;
            await view.EnsureCoreWebView2Async(env);
            if(disposing)return;
            view.CoreWebView2.Settings.AreDevToolsEnabled=false;
            view.CoreWebView2.Settings.IsStatusBarEnabled=true;
            view.CoreWebView2.NavigationStarting+=(_,_)=>navigating=true;
            view.CoreWebView2.NavigationCompleted+=async (_,e)=>{
                if(disposing)return;navigating=false;pageVersion++;seenCard=false;
                if(e.IsSuccess)await PollAsync();
                else SetStatus("Usage page could not load. Open the dashboard to check network/sign-in.");
            };
            view.CoreWebView2.NewWindowRequested+=(_,e)=>{e.Handled=true;view.CoreWebView2.Navigate(e.Uri);};
            view.SourceChanged+=(_,_)=>{if(!IsOfficial(view.Source?.ToString()))SetStatus("Sign in on the official page, then return to Usage.");};
            initialized=true;view.CoreWebView2.Navigate(DashboardUrl);poll.Start();
        }
        catch {SetStatus("Usage browser could not start. Use the dashboard button or manual entry.");}
        finally{initializing=false;}
    }

    internal async Task RefreshAsync()
    {
        if(disposing)return;
        await InitializeAsync();
        if(!initialized)return;
        if(IsOfficial(view.Source?.ToString()))
        {
            seenCard=false;nextReload=DateTimeOffset.MaxValue;view.CoreWebView2.Reload();
            SetStatus("Refreshing official Usage...");
        }
        else {Show();Activate();SetStatus("Sign in and open Usage first.");}
    }

    async Task PollAsync()
    {
        if(polling||disposing||!initialized||navigating||(!auto&&!Visible))return;
        if(!IsOfficial(view.Source?.ToString()))return;
        polling=true;
        try
        {
            if(auto&&seenCard&&DateTimeOffset.UtcNow>=nextReload)
            {
                seenCard=false;nextReload=DateTimeOffset.MaxValue;view.CoreWebView2.Reload();return;
            }
            var json=await view.CoreWebView2.ExecuteScriptAsync(ReadCardScript);
            if(disposing||!IsOfficial(view.Source?.ToString()))return;
            var card=JsonSerializer.Deserialize<string?>(json);
            var value=UsageCardParser.Parse(card,DateTimeOffset.UtcNow);
            if(value is not null)
            {
                if(!seenCard || lastCard!=card || lastSavedPage!=pageVersion)
                {
                    saveSnapshot(value);lastCard=card;lastSavedPage=pageVersion;
                    nextReload=DateTimeOffset.UtcNow.AddMinutes(1);
                    SetStatus("Synced from official Usage at "+DateTime.Now.ToString("HH:mm:ss"));
                }
                seenCard=true;return;
            }
            seenCard=false;
            if(DateTimeOffset.UtcNow>=nextUsageClick)
            {
                nextUsageClick=DateTimeOffset.UtcNow.AddSeconds(15);
                await view.CoreWebView2.ExecuteScriptAsync(OpenUsageScript);
            }
            SetStatus("Waiting for the Tool calls card. Sign in and open Usage if needed.");
        }
        catch{SetStatus("Usage refresh failed; keeping the last valid snapshot.");}
        finally{polling=false;}
    }

    internal void Shutdown()
    {
        disposing=true;poll.Stop();poll.Dispose();try{view.Dispose();}catch{}Dispose();
    }
}
