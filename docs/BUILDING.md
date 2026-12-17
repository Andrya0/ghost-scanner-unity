# Сборка Ghost Scanner

Проект настроен под Unity **6000.3.11f1**. В Unity Hub установи для этой версии нужный модуль платформы.

## Android

Нужен модуль **Android Build Support** с SDK, NDK и OpenJDK. Открой проект в Unity и выбери **Ghost Scanner → Build Android APK**. Из PowerShell можно выполнить ту же сборку при закрытом редакторе.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/build-mobile.ps1 -Target Android
```

APK версии 1.3 появится в `Builds/Android/GhostScanner-1.3.apk`. Он подписан отладочным ключом Unity и рассчитан на телефон ARM64 с Android 8.0 или новее и поддержкой ARCore.

## iOS

Для экспорта нужен **iOS Build Support**. Из PowerShell при закрытом редакторе выполни команду ниже.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/build-mobile.ps1 -Target iOS
```

В `Builds/iOS` появится проект Xcode для iOS 15 и новее. Перенеси папку на Mac, открой `Unity-iPhone.xcodeproj` и выбери свою команду в **Signing & Capabilities**. После этого запусти сборку на устройстве с поддержкой ARKit.
