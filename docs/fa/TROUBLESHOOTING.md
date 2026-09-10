# رفع اشکال

## پیام npx not found
Node.js را نصب کنید و بررسی کنید فایل زیر وجود دارد:
`C:\Program Files\nodejs\npx.cmd`

سپس اجرا کنید:
```powershell
& 'C:\Program Files\nodejs\npx.cmd' --version
```

## Agent روی Connecting باقی می‌ماند
Activity Log را بررسی کنید. دسترسی DNS/Network به `mcp.desktopcommander.app` را کنترل کنید، تنظیمات Proxy را بررسی کنید و از صفحه Proxy تست اتصال بگیرید.

## MCP User یا Device ID مقدار `-` دارد
این دو مقدار فقط بعد از دریافت خطوط `User:` و `Device ID:` از Log واقعی Agent پر می‌شوند. منتظر پیام Device ready/online بمانید.

## مرورگر داخلی سفید است یا اجرا نمی‌شود
Microsoft Edge WebView2 Runtime را نصب یا Repair کنید و سپس Network/Proxy را بررسی کنید.

## Agent با Proxy وصل می‌شود ولی Browser نه
Proxy Agent و Proxy مرورگر دو Runtime جدا هستند. Toggle مربوط به Proxy در صفحه Chrome باید روشن باشد. با تغییر Toggle، Tab فعال دوباره ساخته می‌شود.

## Process اجراست ولی پنجره دیده نمی‌شود
از سورس Build/Run کنید و خطای Startup را بررسی کنید. در اجرای سالم، Main Window Handle باید غیرصفر باشد و عنوان پنجره `Desktop Commander Manager` باشد.

## پاک‌کردن داده مرورگر داخلی
بعد از بستن برنامه، برای Reset کامل Profileهای مرورگر می‌توانید در صورت نیاز `%LOCALAPPDATA%\DesktopCommanderManager\BrowserData` را حذف کنید.
