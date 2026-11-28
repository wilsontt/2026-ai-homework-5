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
    private PixelRect? _bounds;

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

    /// <summary>明細視窗上次的位置與大小；沒有紀錄為 null。</summary>
    public PixelRect? WindowBounds
    {
        get { lock (_lock) return _bounds; }
        set { lock (_lock) { _bounds = value; Save(); } }
    }

    private void Load()
    {
        try
        {
            if (JsonNode.Parse(File.ReadAllText(_path)) is not JsonObject root) return;
            if (Number(root, "refreshInterval") is { } interval && Intervals.Contains(interval)) _interval = interval;
            if (Number(root, "networkScaleMbps") is { } scale && Scales.Contains(scale)) _scale = scale;
            if (root["isPinned"] is JsonValue value && value.TryGetValue(out bool pinned)) _pinned = pinned;
            _bounds = Bounds(root["windowBounds"]);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException
                                    or ArgumentException)
        {
            // 讀不到或內容毀損就用預設值
        }
    }

    private static double? Number(JsonObject root, string key) =>
        root[key] is JsonValue value && value.TryGetValue(out double number) ? number : null;

    /// <summary>[左, 上, 右, 下]；超出合理範圍或沒有面積視為無效。</summary>
    private static PixelRect? Bounds(JsonNode? node)
    {
        const int limit = 100_000;
        if (node is not JsonArray { Count: 4 } array) return null;
        var numbers = new int[4];
        for (var i = 0; i < 4; i++)
        {
            if (array[i] is not JsonValue item || !item.TryGetValue(out int number)
                || number is < -limit or > limit) return null;
            numbers[i] = number;
        }
        return numbers[2] > numbers[0] && numbers[3] > numbers[1]
            ? new PixelRect(numbers[0], numbers[1], numbers[2], numbers[3]) : null;
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
            var root = new JsonObject
            {
                ["refreshInterval"] = _interval, ["networkScaleMbps"] = _scale, ["isPinned"] = _pinned,
            };
            if (_bounds is { } b) root["windowBounds"] = new JsonArray(b.Left, b.Top, b.Right, b.Bottom);
            File.WriteAllText(_path, root.ToJsonString());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // 存不了時本次執行仍沿用記憶體中的值
        }
    }
}
