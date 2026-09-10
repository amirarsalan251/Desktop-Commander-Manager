# معماری برنامه

## فناوری‌ها
- C# / Windows Forms
- .NET 10 برای Windows
- Microsoft.Web.WebView2
- Node.js / npx برای اجرای Desktop Commander

## فایل‌های اصلی
`Program.cs` محیط WinForms را مقداردهی کرده و `MainForm` را اجرا می‌کند.

`MainForm.cs` شامل UI و منطق اصلی است: Navigation، مدیریت Process مربوط به Agent، پردازش Log، تنظیم و تست Proxy، تنظیمات محلی و مرورگر چندتب WebView2.

## چرخه Agent
متد `StartAgentAsync` یک `ProcessStartInfo` برای `cmd.exe` ایجاد می‌کند، `npx.cmd` را اجرا می‌کند، stdout/stderr را می‌خواند و در صورت فعال بودن Proxy متغیرهای محیطی لازم را به Process می‌دهد. `HandleLine` خروجی را تحلیل کرده و وضعیت اتصال و اطلاعات هویتی Device را روی UI به‌روزرسانی می‌کند. `StopAgent` کل Process Tree ایجادشده توسط برنامه را متوقف می‌کند.

## مدل Proxy
در حالت Proxy، Process مربوط به Agent متغیرهای `HTTP_PROXY`، `HTTPS_PROXY`، `NO_PROXY`، `NODE_USE_ENV_PROXY` و `NODE_USE_SYSTEM_CA` را دریافت می‌کند. در حالت خاموش، اتصال Agent به صورت Direct تنظیم می‌شود.

## مدل Browser
هر Tab با یک شیء `BrowserTab` نگهداری می‌شود که Header، Panel صفحه، WebView2، URL، Title و وضعیت Proxy را شامل می‌شود. داده‌های مرورگر در `%LOCALAPPDATA%\DesktopCommanderManager\BrowserData\Direct` یا `Proxy` ذخیره می‌شوند.

## مدل Settings
تنظیمات عمومی در `settings.json` و با Record داخلی `Settings` ذخیره می‌شوند. Password در این مدل وجود ندارد و ذخیره نمی‌شود.

## محدوده مسئولیت
این Manager فقط Processهایی را مدیریت می‌کند که خودش اجرا کرده است. مجوزها، محدودیت فایل‌ها، محدودیت دستورات Terminal و امنیت Remote MCP همچنان توسط Desktop Commander و Windows تعیین می‌شوند.
