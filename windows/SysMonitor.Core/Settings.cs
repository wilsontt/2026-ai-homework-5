using System.Text.Json;
using System.Text.Json.Nodes;

namespace SysMonitor.Core;

/// <summary>使用者偏好；檔案內容視為不可信，不在選項內的值回到預設。可由多個執行緒存取。</summary>
public sealed class SettingsStore
{
    public static readonly IReadOnlyList<double> Intervals = [0.5, 1, 2, 5];
    public static readonly IReadOnlyList<double> Scales = [100, 1000];
    public const double DefaultInterval = 1;
    public const double DefaultScale = 100;

    private readonly string _path;
    private readonly Lock _lock = new();
    private double _interval = DefaultInterval;
    private double _scale = DefaultScale;
    private bool _pinned;

    public SettingsStore(string path)
    {
        _path = path;
        Load();
    }

    public double RefreshInterval
    {
        get { lock (_lock) return _interval; }
        set { if (Intervals.Contains(value)) lock (_lock) { _interval = value; Save(); } }
    }

    public double NetworkScaleMbps
    {
        get { lock (_lock) return _scale; }
        set { if (Scales.Contains(value)) lock (_lock) { _scale = value; Save(); } }
    }

    public bool IsPinned
    {
        get { lock (_lock) return _pinned; }
        set { lock (_lock) { _pinned = value; Save(); } }
    }

    private void Load()
    {
        try
        {
            if (JsonNode.Parse(File.ReadAllText(_path)) is not JsonObject root) return;
            if (Number(root, "refreshInterval") is { } interval && Intervals.Contains(interval)) _interval = interval;
            if (Number(root, "networkScaleMbps") is { } scale && Scales.Contains(scale)) _scale = scale;
            if (root["isPinned"] is JsonValue value && value.TryGetValue(out bool pinned)) _pinned = pinned;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException
                                    or ArgumentException)
        {
            // 讀不到或內容毀損就用預設值
        }
    }

    private static double? Number(JsonObject root, string key) =>
        root[key] is JsonValue value && value.TryGetValue(out double number) ? number : null;

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
            var root = new JsonObject
            {
                ["refreshInterval"] = _interval, ["networkScaleMbps"] = _scale, ["isPinned"] = _pinned,
            };
            File.WriteAllText(_path, root.ToJsonString());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // 存不了時本次執行仍沿用記憶體中的值
        }
    }
}
