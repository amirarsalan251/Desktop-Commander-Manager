# Desktop Commander Manager

A Windows Forms manager for launching, monitoring, and controlling the Desktop Commander remote MCP connection from Windows, with built-in proxy configuration, live logs, connection information, and a multi-tab WebView2 browser.

<div dir="rtl">

یک برنامه Windows Forms برای راه‌اندازی، مانیتور و کنترل اتصال Remote MCP نرم‌افزار Desktop Commander در ویندوز است. این برنامه تنظیمات Proxy داخلی، لاگ زنده، اطلاعات اتصال و مرورگر چندتب WebView2 را در یک محیط در اختیار کاربر قرار می‌دهد.

</div>

---

## Version 2.0.0-rc.13
- Stop owns the entire Agent process tree through a Windows Job Object. Start remains blocked until the kernel confirms zero owned processes, including orphaned descendants; unexpected Manager exit also closes the job. Stop cancels in-progress startup and automatic Agent recovery. External Agents and unrelated Node.js processes are never stopped by Manager. The VPN connection is controlled separately.
- Proxy page: save Primary and Backup HTTP/HTTPS proxies independently. Enable automatic failover to test Primary first, then Backup; if both fail, do not start the Agent using direct routing. With an Agent running, three consecutive failed HTTPS checks (about 30 seconds apart) plus a healthy alternate can restart the managed Agent on that alternate, with at most three live switches per manual Start.
- If Auto recover is enabled, a nonzero Agent exit can also retry the alternate first. HTTPS reachability does not demonstrate MCP, MQTT or Broadcast health, and the upstream Agent may not honor a proxy for every transport.
- L2TP Application Only: on the Proxy page choose Use L2TP — Application Only, Create profile (server and IPsec pre-shared key), then enter Username and Password on the Proxy page and click Connect. Verify the status before Start. The Manager creates a current-user VPNv2 profile with system-wide SplitTunnel and ForceTunnel filters only for the Manager executable and its private Agent Node path. Disconnect stops a running VPN-mode managed Agent. No full-tunnel or direct fallback is intentionally selected. Windows stores the PSK. Optional Remember credentials securely stores the VPN login in the current-user Windows Credential Manager, never in settings.json. Uncheck it and save settings to remove the saved login. Node.js/npm in Program Files is required; administrator rights may be necessary. Chrome/WebView2 and unrelated Node applications are not included. Moving the executable changes the profile identity; remove the old disconnected profile before moving. Real server connectivity and packet-level isolation still require acceptance testing; the periodic policy check is not a packet-level kill switch.
- **VPN Auto reconnect (3 s)** is enabled by default. Click Connect once with valid credentials to arm monitoring. After a detected drop, the Manager stops the managed Agent (if running), waits three seconds, then re-verifies policy and attempts the VPN connection. A failed transient attempt is retried after another three seconds. The previously running Agent resumes only after VPN route verification succeeds. Disconnect, disabling VPN recovery, changing route mode, closing the Manager, invalid credentials or unsafe policy cancel recovery; Stop cancels the Agent's pending restart. Windows negotiation can take longer than three seconds; no direct fallback is intentional, and this is not a packet-level kill switch.
- Agent status uses actual readiness/channel events and tool-call envelopes, never arbitrary command arguments or JSON results. The Activity Log summarizes tool names instead of exposing payloads. The green Connected state indicates Agent readiness or observed tool activity; HTTPS testing is not proof of end-to-end MCP response delivery.
- Both proxy usernames and endpoints are saved; passwords are not persisted. Chrome continues using its independent Primary proxy configuration.
- Run the connection smoke test with dotnet run --project tests/ConnectionSmoke/ConnectionSmoke.csproj -c Release.
- Quick Info and Recovery & Network appear side by side and expand independently. Includes a DC application icon.
- Default Agent is pinned to 0.3.5. Change Agent version explicitly, or enter latest to opt into updates.
- Device ready indicates Agent-reported readiness, not verified remote execution.
- Auto recover on exit is optional: up to three retries after a nonzero exit (15, 30, 60 seconds). Manual Stop cancels retries. A single network warning does not trigger a forced restart; enabled proxy failover uses repeated HTTPS failures and a healthy alternate.
- Test network checks HTTPS reachability and latency, not MQTT, Broadcast or end-to-end MCP.
- The Usage dashboard opens the official account page. Enter from Usage saves a dated percentage; Refresh saved reloads usage.json locally. Values older than 15 minutes are marked stale. No live quota API is implemented.
- The manager checks for another remote Agent and prevents a second Manager instance. Stop an external Agent manually only after its work finishes.
- Diagnostic logs contain state changes, transport warnings and HTTPS results, not raw Agent output. Keep settings.json, usage.json and logs private.
- This is a release candidate. Interactive Agent start, proxy/MQTT and long-running stability tests are pending.

