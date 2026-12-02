namespace Tabby.Dock;

public static class WindowsSettings
{
	public sealed record Page(string Name, string Uri, string[] Words);

	public static readonly Page[] Pages = new Page[46]
	{
		new Page("Display", "ms-settings:display", new string[10] { "screen", "resolution", "brightness", "scale", "monitor", "תצוגה", "מסך", "רזולוציה", "בהירות", "קנה מידה" }),
		new Page("Night light", "ms-settings:nightlight", new string[4] { "blue light", "warm", "אור לילה", "אור כחול" }),
		new Page("Multiple displays", "ms-settings:display-advanced", new string[6] { "second screen", "refresh rate", "hz", "מסכים", "מסך שני", "קצב רענון" }),
		new Page("Sound", "ms-settings:sound", new string[11]
		{
			"audio", "volume", "speakers", "microphone", "mic", "צליל", "שמע", "סאונד", "עוצמה", "רמקולים",
			"מיקרופון"
		}),
		new Page("Volume mixer", "ms-settings:apps-volume", new string[3] { "app volume", "מערבל", "עוצמת שמע" }),
		new Page("Notifications", "ms-settings:notifications", new string[6] { "alerts", "do not disturb", "focus", "התראות", "הודעות", "נא לא להפריע" }),
		new Page("Power & battery", "ms-settings:powersleep", new string[8] { "battery", "sleep", "power mode", "screen off", "סוללה", "חשמל", "שינה", "צריכת חשמל" }),
		new Page("Storage", "ms-settings:storagesense", new string[8] { "disk", "space", "cleanup", "storage sense", "אחסון", "דיסק", "מקום", "ניקוי" }),
		new Page("Clipboard", "ms-settings:clipboard", new string[6] { "copy", "paste", "history", "לוח", "העתקה", "הדבקה" }),
		new Page("About this PC", "ms-settings:about", new string[8] { "pc name", "specs", "system info", "rename", "אודות", "מפרט", "שם המחשב", "מידע" }),
		new Page("Wi-Fi", "ms-settings:network-wifi", new string[9] { "wifi", "wireless", "internet", "network", "אינטרנט", "רשת", "אלחוטי", "וויפי", "ויי פיי" }),
		new Page("Network & internet", "ms-settings:network-status", new string[6] { "ethernet", "connection", "ip", "רשת", "אינטרנט", "חיבור" }),
		new Page("VPN", "ms-settings:network-vpn", new string[2] { "vpn", "וי פי אן" }),
		new Page("Mobile hotspot", "ms-settings:network-mobilehotspot", new string[4] { "hotspot", "share internet", "נקודה חמה", "שיתוף אינטרנט" }),
		new Page("Airplane mode", "ms-settings:network-airplanemode", new string[3] { "flight", "מצב טיסה", "טיסה" }),
		new Page("Bluetooth & devices", "ms-settings:bluetooth", new string[8] { "bluetooth", "pair", "headphones", "בלוטות", "בלוטוס", "אוזניות", "התקנים", "התאמה" }),
		new Page("Printers & scanners", "ms-settings:printers", new string[7] { "printer", "scanner", "print", "מדפסות", "מדפסת", "סורק", "הדפסה" }),
		new Page("Mouse", "ms-settings:mousetouchpad", new string[6] { "pointer", "scroll", "cursor speed", "עכבר", "גלילה", "סמן" }),
		new Page("Touchpad", "ms-settings:devices-touchpad", new string[4] { "trackpad", "gestures", "משטח מגע", "מחוות" }),
		new Page("Phone Link", "ms-settings:mobile-devices", new string[4] { "phone", "mobile", "טלפון", "נייד" }),
		new Page("Personalization", "ms-settings:personalization", new string[4] { "customize", "look", "התאמה אישית", "עיצוב" }),
		new Page("Background", "ms-settings:personalization-background", new string[5] { "wallpaper", "desktop picture", "רקע", "טפט", "תמונת רקע" }),
		new Page("Colors", "ms-settings:colors", new string[8] { "dark mode", "light mode", "accent", "theme color", "צבעים", "מצב כהה", "מצב בהיר", "צבע הדגשה" }),
		new Page("Themes", "ms-settings:themes", new string[3] { "theme", "ערכות נושא", "ערכת נושא" }),
		new Page("Lock screen", "ms-settings:lockscreen", new string[3] { "lock", "מסך נעילה", "נעילה" }),
		new Page("Start", "ms-settings:personalization-start", new string[3] { "start menu", "התחל", "תפריט התחל" }),
		new Page("Taskbar", "ms-settings:taskbar", new string[3] { "tray", "שורת המשימות", "מגש" }),
		new Page("Fonts", "ms-settings:fonts", new string[4] { "font", "גופנים", "גופן", "פונטים" }),
		new Page("Installed apps", "ms-settings:appsfeatures", new string[9] { "uninstall", "remove", "programs", "apps", "אפליקציות", "יישומים", "תוכניות", "הסרה", "הסרת התקנה" }),
		new Page("Default apps", "ms-settings:defaultapps", new string[5] { "default browser", "open with", "ברירת מחדל", "יישומי ברירת מחדל", "דפדפן ברירת מחדל" }),
		new Page("Startup apps", "ms-settings:startupapps", new string[5] { "startup", "boot", "הפעלה", "אתחול", "יישומי הפעלה" }),
		new Page("Accounts", "ms-settings:yourinfo", new string[6] { "account", "profile", "microsoft account", "חשבונות", "חשבון", "פרופיל" }),
		new Page("Sign-in options", "ms-settings:signinoptions", new string[9] { "password", "pin", "windows hello", "fingerprint", "face", "סיסמה", "קוד", "טביעת אצבע", "אפשרויות כניסה" }),
		new Page("Date & time", "ms-settings:dateandtime", new string[7] { "clock", "time zone", "date", "תאריך", "שעה", "אזור זמן", "שעון" }),
		new Page("Language & region", "ms-settings:regionlanguage", new string[8] { "language", "region", "hebrew", "english", "שפה", "אזור", "עברית", "אנגלית" }),
		new Page("Keyboard", "ms-settings:keyboard", new string[6] { "input", "layout", "typing", "מקלדת", "הקלדה", "פריסת מקלדת" }),
		new Page("Gaming", "ms-settings:gaming-gamemode", new string[4] { "game mode", "game bar", "משחקים", "מצב משחק" }),
		new Page("Accessibility", "ms-settings:easeofaccess", new string[7] { "text size", "magnifier", "narrator", "נגישות", "גודל טקסט", "זכוכית מגדלת", "קריין" }),
		new Page("Text size", "ms-settings:easeofaccess-display", new string[4] { "bigger text", "font size", "גודל טקסט", "טקסט גדול" }),
		new Page("Privacy & security", "ms-settings:privacy", new string[8] { "permissions", "camera", "location", "פרטיות", "אבטחה", "הרשאות", "מצלמה", "מיקום" }),
		new Page("Windows Security", "ms-settings:windowsdefender", new string[8] { "antivirus", "defender", "virus", "firewall", "אנטי וירוס", "וירוסים", "חומת אש", "אבטחת" }),
		new Page("Windows Update", "ms-settings:windowsupdate", new string[6] { "update", "updates", "upgrade", "עדכונים", "עדכון", "עדכוני" }),
		new Page("Recovery", "ms-settings:recovery", new string[6] { "reset", "restore", "advanced startup", "שחזור", "איפוס", "אתחול מתקדם" }),
		new Page("Activation", "ms-settings:activation", new string[5] { "product key", "license", "הפעלת", "מפתח מוצר", "רישיון" }),
		new Page("Optional features", "ms-settings:optionalfeatures", new string[3] { "features", "תכונות", "תכונות אופציונליות" }),
		new Page("Windows Settings", "ms-settings:", new string[5] { "settings", "control panel", "options", "הגדרות", "לוח הבקרה" })
	};
}
