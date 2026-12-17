# RadioServer — сервер интернет-радио на ASP.NET Core

Лабораторная работа: потоковая передача аудио по HTTP (Minimal API, .NET 8).

## Возможности

- 4 станции: Рок, Джаз, Поп, Чилл (`/stream/rock`, `/stream/jazz`, …)
- HTTP-стриминг: `Transfer-Encoding: chunked`, без `Content-Length`
- Синхронное вещание — все слушатели станции слышат один трек
- Счётчик слушателей на станцию (`/stations`, JSON)
- Корректная обработка отключений (`RequestAborted`, освобождение ресурсов)
- Веб-плеер на HTML5 `<audio>` с переключением станций

## Запуск

```bash
dotnet run --urls http://localhost:5266
```

Открыть в браузере: http://localhost:5266

## Структура

```
RadioServer/
├── Program.cs              # эндпоинты /stream/{station}, /stations
├── Stations/
│   └── StationManager.cs   # станции, плейлисты, счётчик слушателей
├── gen_audio.ps1           # генерация тестовых WAV-заглушек (PowerShell)
└── wwwroot/
    ├── index.html          # веб-плеер
    ├── style.css
    ├── player.js
    └── audio/<станция>/    # MP3-файлы плейлистов
```

## Аудио

В папках `wwwroot/audio/` лежат MP3-треки:
- SoundHelix-Song-1…12 (бесплатные демо-записи)
- chosic.com: «Late at Night», «Stardust» (лицензия CC0)

Чтобы заменить — просто положите свои MP3 в папку нужной станции
(поддерживаются .mp3, .ogg, .wav, .aac) и перезапустите сервер.