See CHANGELOG.md for release details.

<div dir="rtl">

### نسخه آزمایشی 2.0.0-rc.13

- دکمه Stop همه پردازش‌های متعلق به Agent را متوقف می‌کند و فقط پس از تأیید صفر بودن آن‌ها اجازه Start مجدد می‌دهد. اجرای در حال آغاز و بازیابی خودکار Agent نیز لغو می‌شوند. سایر پردازش‌های Node.js و VPN مستقل تغییری نمی‌کنند.

- دو پروکسی مستقل Primary و Backup با امکان جابه‌جایی خودکار پس از سه شکست متوالی تست HTTPS؛ اتصال مستقیم خودکار انجام نمی‌شود.
- برای L2TP، در صفحه Proxy گزینه Use L2TP — Application Only را انتخاب کنید. با Create profile آدرس سرور و کلید IPsec را وارد کنید؛ سپس نام کاربری و رمز VPN را مستقیماً در همین صفحه وارد کنید و Connect را بزنید. پس از تایید وضعیت، Start را بزنید. پروفایل بومی VPNv2 فقط برای مسیر دقیق فایل اجرایی Manager و Node اختصاصی Agent فیلتر ForceTunnel دارد و مسیر پیش‌فرض کلی ویندوز SplitTunnel باقی می‌ماند. قبل از Disconnect، Agent را متوقف کنید. کلید IPsec در پروفایل ویندوز است؛ در صورت انتخاب Remember credentials اطلاعات ورود فقط در Windows Credential Manager ذخیره می‌شود، نه در settings.json. برای حذف اطلاعات ذخیره‌شده، تیک آن را بردارید و Save settings را بزنید. ممکن است اجرای Administrator لازم باشد. Chrome/WebView2 و Node عمومی شامل فیلتر نمی‌شوند. جابه‌جایی فایل اجرایی نیازمند پروفایل جدید است؛ ابتدا پروفایل قبلی را در وضعیت قطع حذف کنید. اتصال واقعی و بررسی بسته‌های شبکه نیازمند تست عملی است؛ کنترل دوره‌ای جایگزین Kill Switch در سطح بسته نیست.
- **Auto reconnect (3 s):** به‌صورت پیش‌فرض فعال است. یک‌بار با نام کاربری و رمز معتبر Connect را بزنید. پس از تشخیص قطع ارتباط، برنامه Agent تحت مدیریت را (اگر فعال بوده) متوقف می‌کند، ۳ ثانیه صبر می‌کند، سپس سیاست VPN را بررسی و برای اتصال تلاش می‌کند. در خطاهای موقت، پس از ۳ ثانیه دوباره تلاش می‌کند. Agent فقط پس از تأیید مسیر VPN مجدداً اجرا می‌شود. Disconnect، غیرفعال‌کردن گزینه، تغییر حالت اتصال، بستن برنامه، خطای احراز هویت یا سیاست ناامن، اتصال مجدد را متوقف می‌کند؛ Stop از اجرای مجدد Agent جلوگیری می‌کند. برقراری تونل توسط ویندوز ممکن است بیش از سه ثانیه طول بکشد.
- وضعیت Agent فقط از پیام واقعی کانال و رویداد فرمان تعیین می‌شود؛ متن ورودی و خروجی فرمان‌ها در Activity Log نمایش داده نمی‌شود. Connected سبز نشان‌دهنده آمادگی Agent یا مشاهده فعالیت واقعی ابزار است. تست HTTPS به‌تنهایی تأیید تحویل پاسخ MCP نیست.
- جمع‌وجور شدن رابط، آیکون اختصاصی DC و نمایش درصد اعتبار ذخیره‌شده.
- ۱۲۴ تست خودکار موفق، اما اتصال واقعی Agent و VPN هنوز نیازمند تست عملی است.

</div>

---

## 1. What problem does this project solve?

Desktop Commander allows an AI assistant such as ChatGPT to work with an authorized Windows computer through MCP. Desktop Commander Manager provides a simple Windows interface for starting and stopping that connection, viewing its state, using a proxy when required, and checking the connection without repeatedly typing terminal commands.

The manager does **not** replace Desktop Commander itself. It manages the Desktop Commander remote agent and launches it for you.

