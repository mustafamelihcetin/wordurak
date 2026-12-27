using Wordurak.Core;

namespace Wordurak.Ui;

internal static class LevelNames
{
    public static string Of(Level level) => level switch
    {
        Level.Easy => "Kolay",
        Level.Medium => "Orta",
        _ => "İleri",
    };
}
