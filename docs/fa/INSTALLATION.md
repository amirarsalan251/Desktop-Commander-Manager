# نصب و راه‌اندازی

## پیش‌نیازها
- Windows 10، Windows 11 یا محیط Desktop سازگار روی Windows Server.
- پردازنده x64 برای نسخه آماده قرارگرفته در Release.
- نصب Node.js در مسیر استاندارد `C:\Program Files\nodejs`.
- دسترسی شبکه به سرویس Remote MCP مربوط به Desktop Commander.
- Microsoft Edge WebView2 Runtime برای مرورگر داخلی.
- فقط برای Build سورس: .NET 10 SDK و در صورت تمایل Visual Studio 2022 یا جدیدتر.

## اجرای نسخه آماده
1. وارد `release\win-x64` شوید.
2. `DesktopCommanderManager.exe` را اجرا کنید.
3. اگر Windows هشدار امنیتی نشان داد، ابتدا منبع فایل و اطلاعات آن را بررسی کنید.
4. در صورت نیاز Proxy را تنظیم کنید.
5. در صفحه Status دکمه **Start** را بزنید.

برنامه Desktop Commander را با دستور زیر اجرا می‌کند:
`npx --yes @wonderwhy-er/desktop-commander@latest remote`

## Build از سورس
از ریشه Repository اجرا کنید:

```powershell
.\scripts\build-release.ps1
```

خروجی Self-contained در `release\win-x64` ساخته می‌شود.

برای اجرای مستقیم سورس:

```powershell
.\scripts\run-source.ps1
```

## WebView2
پکیج SDK مربوط به WebView2 در پروژه وجود دارد، ولی WebView2 Runtime باید روی Windows مقصد نصب باشد. روی بسیاری از نسخه‌های جدید Windows از قبل وجود دارد.

## تنظیمات
برنامه در زمان اجرا فایل `settings.json` را کنار فایل exe ایجاد می‌کند. وضعیت فعال بودن Proxy، نوع، Host، Port و Username ذخیره می‌شوند. رمز Proxy ذخیره نمی‌شود.