<div dir="rtl">

### این پروژه چه مشکلی را حل می‌کند؟

Desktop Commander این امکان را فراهم می‌کند که یک دستیار هوش مصنوعی مانند ChatGPT از طریق MCP و به‌صورت مجاز با یک سیستم Windows ارتباط برقرار کند. Desktop Commander Manager یک رابط گرافیکی ساده برای Start / Stop کردن این ارتباط، مشاهده وضعیت، استفاده از Proxy و بررسی اتصال فراهم می‌کند تا کاربر مجبور نباشد هر بار دستورات Terminal را دستی اجرا کند.

این برنامه جایگزین Desktop Commander نیست؛ بلکه Remote Agent مربوط به Desktop Commander را مدیریت و اجرا می‌کند.

</div>

---

## 2. Main features

- Start, Stop, and Restart the Desktop Commander remote agent from a Windows GUI.
- Live connection status: Connected / Connecting / Disconnected / Error.
- Display MCP User, Device ID, computer name, server information, session state, and uptime.
- Real-time color-coded activity log with Copy and Clear actions.
- Built-in HTTP/HTTPS proxy configuration without changing the Windows system proxy.
- Proxy connectivity test.
- Embedded multi-tab browser based on Microsoft WebView2.
- Direct / Proxy mode for the embedded browser.
- Local non-sensitive settings file. Proxy password is intentionally not saved.

<div dir="rtl">

### قابلیت‌های اصلی

- اجرای Start / Stop / Restart برای Remote Agent نرم‌افزار Desktop Commander از محیط گرافیکی Windows.
- نمایش زنده وضعیت Connected / Connecting / Disconnected / Error.
- نمایش MCP User، Device ID، نام سیستم، سرور، وضعیت Session و Uptime.
- Activity Log زنده و رنگ‌بندی‌شده با قابلیت Copy و Clear.
- تنظیم HTTP/HTTPS Proxy بدون تغییر Proxy سراسری Windows.
- تست اتصال Proxy.
- مرورگر داخلی چندتب بر پایه Microsoft WebView2.
- امکان Direct / Proxy برای مرورگر داخلی.
- ذخیره تنظیمات غیرحساس به‌صورت Local. رمز Proxy عمداً ذخیره نمی‌شود.

</div>

---

## 3. Requirements

Before installing Desktop Commander Manager, prepare the following:

1. Windows 10, Windows 11, or a compatible Windows Server desktop environment.
2. Node.js installed on Windows.
3. npm and npx available. They are normally installed automatically with Node.js.
4. Access to ChatGPT with the Desktop Commander plugin/connector available and connected to your account.
5. Internet access to the Desktop Commander remote MCP service.
6. Microsoft Edge WebView2 Runtime for the embedded browser.
7. Only for building from source: .NET 10 SDK and optionally Visual Studio.

<div dir="rtl">

### پیش‌نیازها

قبل از نصب Desktop Commander Manager موارد زیر را آماده کنید:

1. Windows 10، Windows 11 یا محیط Desktop سازگار روی Windows Server.
2. نصب Node.js روی Windows.
3. در دسترس بودن npm و npx. این دو معمولاً همراه Node.js نصب می‌شوند.
4. دسترسی به ChatGPT و متصل بودن Plugin/Connector مربوط به Desktop Commander در حساب شما.
5. دسترسی اینترنت به Remote MCP سرویس Desktop Commander.
6. Microsoft Edge WebView2 Runtime برای مرورگر داخلی.
7. فقط برای Build سورس: .NET 10 SDK و در صورت نیاز Visual Studio.

</div>

---

## 4. Step 1 — Install Node.js

Download and install the current Node.js LTS release for Windows from the official Node.js website. Use the normal installer and keep npm enabled during installation.

After installation, close and reopen PowerShell and verify Node.js:

```powershell
node --version
```

Then verify npm and npx. On Windows, using the `.cmd` form can avoid PowerShell script-execution-policy problems:

```powershell
npm.cmd --version
npx.cmd --version
```

A standard Node.js installation usually places these commands under:

```text
C:\Program Files\nodejs
```

<div dir="rtl">

### مرحله ۱ — نصب Node.js

ابتدا نسخه LTS فعلی Node.js را برای Windows از سایت رسمی Node.js دانلود و نصب کنید. هنگام نصب، گزینه npm را فعال نگه دارید.

پس از نصب، PowerShell را ببندید و دوباره باز کنید و دستور زیر را اجرا کنید:

</div>

```powershell
node --version
```

<div dir="rtl">

