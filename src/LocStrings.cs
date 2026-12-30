// Pil Göstergesi - texts. One method per language; the tests check that every language has every key.
using System;
using System.Collections.Generic;

namespace PilGostergesi
{
    internal static partial class Loc
    {
        private static Dictionary<string, string> cacheEn, cacheTr;

        private static Dictionary<string, string> Strings(string code)
        {
            if (code == "tr") return cacheTr ?? (cacheTr = Turkish());
            return cacheEn ?? (cacheEn = English());
        }

        private static Dictionary<string, string> English()
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            d["app_name"] = "Pil Göstergesi";
            d["already_running"] = "Pil Göstergesi is already running (see the tray). If it is an older version, quit it there first.";
            d["devices"] = "Devices";
            d["settings"] = "Settings";
            d["add_device"] = "Add device";
            d["refresh_now"] = "Refresh now";
            d["open_dashboard"] = "Open dashboard";
            d["quit"] = "Quit";
            d["battery_status"] = "Battery status";
            d["scanning"] = "Scanning…";
            d["none_found"] = "No device with a battery level was found. Turn a device on, or use “Add device” for one that is not supported yet.";
            d["none_short"] = "No device found";
            d["updated"] = "Updated {0}";
            d["never"] = "never";
            d["just_now"] = "just now";
            d["ago_s"] = "{0} s ago";
            d["ago_m"] = "{0} min ago";
            d["ago_h"] = "{0} h ago";
            d["ago_d"] = "{0} d ago";
            d["unit_s"] = "s";
            d["dur_d"] = "{0}d";
            d["dur_h"] = "{0}h";
            d["dur_m"] = "{0}m";
            d["unit_m"] = "m";

            d["kind_headphones"] = "Headset";
            d["kind_mouse"] = "Mouse";
            d["kind_keyboard"] = "Keyboard";
            d["kind_gamepad"] = "Controller";
            d["kind_other"] = "Device";

            d["section_offline"] = "Not connected";
            d["section_hidden"] = "Hidden";
            d["status_ok"] = "Connected";
            d["status_charging"] = "Charging";
            d["status_full"] = "Fully charged";
            d["status_stale"] = "Last value";
            d["status_approx"] = "Approximate level";
            d["status_offline"] = "Not connected · seen {0}";
            d["status_heard"] = "Reported {0}";
            d["note_asleep"] = "Asleep or off";
            d["note_off"] = "Headset is off";
            d["note_waiting"] = "Waiting for a report: turn it off and on";
            d["note_nolevel"] = "No battery level";

            d["time_left"] = "About {0} left";
            d["connected_count"] = "{0} connected";
            d["charging_count"] = "{0} charging";
            d["low_count"] = "{0} low";
            d["hero_lowest"] = "Lowest battery";
            d["history"] = "Battery history";
            d["stat_left"] = "Time left";
            d["stat_rate"] = "Usage";
            d["stat_charged"] = "Last charged";
            d["stat_read"] = "Last reading";
            d["per_hour"] = "{0}% per hour";
            d["now"] = "now";
            d["estimate_later"] = "The estimate appears after some use";
            d["range_day"] = "24 hours";
            d["range_week"] = "7 days";
            d["no_history"] = "No history yet";
            d["name"] = "Name";
            d["alert_below"] = "Alert below (%)";
            d["hide_device"] = "Hide this device";
            d["forget_device"] = "Forget device";
            d["forget_confirm"] = "Remove this device and its history?";

            d["alert_title"] = "Battery low";
            d["alert_line"] = "{0}: {1}";

