# راهنمای کاربر

## صفحه Status
دکمه **Start**، Remote MCP Agent مربوط به Desktop Commander را اجرا می‌کند. **Stop** پردازش Agent و فرزندان آن را متوقف می‌کند. **Restart** ابتدا Stop و سپس بعد از مکث کوتاه Start را انجام می‌دهد. **Clear log** لاگ نمایشی را پاک می‌کند.

کارت وضعیت شامل Connection State، Computer Name، Windows User، MCP User، MCP Server، Device ID و Uptime است. مقدارهایی مثل MCP User و Device ID پس از آماده‌شدن Remote Session از خروجی واقعی Desktop Commander استخراج می‌شوند.

## Activity Log
خروجی استاندارد و خطای Agent با UTF-8 خوانده می‌شود. کدهای ANSI پاک می‌شوند و خطوط با سطح INFO، SUCCESS، WARN یا ERROR نمایش داده می‌شوند. با **Copy** می‌توان کل لاگ نمایشی را کپی کرد.

## صفحه Proxy
گزینه **Use proxy for Desktop Commander** را فعال کنید و Protocol، Host، Port و در صورت نیاز Username/Password را وارد کنید. دکمه **Test proxy** اتصال به Endpoint اطلاعات MCP را از مسیر Proxy بررسی می‌کند.

Proxy سراسری Windows توسط این برنامه تغییر نمی‌کند.

## صفحه Chrome
مرورگر داخلی بر پایه Microsoft WebView2 است. با دکمه `+` تب جدید بسازید. هر Tab یک WebView2 مستقل دارد. Address Bar هم URL و هم عبارت جستجو را می‌پذیرد. درخواست‌های Popup/New Window در یک Tab داخلی جدید باز می‌شوند.

کلید Proxy مرورگر تعیین می‌کند Tab فعال با تنظیم Proxy فعلی یا به صورت Direct اجرا شود. تغییر حالت Proxy باعث بازسازی WebView2 همان Tab با حفظ URL فعلی می‌شود.

## بستن برنامه
هنگام بستن برنامه، تنظیمات غیرحساس ذخیره می‌شوند و Agentای که توسط همین برنامه اجرا شده متوقف می‌شود.