سپس npm و npx را بررسی کنید. در Windows بهتر است برای جلوگیری از خطاهای PowerShell Execution Policy از نسخه `.cmd` استفاده کنید:

</div>

```powershell
npm.cmd --version
npx.cmd --version
```

<div dir="rtl">

در نصب استاندارد Node.js معمولاً این فایل‌ها در مسیر زیر قرار می‌گیرند:

</div>

```text
C:\Program Files\nodejs
```

---

## 5. Step 2 — Install / prepare Desktop Commander from PowerShell

Node.js already includes npm. The next step is to make Desktop Commander available on the computer.

You can install the package globally with PowerShell:

```powershell
npm.cmd install -g @wonderwhy-er/desktop-commander
```

Alternatively, Desktop Commander Manager can run the latest package directly through `npx`, so a global installation is not strictly required.

To test the remote agent manually, run:

```powershell
npx.cmd --yes @wonderwhy-er/desktop-commander@latest remote
```

A successful connection normally progresses through messages similar to:

```text
Connecting to Local Desktop Commander MCP...
Connected to Desktop Commander MCP
Connecting to Remote MCP...
Connected to Remote MCP
Session restored
Device marked as online
Device ready
User: ...
Device ID: ...
Device Name: ...
```

Keep this PowerShell window open during this manual test. Use `Ctrl+C` when you want to stop the manually started agent.

<div dir="rtl">

### مرحله ۲ — نصب و آماده‌سازی Desktop Commander با PowerShell

npm همراه Node.js نصب می‌شود. در این مرحله باید Desktop Commander را روی سیستم آماده کنید.

برای نصب Global می‌توانید دستور زیر را در PowerShell اجرا کنید:

</div>

```powershell
npm.cmd install -g @wonderwhy-er/desktop-commander
```

<div dir="rtl">

البته Desktop Commander Manager می‌تواند آخرین نسخه Desktop Commander را مستقیماً با `npx` اجرا کند، بنابراین نصب Global اجباری نیست.

برای تست دستی Remote Agent دستور زیر را اجرا کنید:

</div>

```powershell
npx.cmd --yes @wonderwhy-er/desktop-commander@latest remote
```

<div dir="rtl">

در اتصال موفق معمولاً پیام‌هایی مشابه نمونه زیر مشاهده می‌کنید:

</div>

```text
Connecting to Local Desktop Commander MCP...
Connected to Desktop Commander MCP
Connecting to Remote MCP...
Connected to Remote MCP
Session restored
Device marked as online
Device ready
User: ...
Device ID: ...
Device Name: ...
```

<div dir="rtl">

در زمان تست دستی، پنجره PowerShell را باز نگه دارید. برای متوقف کردن Agent دستی از `Ctrl+C` استفاده کنید.

</div>

---

## 6. Step 3 — Connect Desktop Commander to ChatGPT

Desktop Commander must also be connected on the ChatGPT side.

In ChatGPT:

1. Open the Plugins / connected apps area from ChatGPT settings or the chat sidebar.
2. Find Desktop Commander.
3. Install/connect it and complete the authorization flow shown by ChatGPT/Desktop Commander.
4. Make sure the same Desktop Commander account/session that is used by the Windows remote agent is available to ChatGPT.
5. After the Windows agent reports `Device ready`, return to ChatGPT and test the device connection.

The exact labels in ChatGPT can change over time, but the important point is that both sides must be ready:

```text
ChatGPT + Desktop Commander plugin
                │
                ▼
Desktop Commander Remote MCP service
                │
                ▼
Desktop Commander agent on your Windows PC
```

<div dir="rtl">

### مرحله ۳ — اتصال Desktop Commander به ChatGPT

Desktop Commander باید در سمت ChatGPT نیز متصل باشد.

در ChatGPT:

1. از Settings یا Sidebar وارد بخش Plugins / Connected Apps شوید.
2. Desktop Commander را پیدا کنید.
3. آن را نصب/متصل کنید و مراحل Authorization را کامل کنید.
4. مطمئن شوید حساب یا Session مربوط به Desktop Commander که Agent ویندوز از آن استفاده می‌کند در ChatGPT نیز در دسترس است.
5. زمانی که Agent ویندوز پیام `Device ready` را نشان داد، به ChatGPT برگردید و اتصال Device را تست کنید.

ممکن است نام دقیق گزینه‌ها در نسخه‌های مختلف ChatGPT تغییر کند، اما ساختار اصلی ارتباط به شکل زیر است:

</div>