            d["general"] = "General";
            d["appearance"] = "Appearance";
            d["about"] = "About";
            d["about_text"] = "Free and open source (MIT licence). Batteries are read on this computer. The only thing the app fetches from the internet is the update check on GitHub.";
            d["version"] = "Version {0}";
            d["open_github"] = "Open on GitHub";
            d["auto_short"] = "Auto";
            d["start_with_windows"] = "Start with Windows";
            d["notify_low"] = "Low battery notifications";
            d["default_threshold"] = "Default alert level (%)";
            d["refresh_every"] = "Read batteries every";
            d["tray_style"] = "Tray icon";
            d["tray_number"] = "Lowest percentage";
            d["tray_bars"] = "One bar per device";
            d["language"] = "Language";
            d["theme"] = "Theme";
            d["theme_light"] = "Light";
            d["theme_dark"] = "Dark";
            d["device_families"] = "Device families";
            d["device_families_note"] = "Most families are read by sending the device a short battery question. Switch one off if it causes trouble with that device's own software.";
            d["drv_x9"] = "MCHOSE X9 headset";
            d["drv_delux"] = "Delux M800 mouse";
            d["drv_playstation"] = "PlayStation controllers";
            d["drv_logitech"] = "Logitech (HID++)";
            d["drv_razer"] = "Razer wireless";
            d["drv_xbox"] = "Xbox controllers";
            d["drv_bluetooth"] = "Bluetooth devices (through Windows)";
            d["ps_bluetooth"] = "Read PlayStation controllers over Bluetooth";
            d["ps_bluetooth_note"] = "This switches the controller to its full report until it is turned off. Some old games may not see it until then. USB does not need this.";
            d["troubleshooting"] = "Troubleshooting";
            d["copy_log"] = "Copy reading log";
            d["copy_diagnostics"] = "Copy diagnostics";
            d["copied"] = "Copied to the clipboard.";
            d["no_log"] = "(no log yet)";
            d["log_unreadable"] = "(the log could not be read)";

            d["wiz_choose"] = "1. Choose the device";
            d["wiz_choose_note"] = "Pick the device or its USB receiver. If you know the level its own software shows right now, enter it: that makes the search much more accurate.";
            d["wiz_kind"] = "Type";
            d["wiz_known_level"] = "Current battery % (optional)";
            d["wiz_start"] = "Start";
            d["wiz_pick_first"] = "Choose a device in the list first.";
            d["wiz_listen"] = "2. Turn the device off and on now";
            d["wiz_listen_note"] = "Many devices report their battery only when they start. Switch it off and back on, or plug and unplug its charging cable. The app only listens; nothing is sent to the device.";
            d["wiz_counter"] = "{0} s left · {1} reports heard";
            d["wiz_stop"] = "Stop";
            d["wiz_pick"] = "3. Pick the matching value";
            d["wiz_pick_note"] = "Choose the line that matches the real battery level. If it turns out wrong later, forget the device and try again.";
            d["wiz_candidate_detail"] = "report 0x{0}, byte {1}, page {2}";
            d["wiz_devices_empty"] = "No device that can be listened to was found. Plug in the device or its receiver and open this window again.";
            d["wiz_save"] = "Save";
            d["wiz_again"] = "Try again";
            d["wiz_copy_report"] = "Copy report";
            d["wiz_saved"] = "Saved. The level appears the next time the device reports it.";
            d["wiz_nothing"] = "No battery value found";
            d["wiz_nothing_silent"] = "Nothing was heard. This device probably only answers when it is asked, which the wizard cannot do. Copy the report and open an issue on GitHub.";
            d["wiz_nothing_note"] = "Reports arrived, but none looked like a battery level. Try again with the current level entered, or copy the report and open an issue on GitHub.";
            d["updates"] = "Updates";
            d["update_auto"] = "Check for updates once a day";
            d["check_now"] = "Check now";
            d["update_checking"] = "Checking…";
            d["update_current"] = "Version {0} is the newest.";
            d["update_available"] = "Version {0} is ready.";
            d["update_to"] = "Update to {0}";
            d["update_install"] = "Update";
            d["update_downloading"] = "Downloading…";
            d["update_failed_check"] = "Could not check for updates.";
            d["update_failed_install"] = "The update could not be installed.";
            d["open_download"] = "Open download page";
            d["update_balloon"] = "Version {0} is ready. Click to update.";
            d["low_now_left"] = "Battery low. {0}";
            return d;
        }

