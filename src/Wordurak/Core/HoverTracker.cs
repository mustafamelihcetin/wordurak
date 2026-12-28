namespace Wordurak.Core;

/// <summary>Kartın üstünde durunca açılıp ayrılınca kapanmasındaki 300 ms'lik beklemeler.</summary>
public sealed class HoverTracker(TimeProvider clock)
{
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(300);

    private long? _since;
    private bool _pinned;
    private bool _unpinOnReturn;

    public bool IsOpen { get; private set; }

    /// <summary>Kart klavyeyle kullanılırken: imleç hiç gelmese ya da ayrılsa da açık kalır.</summary>
    public void Pin() => (IsOpen, _pinned, _unpinOnReturn) = (true, true, false);

    /// <summary>
    /// Yazma bitti. İmleç o sırada başka yerdeyse sonuç okunmadan kapanmasın diye kart, imleç bir kez
    /// üstüne gelene kadar açık kalır.
    /// </summary>
    public void UnpinWhenPointerReturns() => _unpinOnReturn = true;

    /// <param name="overStrip">İmleç şeridin üstünde.</param>
    /// <param name="overCard">İmleç açık kartın ya da şeritle kart arasındaki boşluğun üstünde.</param>
    public void Update(bool overStrip, bool overCard)
    {
        if (_pinned)
        {
            _pinned = !(_unpinOnReturn && (overStrip || overCard));
            return;
        }

        var wantsChange = IsOpen ? !overStrip && !overCard : overStrip;
        if (!wantsChange)
        {
            _since = null;
            return;
        }

        _since ??= clock.GetTimestamp();
        if (clock.GetElapsedTime(_since.Value) >= Delay)
        {
            IsOpen = !IsOpen;
            _since = null;
        }
    }

    public void Close()
    {
        IsOpen = false;
        _since = null;
        _pinned = false;
    }
}