```text
ChatGPT + Desktop Commander plugin
                │
                ▼
Desktop Commander Remote MCP service
                │
                ▼
Desktop Commander agent on your Windows PC
```

---

## 7. Step 4 — Download Desktop Commander Manager

Do not look for the executable inside the normal GitHub `Code` files. The Windows executable is distributed through **GitHub Releases** because the self-contained application is larger than GitHub's normal repository file limit.

1. Open this repository.
2. Open **Releases**.
3. Download the latest `DesktopCommanderManager-win-x64.zip` package.
4. Extract the ZIP to a normal folder.
5. Run:

```text
DesktopCommanderManager.exe
```

If Windows SmartScreen displays a warning, verify that you downloaded the package from this repository's official Release before continuing.

<div dir="rtl">

### مرحله ۴ — دانلود Desktop Commander Manager

فایل اجرایی را در بخش عادی `Code` جست‌وجو نکنید. نسخه Windows به دلیل حجم فایل Self-contained از طریق **GitHub Releases** منتشر می‌شود.

1. وارد همین Repository شوید.
2. بخش **Releases** را باز کنید.
3. آخرین فایل `DesktopCommanderManager-win-x64.zip` را دانلود کنید.
4. فایل ZIP را Extract کنید.
5. فایل زیر را اجرا کنید:

</div>

```text
DesktopCommanderManager.exe
```

<div dir="rtl">

اگر Windows SmartScreen هشدار نمایش داد، قبل از ادامه مطمئن شوید فایل را از Release رسمی همین Repository دریافت کرده‌اید.

</div>

---

## 8. Step 5 — Configure Proxy only if required

If your network can connect directly to the Desktop Commander service, leave Proxy disabled.

If a proxy is required:

1. Open the **Proxy** page.
2. Enable **Use proxy for Agent**.
3. Select HTTP or HTTPS.
4. Enter Proxy Host and Port.
5. Enter Username and Password only if your proxy requires authentication.
6. Click **Test proxy**.
7. Optionally enable **Backup / automatic failover**, enter the second proxy and click **Test backup**.
8. Click **Save settings** and return to **Status**.

The proxy settings are applied to the Desktop Commander child process. The program does not change the global Windows proxy.

The proxy password is not saved to `settings.json`.

<div dir="rtl">

### مرحله ۵ — تنظیم Proxy فقط در صورت نیاز

اگر شبکه شما مستقیماً به سرویس Desktop Commander متصل می‌شود، Proxy را خاموش نگه دارید.

اگر Proxy لازم است:

1. وارد صفحه **Proxy** شوید.
2. گزینه **Use proxy for Agent** را فعال کنید.
3. HTTP یا HTTPS را انتخاب کنید.
4. Proxy Host و Port را وارد کنید.
5. در صورت نیاز Username و Password را وارد کنید.
6. دکمه **Test proxy** را بزنید.
7. در صورت نیاز گزینه **Backup / automatic failover** را فعال کنید و پروکسی پشتیبان را جداگانه تست کنید.
8. گزینه **Save settings** را بزنید و به **Status** برگردید.

Proxy فقط برای Child Process مربوط به Desktop Commander اعمال می‌شود و Proxy عمومی Windows را تغییر نمی‌دهد.

رمز Proxy در فایل `settings.json` ذخیره نمی‌شود.

</div>

---

## 9. Step 6 — Start the connection from Desktop Commander Manager

Open **Status** and click **Start**.

The manager launches Desktop Commander using:

```powershell
npx.cmd --yes @wonderwhy-er/desktop-commander@0.3.5 remote
```

The application captures the command output and shows it in **Activity log**.

Wait until the status changes to:

```text
Connected
```

Then verify that the application shows values for items such as:

```text
MCP User
Device ID
Device Name / Computer
MCP Server
Uptime
```

Use **Stop** to stop the agent and **Restart** to create a fresh connection.

<div dir="rtl">

### مرحله ۶ — شروع اتصال از داخل Desktop Commander Manager

وارد صفحه **Status** شوید و دکمه **Start** را بزنید.

برنامه دستور زیر را اجرا می‌کند:

</div>

```powershell
npx.cmd --yes @wonderwhy-er/desktop-commander@0.3.5 remote
```

<div dir="rtl">

خروجی این دستور در بخش **Activity log** نمایش داده می‌شود.

صبر کنید تا وضعیت به شکل زیر تغییر کند:

</div>

```text
Connected
```

<div dir="rtl">

سپس بررسی کنید اطلاعاتی مانند موارد زیر نمایش داده شوند:

