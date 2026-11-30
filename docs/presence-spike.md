# Spike: Windows 11 „Nicht stören“ lesen

**Frage:** Lässt sich der Windows-11-Schalter „Nicht stören“ (Do Not Disturb) zusätzlich zu `SHQueryUserNotificationState` verlässlich auslesen?

## Ergebnis

- `HKCU\Software\Microsoft\Windows\CurrentVersion\Notifications\Settings` enthält auf dem Testrechner (Windows 11 Pro, Build 26200) nur `QuietHoursTelemetryLastRun` und die Einstellungen je App – keinen Wert, der „Nicht stören“ abbildet. Der früher genannte Wert `NOC_GLOBAL_SETTING_TOASTS_ENABLED` steht für „Benachrichtigungen ganz aus“, nicht für „Nicht stören“, und fehlt hier.
- Der Zustand liegt seit Windows 11 22H2 im `CloudStore` (`…\CloudStore\Store\DefaultAccount\Current\…windows.data.notifications.quiethourssettings…` bzw. `…quietmoment…`) als undokumentierter Binär-Blob (Bond-Format). Aufbau ändert sich zwischen Builds; Auslesen wäre Reverse Engineering ohne Gewähr.
- Die offizielle WinRT-API `Windows.UI.Shell.FocusSessionManager` betrifft Fokus-Sitzungen (Uhr-App), nicht den DND-Schalter, und braucht Paket-Identität.
- `SHQueryUserNotificationState` liefert `QUNS_QUIET_TIME` nur in bestimmten Fällen (u. a. erste Stunde nach Anmeldung/Update); bei aktivem „Nicht stören“ meist `QUNS_ACCEPTS_NOTIFICATIONS`.

## Empfehlung

**Nicht einbauen.** Es bleibt bei `SHQueryUserNotificationState` (Präsentation, Vollbild, Busy, Quiet Time = best effort). Wer ungestört sein will, nutzt den manuellen Status „Nicht stören“ im Tray. Neu prüfen, falls Microsoft eine dokumentierte API für den DND-Zustand veröffentlicht.
