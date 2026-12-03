# Сборка и установка BankVR

## Установка APK

Включите режим разработчика на Meta Quest 3, подключите шлем по USB и подтвердите разрешение отладки. Скачайте `BankVR-Quest3-v1.0.1.apk` и `SHA256SUMS.txt` из GitHub Releases. Для команд нужен ADB из Android SDK Platform Tools.

```powershell
Get-FileHash .\BankVR-Quest3-v1.0.1.apk -Algorithm SHA256
adb devices -l
adb install -r .\BankVR-Quest3-v1.0.1.apk
```

Сверьте хеш с `SHA256SUMS.txt`. Сборка подписана Android Debug. Для обновления Android требует совпадающую подпись установленной версии.

## Сборка из исходников

Откройте проект в Unity Hub 6000.0.62f1 с Android Build Support, SDK, NDK и OpenJDK. Дождитесь восстановления пакетов по файлам в `Packages`. В Build Profiles выберите Android. Команда **Tools → BankVR → Build Quest APK** проверяет сцену, включает требуемые профили контроллеров и запускает проверку OpenXR перед сборкой ARM64, IL2CPP и Vulkan. APK записывается в `Builds/BankVR-Quest3.apk`. Каталог создаётся при сборке.

При запуске из корня проекта через PowerShell:

```powershell
$editor = 'C:/Program Files/Unity/Hub/Editor/6000.0.62f1/Editor/Unity.exe'
& $editor -batchmode -quit -projectPath (Get-Location).Path -buildTarget Android -executeMethod BankVR.Editor.TrainingSceneBuilder.BuildQuest -logFile build.log
Get-FileHash Builds/BankVR-Quest3.apk -Algorithm SHA256
```

Приложение использует OpenXR, ARM64, Vulkan и IL2CPP. Идентификатор приложения `edu.severnayaliniya.bankvr`, версия 1.0.1, код 2. Минимальный API 32, целевой 36.