</div>

```text
MCP User
Device ID
Device Name / Computer
MCP Server
Uptime
```

<div dir="rtl">

برای قطع ارتباط **Stop** و برای ایجاد اتصال مجدد **Restart** را بزنید.

</div>

---

## 10. Step 7 — Test the connection from ChatGPT

After the Manager shows **Connected**, open ChatGPT and use Desktop Commander in the conversation.

A safe first test is a read-only connectivity request, for example:

```text
Check my Desktop Commander connection and ping the connected Windows device.
```

or:

```text
Show me the connected Desktop Commander device name and connection status.
```

If ChatGPT can see the device and receives a successful response, the complete path is working:

```text
ChatGPT → Desktop Commander → Remote MCP → Your Windows computer
```

Start with read-only operations before allowing changes to files or running commands.

<div dir="rtl">

### مرحله ۷ — تست ارتباط از داخل ChatGPT

بعد از اینکه Desktop Commander Manager وضعیت **Connected** را نشان داد، وارد ChatGPT شوید و Desktop Commander را در همان Conversation استفاده کنید.

برای اولین تست بهتر است یک درخواست فقط‌خواندنی بدهید، برای مثال:

</div>

```text
Check my Desktop Commander connection and ping the connected Windows device.
```

<div dir="rtl">

یا:

</div>

```text
Show me the connected Desktop Commander device name and connection status.
```

<div dir="rtl">

اگر ChatGPT دستگاه را مشاهده کرد و پاسخ موفق دریافت شد، مسیر کامل زیر برقرار است:

</div>

```text
ChatGPT → Desktop Commander → Remote MCP → Your Windows computer
```

<div dir="rtl">

پیشنهاد می‌شود ابتدا با عملیات فقط‌خواندنی شروع کنید و بعد از اطمینان از اتصال، اجازه تغییر فایل یا اجرای دستورات را بدهید.

</div>

---

## 11. Embedded browser

The **Chrome/Browser** section is an embedded Microsoft WebView2 browser. It supports multiple tabs and can use either a direct connection or the proxy configured in Desktop Commander Manager.

This browser is separate from the Desktop Commander MCP connection. It is provided as a convenience for working with web pages while using the manager.

<div dir="rtl">

### مرورگر داخلی

بخش **Chrome/Browser** یک مرورگر داخلی مبتنی بر Microsoft WebView2 است. مرورگر چند Tab دارد و می‌تواند به‌صورت Direct یا با Proxy تنظیم‌شده در برنامه کار کند.

این Browser از اتصال MCP مربوط به Desktop Commander جدا است و صرفاً برای راحتی کاربر در کنار برنامه قرار داده شده است.

</div>

---

## 12. Important PowerShell note: npm.ps1 execution-policy error

On some Windows systems, entering `npm` or `npx` directly in PowerShell can result in an error similar to:

```text
npm.ps1 cannot be loaded because running scripts is disabled on this system
```

You do **not** have to weaken the PowerShell execution policy just for this project. Use the Windows command wrappers instead:

```powershell
npm.cmd --version
npm.cmd install -g @wonderwhy-er/desktop-commander
npx.cmd --yes @wonderwhy-er/desktop-commander@latest remote
```

Desktop Commander Manager also uses `npx.cmd` for this reason.

<div dir="rtl">

### نکته مهم PowerShell: خطای npm.ps1

در بعضی سیستم‌های Windows اگر در PowerShell مستقیماً `npm` یا `npx` را اجرا کنید ممکن است خطایی شبیه زیر دریافت کنید:

</div>

```text
npm.ps1 cannot be loaded because running scripts is disabled on this system
```

<div dir="rtl">

برای این پروژه نیازی نیست صرفاً به‌خاطر npm سطح امنیت Execution Policy را کاهش دهید. از فایل‌های `.cmd` استفاده کنید:

</div>

```powershell
npm.cmd --version
npm.cmd install -g @wonderwhy-er/desktop-commander
npx.cmd --yes @wonderwhy-er/desktop-commander@latest remote
```

<div dir="rtl">

Desktop Commander Manager نیز به همین دلیل از `npx.cmd` استفاده می‌کند.

</div>

---

## 13. Troubleshooting

### Node.js / npx not found

Check:

```powershell
where.exe node
where.exe npm.cmd
where.exe npx.cmd
```

The manager currently expects the standard Node.js installation path:

```text
C:\Program Files\nodejs\npx.cmd
```

<div dir="rtl">

### Node.js یا npx پیدا نمی‌شود

دستورات زیر را بررسی کنید:

