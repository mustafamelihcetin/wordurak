namespace Wordurak.Tests;

/// <summary>Elle ilerletilen saat. Yerel saat UTC+3 sabittir; testler çalıştığı bilgisayara bağlı kalmasın.</summary>
internal sealed class TestClock(DateTimeOffset start) : TimeProvider
{
    private long _ticks;
    private TimeZoneInfo _zone = Fixed(3);

    /// <summary>2027-01-04 yerel saatle 12.00.</summary>
    public TestClock() : this(new DateTimeOffset(2027, 1, 4, 9, 0, 0, TimeSpan.Zero))
    {
    }

    public DateTimeOffset Now { get; private set; } = start;

    /// <summary>Kullanıcı başka saat dilimine geçerse <see cref="MoveTo"/> ile değişir.</summary>
    public override TimeZoneInfo LocalTimeZone => _zone;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override DateTimeOffset GetUtcNow() => Now;

    public override long GetTimestamp() => _ticks;

    public void Advance(TimeSpan by)
    {
        Now += by;
        _ticks += by.Ticks;
    }

    public void MoveTo(TimeZoneInfo zone) => _zone = zone;

    public static TimeZoneInfo Fixed(int hours) =>
        TimeZoneInfo.CreateCustomTimeZone($"test{hours}", TimeSpan.FromHours(hours), "test", "test");

    /// <summary>Kullanıcı bilgisayarın saatini değiştirir; geçen süre sayacı bundan etkilenmez.</summary>
    public void SetWallClock(DateTimeOffset now) => Now = now;
}
