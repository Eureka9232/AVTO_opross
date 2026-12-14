# Сборка

Команды выполняются из корня репозитория в PowerShell 7 на Windows. Предварительно установите указанные инструменты. Файлы текущей публикации лежат в [downloads](../downloads).

## Windows x64

Нужны .NET Framework 4.8, WPF и системные метаданные WinRT. Скрипт использует встроенный C#-компилятор Windows.

```powershell
./windows/build.ps1
Get-FileHash ./windows/Practice.exe -Algorithm SHA256
```

Результат — `windows/Practice.exe`. Запуск без параметров открывает окно. Параметр `--run` используется Планировщиком и может отправить голос. Файлы `settings.ini`, `practice.log` и дневные отметки создаются рядом с EXE. Не добавляйте их в Git.

## Android

Нужны JDK 21, Android SDK Platform 35, Build Tools 35.0.0, переменные `JAVA_HOME` и `ANDROID_HOME`. Скрипт получает AAR из Maven Central, проверяет SHA-256, собирает код и ресурсы, упаковывает четыре ABI, выравнивает APK и проверяет подпись.

```powershell
./android/build.ps1
Get-FileHash ./android/build/Practice.apk -Algorithm SHA256
```

При первой локальной сборке создаются `android/build/dev.p12` и пароль в `dev.p12.local`. Храните их раздельно в защищённом месте вне Git. Укажите собственный путь через `-Key` и передайте пароль через переменную окружения `AVTO_SIGN_PASS` для подписи существующим ключом. Для обновления установленного APK нужен тот же ключ.

## Тесты расписания без подключения к Telegram

Проверка окон Telegram, условий ответа и крайнего срока на Windows использует тестовые данные. Она не открывает чаты и не отправляет голос.

```powershell
./windows/build.ps1 -Test
```

Для проверки расписания Android выполните следующие команды.

```powershell
New-Item -ItemType Directory -Force ./build/test | Out-Null
javac -encoding UTF-8 -d ./build/test ./android/src/Plan.java ./tests/PlanTest.java
java -cp ./build/test app.avto.poll.PlanTest
```

## Зависимости

- [TDLib](https://github.com/tdlib/td) · Copyright Aliaksei Levin, Arseny Smirnov, 2014–2026. [Boost Software License](licenses/TDLib.txt).
- Сторонняя сборка [tdlib-android](https://github.com/AkashPriyadarshii/tdlib-android) из [Maven Central](https://repo.maven.apache.org/maven2/io/github/tdlib-android/core/0.1.6/) версии 0.1.6. SHA-256 архива закреплён в скрипте.
- [OpenSSL 3](https://github.com/openssl/openssl) в составе нативной библиотеки. [Apache License 2.0](licenses/OpenSSL.txt).
- [Документация Android о точных будильниках](https://developer.android.com/develop/background-work/services/alarms) и [лимитах фоновых служб](https://developer.android.com/develop/background-work/services/fgs/timeout).