</div>

```powershell
where.exe node
where.exe npm.cmd
where.exe npx.cmd
```

<div dir="rtl">

در نسخه فعلی برنامه، مسیر استاندارد زیر برای `npx.cmd` استفاده می‌شود:

</div>

```text
C:\Program Files\nodejs\npx.cmd
```

### Agent starts but ChatGPT cannot see the computer

Check all of the following:

- Desktop Commander is connected/authorized in ChatGPT.
- The Windows agent reaches `Device ready`.
- The MCP User/account is the expected one.
- There is not an old duplicate remote agent running in another PowerShell window.
- Your network or proxy can reach the Desktop Commander remote service.

<div dir="rtl">

### Agent اجرا می‌شود اما ChatGPT سیستم را نمی‌بیند

موارد زیر را بررسی کنید:

- Desktop Commander در ChatGPT متصل و Authorized باشد.
- Agent در Windows به پیام `Device ready` برسد.
- MCP User همان حساب مورد انتظار باشد.
- یک Agent قدیمی و تکراری در پنجره PowerShell دیگری فعال نباشد.
- شبکه یا Proxy به Remote Service مربوط به Desktop Commander دسترسی داشته باشد.

</div>

### Browser does not start

Install or repair Microsoft Edge WebView2 Runtime and restart Desktop Commander Manager.

<div dir="rtl">

### مرورگر داخلی اجرا نمی‌شود

Microsoft Edge WebView2 Runtime را نصب یا Repair کنید و برنامه را دوباره اجرا کنید.

</div>

### Proxy fails

Verify protocol, host, port, username/password, firewall policy, and whether the proxy permits HTTPS traffic to the Desktop Commander service. Use **Test proxy** before starting the agent.

<div dir="rtl">

### Proxy متصل نمی‌شود

Protocol، Host، Port، Username/Password، Firewall و مجاز بودن HTTPS روی Proxy را بررسی کنید. قبل از Start کردن Agent از گزینه **Test proxy** استفاده کنید.

</div>

---

## 14. Security and access control

Desktop Commander runs with the permissions of the Windows account that launches it. Desktop Commander Manager is a connection manager; it is **not a security sandbox**.

For safer use:

- Configure Desktop Commander's access restrictions, including allowed directories, according to your environment.
- Do not give broader filesystem access than required.
- Start with read-only tests.
- Review commands before allowing destructive or administrative actions.
- For stronger isolation, consider a dedicated Windows user or virtual machine.
- Stop the agent when remote access is not required.
- Do not publish `settings.json`, credentials, proxy passwords, MCP identity data, or Device IDs.

<div dir="rtl">

### امنیت و کنترل دسترسی

Desktop Commander با سطح دسترسی همان Windows User که آن را اجرا کرده کار می‌کند. Desktop Commander Manager فقط مدیریت‌کننده ارتباط است و **Sandbox امنیتی محسوب نمی‌شود**.

برای استفاده امن‌تر:

- محدودیت‌های Desktop Commander از جمله Allowed Directories را متناسب با محیط خود تنظیم کنید.
- بیشتر از نیاز به فایل‌های سیستم دسترسی ندهید.
- ابتدا تست‌های فقط‌خواندنی انجام دهید.
- قبل از عملیات مخرب یا Administrative دستورات را بررسی کنید.
- برای Isolation قوی‌تر می‌توانید از Windows User اختصاصی یا Virtual Machine استفاده کنید.
- زمانی که Remote Access لازم نیست Agent را Stop کنید.
- فایل `settings.json`، Credential، Proxy Password، MCP Identity یا Device ID را عمومی نکنید.

</div>

---

## 15. Building from source

To build the project from source, install the .NET 10 SDK.

From the repository root run:

```powershell
scripts\build-release.cmd
```

or, if your PowerShell execution policy allows local scripts:

```powershell
.\scripts\build-release.ps1
```

For development you can run the project from the `src` directory with the .NET CLI or Visual Studio.

<div dir="rtl">

### Build از سورس

برای Build سورس، .NET 10 SDK را نصب کنید.

از ریشه Repository دستور زیر را اجرا کنید:

</div>

```powershell
scripts\build-release.cmd
```

<div dir="rtl">

یا اگر PowerShell Execution Policy اجازه اجرای Script را می‌دهد:

</div>

```powershell
.\scripts\build-release.ps1
```

<div dir="rtl">

برای Development می‌توانید پروژه داخل پوشه `src` را با .NET CLI یا Visual Studio اجرا کنید.

</div>

---

