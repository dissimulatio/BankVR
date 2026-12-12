# Сборка и установка BankVR

## Установка APK

Включите режим разработчика на Meta Quest 3, подключите шлем по USB и подтвердите разрешение отладки. Скачайте `BankVR-Quest3-v1.0.3.apk` и `SHA256SUMS.txt` из GitHub Releases. Для команд нужен ADB из Android SDK Platform Tools.

```powershell
Get-FileHash .\BankVR-Quest3-v1.0.3.apk -Algorithm SHA256
adb devices -l
```

Сверьте хеш со строкой APK из `SHA256SUMS.txt`. Если значения совпали и устройство имеет статус `device`, установите приложение.

```powershell
adb install -r .\BankVR-Quest3-v1.0.3.apk
```

Сборка подписана Android Debug. Для обновления Android требует совпадающую подпись установленной версии.

## Сборка из исходников

Откройте папку с каталогами `Assets`, `Packages` и `ProjectSettings` в **Unity 6 (6000.0.62f1)**. Понадобятся Android Build Support, SDK, NDK и OpenJDK из Unity Hub. Дождитесь восстановления пакетов и переключитесь на Android в **File → Build Profiles**.

Команда **Tools → BankVR → Prepare Quest Build** подготавливает сцену и проверяет настройки. Команда **Tools → BankVR → Build Quest APK** проверяет сцену, включает требуемые профили контроллеров и запускает проверку OpenXR перед сборкой ARM64, IL2CPP и Vulkan. APK записывается в `Builds/BankVR-Quest3.apk`. Каталог создаётся при сборке.

Для запуска из корня проекта в PowerShell используйте следующие команды.

```powershell
$editor = 'C:/Program Files/Unity/Hub/Editor/6000.0.62f1/Editor/Unity.exe'
& $editor -batchmode -quit -projectPath (Get-Location).Path -buildTarget Android -executeMethod BankVR.Editor.TrainingSceneBuilder.BuildQuest -logFile build.log | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Ошибка сборки. Проверьте build.log' }
Get-FileHash Builds/BankVR-Quest3.apk -Algorithm SHA256
```

Приложение использует OpenXR, ARM64, Vulkan и IL2CPP. Идентификатор приложения `edu.severnayaliniya.bankvr`, версия 1.0.3, код 4. Минимальный API 32, целевой 36.
