# Сборка и установка BankVR

## Установка APK

Включите режим разработчика на Meta Quest 3, подключите шлем по USB и подтвердите разрешение отладки. Скачайте `BankVR-Quest3-v1.0.2.apk` и `SHA256SUMS.txt` из GitHub Releases. Для команд нужен ADB из Android SDK Platform Tools.

```powershell
Get-FileHash .\BankVR-Quest3-v1.0.2.apk -Algorithm SHA256
adb devices -l
adb install -r .\BankVR-Quest3-v1.0.2.apk
```

Сверьте хеш с `SHA256SUMS.txt`. Сборка подписана Android Debug. Для обновления Android требует совпадающую подпись установленной версии.

## Сборка из исходников

Основная ветка открывается в Unity **6000.0.62f1**. Для Unity **2022.3.62f1** скачайте **BankVR-1.0.2-Unity-2022.3-LTS.zip** в GitHub Releases. Обе версии требуют Android Build Support, SDK, NDK и OpenJDK для сборки. Дождитесь восстановления пакетов и выберите Android в Build Profiles (Unity 6) или File → Build Settings (Unity 2022.3 LTS).

Команда **Tools → BankVR → Prepare Quest Build** подготавливает сцену и проверяет настройки. Команда **Tools → BankVR → Build Quest APK** проверяет сцену, включает требуемые профили контроллеров и запускает проверку OpenXR перед сборкой ARM64, IL2CPP и Vulkan. APK записывается в `Builds/BankVR-Quest3.apk`. Каталог создаётся при сборке.

При запуске из корня проекта через PowerShell:

```powershell
$editor = 'C:/Program Files/Unity/Hub/Editor/6000.0.62f1/Editor/Unity.exe'
& $editor -batchmode -quit -projectPath (Get-Location).Path -buildTarget Android -executeMethod BankVR.Editor.TrainingSceneBuilder.BuildQuest -logFile build.log
Get-FileHash Builds/BankVR-Quest3.apk -Algorithm SHA256
```

Приложение использует OpenXR, ARM64, Vulkan и IL2CPP. Идентификатор приложения `edu.severnayaliniya.bankvr`, версия 1.0.2, код 3. Минимальный API 32, целевой 36.