## 16. Repository layout

```text
src/                  C# WinForms source code
release/              Release documentation / placeholder
scripts/              Build and run helper scripts
docs/en/               English documentation
docs/fa/               Persian documentation
examples/              Sanitized configuration examples
.github/workflows/     GitHub Actions build workflow
```

Prebuilt Windows packages are distributed from the GitHub **Releases** page rather than committed to the repository.

<div dir="rtl">

### ساختار Repository

</div>

```text
src/                  سورس C# WinForms
release/              توضیحات Release / Placeholder
scripts/              اسکریپت‌های Build و اجرا
docs/en/               مستندات انگلیسی
docs/fa/               مستندات فارسی
examples/              نمونه تنظیمات پاک‌سازی‌شده
.github/workflows/     GitHub Actions برای بررسی Build
```

<div dir="rtl">

نسخه اجرایی Windows از قسمت **Releases** منتشر می‌شود و داخل Git Repository قرار نمی‌گیرد.

</div>

---

## 17. How the connection works

```text
User
 │
 ▼
ChatGPT
 │
 ▼
Desktop Commander plugin / connector
 │
 ▼
Remote MCP service
 │
 ▼
Desktop Commander remote agent
 │
 ▼
Authorized Windows computer
```

Desktop Commander Manager controls the Windows-side remote agent and provides status, logs, proxy configuration, and browser tools around that connection.

<div dir="rtl">

### ارتباط چگونه کار می‌کند؟

</div>

```text
User
 │
 ▼
ChatGPT
 │
 ▼
Desktop Commander plugin / connector
 │
 ▼
Remote MCP service
 │
 ▼
Desktop Commander remote agent
 │
 ▼
Authorized Windows computer
```

<div dir="rtl">

Desktop Commander Manager وظیفه مدیریت Remote Agent در سمت Windows را دارد و وضعیت، Log، تنظیم Proxy و ابزار Browser را در اطراف همین ارتباط فراهم می‌کند.

</div>

---

## 18. Privacy

The public GitHub package should not contain saved MCP identity, Device ID, private proxy IP, proxy password, or development-machine-specific credentials.

Desktop Commander Manager intentionally does not persist the proxy password.

<div dir="rtl">

### حریم خصوصی

بسته عمومی GitHub نباید شامل MCP Identity ذخیره‌شده، Device ID، IP خصوصی Proxy، Proxy Password یا Credential مربوط به سیستم توسعه باشد.

Desktop Commander Manager عمداً Proxy Password را ذخیره نمی‌کند.

</div>

---

## 19. Third-party components

This project uses or launches third-party software including:

- `@wonderwhy-er/desktop-commander`
- Microsoft WebView2
- Node.js / npm / npx

See `NOTICE.md` for additional information.

<div dir="rtl">

### اجزای جانبی

این پروژه از اجزای جانبی زیر استفاده یا آن‌ها را اجرا می‌کند:

- `@wonderwhy-er/desktop-commander`
- Microsoft WebView2
- Node.js / npm / npx

برای اطلاعات بیشتر فایل `NOTICE.md` را ببینید.

</div>

---

## 20. Author

**Amir Ghadimi**

GitHub repository:
https://github.com/amirarsalan251/Desktop-Commander-Manager

<div dir="rtl">

### توسعه‌دهنده

**Amir Ghadimi**

مخزن GitHub:
https://github.com/amirarsalan251/Desktop-Commander-Manager

</div>
## Usage synchronization
- **Usage:** open Usage dashboard once, sign in with the same Desktop Commander account and keep Auto refresh (60 s) enabled. The Manager reads only the rendered Tool calls card, displays used / limit, remaining percentage and reset date, and saves a local snapshot. Refresh usage reloads the official page; Manual entry remains available. If the session expires, sign in again; a previous-month snapshot is not current. No agent token/cookie is copied.
- **مصرف:** یک‌بار Usage dashboard را باز کنید، با همان حساب Desktop Commander وارد شوید و Auto refresh (60 s) را فعال نگه دارید. برنامه فقط کارت Tool calls نمایش‌داده‌شده در داشبورد را می‌خواند و تعداد مصرف، سقف، درصد باقی‌مانده و تاریخ بازنشانی را ذخیره و نمایش می‌دهد. Refresh usage صفحه رسمی را تازه می‌کند؛ Manual entry هم موجود است. در صورت پایان نشست دوباره وارد شوید؛ داده ماه قبل جاری محسوب نمی‌شود. هیچ توکن یا کوکی Agent کپی نمی‌شود.
