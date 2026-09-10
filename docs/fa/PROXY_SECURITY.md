# Proxy و امنیت

## Proxy مربوط به Agent
تنظیمات Proxy فقط از طریق Environment Variable به Process مربوط به Desktop Commander داده می‌شود و Proxy سراسری Windows تغییر نمی‌کند.

در UI فعلی Protocolهای HTTP و HTTPS قابل انتخاب هستند. احراز هویت Proxy با Username/Password پشتیبانی می‌شود. Password فقط در حافظه برنامه باقی می‌ماند و در `settings.json` نوشته نمی‌شود.

## Proxy مرورگر
مرورگر WebView2 می‌تواند Direct یا از طریق Proxy تنظیم‌شده کار کند. در حالت Proxy، محیط WebView2 با آرگومان `--proxy-server=` ساخته می‌شود. Profileهای Direct و Proxy در فولدرهای محلی جدا ذخیره می‌شوند.

## مرز امنیتی مهم
Desktop Commander می‌تواند قابلیت‌های قدرتمندی برای دسترسی به فایل و اجرای دستور فراهم کند. این برنامه Sandbox نیست و Desktop Commander با سطح دسترسی کاربر فعلی Windows اجرا می‌شود.

توصیه‌های استقرار:
- `allowedDirectories` و لیست دستورات مسدود Desktop Commander را متناسب با نیاز محدود کنید.
- اگر جداسازی قوی لازم است از Windows User جدا یا VM استفاده کنید.
- زمانی که Remote Access لازم نیست Agent را Stop نگه دارید.
- فایل `settings.json` حاوی Host یا Username داخلی را وارد Git نکنید.
- Token، Credential، Device ID و Log خصوصی را در Repository قرار ندهید.

## پاک‌سازی بسته GitHub
در این بسته اطلاعات MCP User، Device ID، رمز Proxy و آدرس Proxy خصوصی سیستم توسعه قرار نگرفته است. فایل `examples/settings.example.json` فقط مقدارهای عمومی دارد.
