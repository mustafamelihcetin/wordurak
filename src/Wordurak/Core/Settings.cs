using System.Text.Json;
using System.Text.Json.Serialization;

namespace Wordurak.Core;

/// <summary>Kelimenin sıklık sırasına göre üç seviye. Resmî bir dil düzeyi (A2, B1) değildir.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Level>))]
public enum Level
{
    Easy,
    Medium,
    Hard,
}

[JsonConverter(typeof(JsonStringEnumConverter<Appearance>))]
public enum Appearance
{
    System,
    Light,
    Dark,
}

[JsonConverter(typeof(JsonStringEnumConverter<Corner>))]
public enum Corner
{
    TopLeft,
    TopRight,
    BottomLeft,
    BottomRight,
}

/// <summary>Şeridin yeri. Köşe seçildiyse <paramref name="Corner"/>, elle sürüklendiyse uzaklıklar geçerlidir.</summary>
/// <param name="FromRight">Çalışma alanının sağ kenarına uzaklık (WPF birimi).</param>
/// <param name="FromBottom">Çalışma alanının alt kenarına uzaklık (WPF birimi).</param>
public sealed record StripPlace(string Screen, Corner? Corner, double FromRight = 0, double FromBottom = 0);

[JsonConverter(typeof(SettingsReader))]
public sealed record Settings
{
    public static IReadOnlyList<int> NewWordChoices { get; } = [1, 2, 3, 5];

    public Level Level { get; init; } = Level.Medium;
    public int NewWordsPerDay { get; init; } = 3;
    public Appearance Appearance { get; init; } = Appearance.System;

    /// <summary>Yeni sürümü kendiliğinden indirir ve kurar.</summary>
    public bool AutoUpdate { get; init; } = true;

    /// <summary>Boşsa ana ekranın sağ altı.</summary>
    public StripPlace? Place { get; init; }
}

/// <summary>
/// Her ayarı ayrı okur: biri bozuksa yalnız o varsayılana döner. Olağan okuma hata fırlatır ve
/// tek bozuk ayar yüzünden bütün ilerleme bozuk sayılırdı.
/// </summary>
internal sealed class SettingsReader : JsonConverter<Settings>
{
    public override bool HandleNull => true;

    public override Settings Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var root = document.RootElement;
        var defaults = new Settings();
        return new Settings
        {
            Level = Value(root, nameof(Settings.Level), defaults.Level, Enum.IsDefined),
            NewWordsPerDay = Value(root, nameof(Settings.NewWordsPerDay), defaults.NewWordsPerDay, Settings.NewWordChoices.Contains),
            Appearance = Value(root, nameof(Settings.Appearance), defaults.Appearance, Enum.IsDefined),
            AutoUpdate = Value(root, nameof(Settings.AutoUpdate), defaults.AutoUpdate, _ => true),
            Place = Value(root, nameof(Settings.Place), defaults.Place,
                p => p is null or { Screen: not null } && (p?.Corner is not { } corner || Enum.IsDefined(corner))),
        };
    }

    public override void Write(Utf8JsonWriter writer, Settings value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString(nameof(value.Level), value.Level.ToString());
        writer.WriteNumber(nameof(value.NewWordsPerDay), value.NewWordsPerDay);
        writer.WriteString(nameof(value.Appearance), value.Appearance.ToString());
        writer.WriteBoolean(nameof(value.AutoUpdate), value.AutoUpdate);
        writer.WritePropertyName(nameof(value.Place));
        JsonSerializer.Serialize(writer, value.Place, options);
        writer.WriteEndObject();
    }

    private static T Value<T>(JsonElement root, string name, T fallback, Func<T, bool> isValid)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out var element))
            return fallback;
        try
        {
            var value = element.Deserialize<T>()!;
            return isValid(value) ? value : fallback;
        }
        catch (JsonException)
        {
            return fallback;
        }
    }
}