        private static Dictionary<string, string> Turkish()
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            d["app_name"] = "Pil Göstergesi";
            d["already_running"] = "Pil Göstergesi zaten çalışıyor (saatin yanındaki simgelere bak). Eski sürümse önce oradan Çıkış de.";
            d["devices"] = "Cihazlar";
            d["settings"] = "Ayarlar";
            d["add_device"] = "Cihaz ekle";
            d["refresh_now"] = "Şimdi yenile";
            d["open_dashboard"] = "Panoyu aç";
            d["quit"] = "Çıkış";
            d["battery_status"] = "Pil durumu";
            d["scanning"] = "Taranıyor…";
            d["none_found"] = "Pil bilgisi veren cihaz bulunamadı. Bir cihazı aç ya da henüz desteklenmeyen bir cihaz için “Cihaz ekle”yi kullan.";
            d["none_short"] = "Cihaz bulunamadı";
            d["updated"] = "Güncellendi: {0}";
            d["never"] = "hiç";
            d["just_now"] = "az önce";
            d["ago_s"] = "{0} sn önce";
            d["ago_m"] = "{0} dk önce";
            d["ago_h"] = "{0} sa önce";
            d["ago_d"] = "{0} gün önce";
            d["unit_s"] = "sn";
            d["dur_d"] = "{0} gün";
            d["dur_h"] = "{0} sa";
            d["dur_m"] = "{0} dk";
            d["unit_m"] = "dk";

            d["kind_headphones"] = "Kulaklık";
            d["kind_mouse"] = "Mouse";
            d["kind_keyboard"] = "Klavye";
            d["kind_gamepad"] = "Oyun kolu";
            d["kind_other"] = "Cihaz";

            d["section_offline"] = "Bağlı değil";
            d["section_hidden"] = "Gizlenenler";
            d["status_ok"] = "Bağlı";
            d["status_charging"] = "Şarj oluyor";
            d["status_full"] = "Tam dolu";
            d["status_stale"] = "Son değer";
            d["status_approx"] = "Yaklaşık seviye";
            d["status_offline"] = "Bağlı değil · {0} görüldü";
            d["status_heard"] = "{0} bildirildi";
            d["note_asleep"] = "Uykuda veya kapalı";
            d["note_off"] = "Kulaklık kapalı";
            d["note_waiting"] = "Bildirim bekleniyor: kapatıp aç";
            d["note_nolevel"] = "Pil bilgisi yok";

            d["time_left"] = "Yaklaşık {0} kaldı";
            d["connected_count"] = "{0} cihaz bağlı";
            d["charging_count"] = "Şarjda: {0}";
            d["low_count"] = "Az pil: {0}";
            d["hero_lowest"] = "En düşük pil";
            d["history"] = "Pil geçmişi";
            d["stat_left"] = "Kalan süre";
            d["stat_rate"] = "Tüketim";
            d["stat_charged"] = "Son şarj";
            d["stat_read"] = "Son okuma";
            d["per_hour"] = "saatte %{0}";
            d["now"] = "şimdi";
            d["estimate_later"] = "Tahmin bir süre kullanımdan sonra görünür";
            d["range_day"] = "24 saat";
            d["range_week"] = "7 gün";
            d["no_history"] = "Henüz geçmiş yok";
            d["name"] = "Ad";
            d["alert_below"] = "Uyarı sınırı (%)";
            d["hide_device"] = "Bu cihazı gizle";
            d["forget_device"] = "Cihazı unut";
            d["forget_confirm"] = "Bu cihaz ve geçmişi silinsin mi?";

            d["alert_title"] = "Pil azaldı";
            d["alert_line"] = "{0}: {1}";

            d["general"] = "Genel";
            d["appearance"] = "Görünüm";
            d["about"] = "Hakkında";
            d["about_text"] = "Ücretsiz ve açık kaynak (MIT lisansı). Piller bu bilgisayarda okunur. Uygulamanın internetten aldığı tek şey GitHub'daki güncelleme denetimidir.";
            d["version"] = "Sürüm {0}";
            d["open_github"] = "GitHub'da aç";
            d["auto_short"] = "Otomatik";
            d["start_with_windows"] = "Windows ile başlat";
            d["notify_low"] = "Düşük pil bildirimi";
            d["default_threshold"] = "Varsayılan uyarı sınırı (%)";
            d["refresh_every"] = "Pilleri okuma sıklığı";
            d["tray_style"] = "Simge görünümü";
            d["tray_number"] = "En düşük yüzde";
            d["tray_bars"] = "Her cihaza bir çubuk";
            d["language"] = "Dil";
            d["theme"] = "Tema";
            d["theme_light"] = "Açık";
            d["theme_dark"] = "Koyu";
            d["device_families"] = "Cihaz aileleri";
            d["device_families_note"] = "Çoğu aile, cihaza kısa bir pil sorusu gönderilerek okunur. Cihazın kendi yazılımıyla sorun çıkarırsa o aileyi kapat.";
            d["drv_x9"] = "MCHOSE X9 kulaklık";
            d["drv_delux"] = "Delux M800 mouse";
            d["drv_playstation"] = "PlayStation kolları";
            d["drv_logitech"] = "Logitech (HID++)";
            d["drv_razer"] = "Razer kablosuz";
            d["drv_xbox"] = "Xbox kolları";
            d["drv_bluetooth"] = "Bluetooth cihazlar (Windows üzerinden)";
            d["ps_bluetooth"] = "PlayStation kolunu Bluetooth'ta da oku";
            d["ps_bluetooth_note"] = "Kolu, kapatılana kadar tam rapor moduna geçirir. Bazı eski oyunlar o zamana kadar kolu görmeyebilir. USB bağlantıda gerekmez.";
            d["troubleshooting"] = "Sorun giderme";
            d["copy_log"] = "Okuma kaydını kopyala";
            d["copy_diagnostics"] = "Tanılama bilgisini kopyala";
            d["copied"] = "Panoya kopyalandı.";
            d["no_log"] = "(henüz kayıt yok)";
            d["log_unreadable"] = "(kayıt okunamadı)";

