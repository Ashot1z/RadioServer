using System.Collections.Concurrent;

namespace RadioServer.Stations;

/// <summary>
/// Информация об одной радиостанции: папка с аудио, плейлист,
/// общий указатель на текущий трек и счётчик слушателей.
/// </summary>
public class Station
{
    public string Id { get; }
    public string Name { get; }
    public string Folder { get; }                  // физическая папка wwwroot/audio/<id>

    private readonly string[] _playlist;
    private int _currentIndex;                     // индекс текущего трека (общий для всех клиентов)
    private int _listeners;                        // счётчик активных слушателей

    public Station(string id, string name, string folder, string[] playlist)
    {
        Id = id;
        Name = name;
        Folder = folder;
        _playlist = playlist;
    }

    public bool HasTracks => _playlist.Length > 0;

    /// <summary>
    /// Текущий трек станции: индекс + имя файла. Индекс нужен, чтобы
    /// сдвигать плейлист только один раз на трек, даже если трек
    /// одновременно слушают несколько клиентов.
    /// </summary>
    public (int Index, string File) CurrentTrack()
    {
        lock (this)
        {
            return (_currentIndex, _playlist[_currentIndex]);
        }
    }

    /// <summary>
    /// Переход к следующему треку, если указатель всё ещё на этом индексе
    /// (т.е. трек действительно закончился у всех и ещё не перещёлкнут).
    /// </summary>
    public void AdvanceIfCurrent(int index)
    {
        lock (this)
        {
            if (_currentIndex == index)
                _currentIndex = (_currentIndex + 1) % _playlist.Length;
        }
    }

    public string CurrentTrackFile() => CurrentTrack().File;

    public void RegisterListener()   => Interlocked.Increment(ref _listeners);
    public void UnregisterListener() => Interlocked.Decrement(ref _listeners);
    public int Listeners => Volatile.Read(ref _listeners);
}

/// <summary>
/// Менеджер станций: хранит станции и плейлисты, потокобезопасен.
/// </summary>
public class StationManager
{
    private const string AudioRoot = "wwwroot/audio";

    private readonly ConcurrentDictionary<string, Station> _stations = new();
    private readonly ILogger<StationManager> _logger;

    public StationManager(IWebHostEnvironment env, ILogger<StationManager> logger)
    {
        _logger = logger;

        var webRoot = env.WebRootPath;
        RegisterStation(webRoot, "rock",  "Рок");
        RegisterStation(webRoot, "jazz",  "Джаз");
        RegisterStation(webRoot, "pop",   "Поп");
        RegisterStation(webRoot, "chill", "Чилл");
    }

    // Поддерживаемые форматы аудио (расширения без точки, в нижнем регистре)
    private static readonly string[] AudioExtensions = { ".mp3", ".wav", ".ogg", ".oga", ".aac" };

    private void RegisterStation(string webRoot, string id, string name)
    {
        var folder = Path.Combine(webRoot, "audio", id);
        if (!Directory.Exists(folder))
        {
            _logger.LogWarning("Папка станции {Station} не найдена: {Folder}", id, folder);
            return;
        }

        var files = Directory.EnumerateFiles(folder)
                             .Where(f => AudioExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
                             .Select(f => Path.GetFileName(f)!)
                             .OrderBy(f => f)
                             .ToArray();

        if (files.Length == 0)
        {
            _logger.LogWarning("Станция {Station} пуста: {Folder}", id, folder);
            return;
        }

        _stations[id] = new Station(id, name, folder, files);
        _logger.LogInformation("Станция {Id} («{Name}»): {Count} трек(ов)", id, name, files.Length);
    }

    public Station? Get(string id) => _stations.TryGetValue(id, out var s) ? s : null;

    public IEnumerable<Station> All => _stations.Values;

    /// <summary>
    /// Данные для эндпоинта /stations.
    /// </summary>
    public object[] GetStationsInfo() => _stations.Values
        .Select(s => new
        {
            id = s.Id,
            name = s.Name,
            listeners = s.Listeners,
            currentTrack = s.CurrentTrackFile()
        })
        .ToArray();
}