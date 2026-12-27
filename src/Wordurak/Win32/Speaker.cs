using System.Runtime.InteropServices;

namespace Wordurak.Win32;

/// <summary>Windows'un kendi İngilizce (en-US) sesiyle okur. Yalnız kullanıcı düğmeye basınca çağrılır.</summary>
internal sealed class Speaker
{
    private const int SpeakAsync = 1;
    private const int StopPrevious = 2;

    private readonly dynamic? _voice = CreateEnglishVoice();

    public bool IsAvailable => _voice is not null;

    public void Say(string text)
    {
        try
        {
            _voice?.Speak(text, SpeakAsync | StopPrevious);
        }
        catch (COMException)
        {
            // Takılı ses aygıtı yok. Söylenecek bir şey de yok: hata penceresi çıkarmıyoruz.
        }
    }

    private static dynamic? CreateEnglishVoice()
    {
        try
        {
            if (Type.GetTypeFromProgID("SAPI.SpVoice") is not { } type)
                return null;
            dynamic voice = Activator.CreateInstance(type)!;
            dynamic english = voice.GetVoices("Language=409", "");
            if (english.Count == 0)
                return null;
            voice.Voice = english.Item(0);
            return voice;
        }
        catch (COMException)
        {
            return null;
        }
    }
}