            d["wiz_choose"] = "1. Cihazı seç";
            d["wiz_choose_note"] = "Cihazı ya da USB alıcısını seç. Kendi yazılımının şu an gösterdiği pil yüzdesini biliyorsan yaz, arama çok daha isabetli olur.";
            d["wiz_kind"] = "Tür";
            d["wiz_known_level"] = "Şu anki pil % (isteğe bağlı)";
            d["wiz_start"] = "Başlat";
            d["wiz_pick_first"] = "Önce listeden bir cihaz seç.";
            d["wiz_listen"] = "2. Şimdi cihazı kapatıp aç";
            d["wiz_listen_note"] = "Birçok cihaz pilini sadece açılırken bildirir. Kapatıp tekrar aç ya da şarj kablosunu takıp çıkar. Uygulama sadece dinler, cihaza hiçbir şey göndermez.";
            d["wiz_counter"] = "{0} sn kaldı · {1} bildirim duyuldu";
            d["wiz_stop"] = "Durdur";
            d["wiz_pick"] = "3. Doğru değeri seç";
            d["wiz_pick_note"] = "Gerçek pil seviyesine uyan satırı seç. Sonradan yanlış çıkarsa cihazı unutup tekrar dene.";
            d["wiz_candidate_detail"] = "rapor 0x{0}, bayt {1}, sayfa {2}";
            d["wiz_devices_empty"] = "Dinlenebilecek bir cihaz bulunamadı. Cihazı ya da alıcısını takıp bu pencereyi yeniden aç.";
            d["wiz_save"] = "Kaydet";
            d["wiz_again"] = "Tekrar dene";
            d["wiz_copy_report"] = "Raporu kopyala";
            d["wiz_saved"] = "Kaydedildi. Seviye, cihaz bir sonraki bildiriminde görünür.";
            d["wiz_nothing"] = "Pil değeri bulunamadı";
            d["wiz_nothing_silent"] = "Hiçbir şey duyulmadı. Bu cihaz büyük ihtimalle sadece sorulunca cevap veriyor, sihirbaz bunu yapamaz. Raporu kopyalayıp GitHub'da bir issue aç.";
            d["wiz_nothing_note"] = "Bildirimler geldi ama hiçbiri pil seviyesine benzemedi. Şu anki seviyeyi yazarak tekrar dene ya da raporu kopyalayıp GitHub'da bir issue aç.";
            d["updates"] = "Güncellemeler";
            d["update_auto"] = "Günde bir kez güncelleme denetle";
            d["check_now"] = "Şimdi denetle";
            d["update_checking"] = "Denetleniyor…";
            d["update_current"] = "Sürüm {0} güncel.";
            d["update_available"] = "Sürüm {0} hazır.";
            d["update_to"] = "{0} sürümüne güncelle";
            d["update_install"] = "Güncelle";
            d["update_downloading"] = "İndiriliyor…";
            d["update_failed_check"] = "Güncelleme denetlenemedi.";
            d["update_failed_install"] = "Güncelleme yüklenemedi.";
            d["open_download"] = "İndirme sayfasını aç";
            d["update_balloon"] = "Sürüm {0} hazır. Güncellemek için tıkla.";
            d["low_now_left"] = "Pil az. {0}";
            return d;
        }
    }
}
