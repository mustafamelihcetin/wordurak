using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32;
using Wordurak.Core;
using Wordurak.Win32;

namespace Wordurak.Tests;

/// <summary>Başlangıç kaydı, ikinci kopya ve hata dosyası. Gerçek Run anahtarına dokunulmaz.</summary>
public sealed class SupportTests : IDisposable
{
    private const string Exe = @"C:\Yeni\Wordurak.exe";
    private readonly string _key = $@"Software\WordurakTest-{Guid.NewGuid():N}";
    private readonly string _folder = Directory.CreateTempSubdirectory("wordurak-test-").FullName;

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_key, throwOnMissingSubKey: false);
        Directory.Delete(_folder, recursive: true);
    }

    private string? Saved
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(_key);
            return key?.GetValue("Wordurak") as string;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(_key);
            key.SetValue("Wordurak", value!);
        }
    }

    [Fact]
    public void Tasinan_exe_varolan_baslangic_kaydini_kendi_yoluna_ceker()
    {
        Saved = "\"C:\\Eski\\Wordurak.exe\"";
        var autostart = new Autostart(_key, Exe, mayWrite: true);
        Assert.False(autostart.IsEnabled);
        autostart.FollowExe();
        Assert.Equal($"\"{Exe}\"", Saved);
        Assert.True(autostart.IsEnabled);
    }

    [Fact]
    public void Duran_baska_kopyanin_baslangic_kaydi_alinmaz()
    {
        var other = Path.Combine(_folder, "Wordurak.exe");
        File.WriteAllText(other, "");
        Saved = $"\"{other}\"";
        new Autostart(_key, Exe, mayWrite: true).FollowExe();
        Assert.Equal($"\"{other}\"", Saved);
    }

    [Fact]
    public void Baslangic_kaydi_yoksa_eklenmez_anahtar_acilinca_eklenir_kapaninca_silinir()
    {
        var autostart = new Autostart(_key, Exe, mayWrite: true);
        autostart.FollowExe();
        Assert.Null(Saved);
        autostart.IsEnabled = true;
        Assert.Equal($"\"{Exe}\"", Saved);
        autostart.IsEnabled = false;
        Assert.Null(Saved);
    }

    [Fact]
    public void Deneme_kopyasi_baslangic_kaydina_dokunmaz()
    {
        const string old = "\"C:\\Eski\\Wordurak.exe\"";
        Saved = old;
        var autostart = new Autostart(_key, Exe, mayWrite: false);
        autostart.FollowExe();
        autostart.IsEnabled = true;
        Assert.Equal((old, false), (Saved, autostart.IsEnabled));
        autostart.IsEnabled = false;
        Assert.Equal(old, Saved);
    }

    [Fact]
    public void Kayit_defterine_yazilamazsa_program_surer_ve_anahtar_kapali_gorunur()
    {
        const string old = "\"C:\\Eski\\Wordurak.exe\"";
        Saved = old;
        var noWriting = new RegistryAccessRule(WindowsIdentity.GetCurrent().User!, RegistryRights.SetValue, AccessControlType.Deny);
        using var key = Registry.CurrentUser.OpenSubKey(_key, RegistryKeyPermissionCheck.ReadWriteSubTree,
            RegistryRights.ChangePermissions | RegistryRights.ReadKey)!;
        var security = key.GetAccessControl();
        security.AddAccessRule(noWriting);
        key.SetAccessControl(security);
        try
        {
            var autostart = new Autostart(_key, Exe, mayWrite: true);
            autostart.FollowExe();
            autostart.IsEnabled = true;
            Assert.Equal((old, false), (Saved, autostart.IsEnabled));
        }
        finally
        {
            security.RemoveAccessRule(noWriting);
            key.SetAccessControl(security);
        }
    }

    [Fact]
    public void Ikinci_kopya_calisana_haber_verip_cekilir()
    {
        var name = $@"Local\WordurakTest-{Guid.NewGuid():N}";
        using var reopened = new SemaphoreSlim(0);
        using (var first = SingleInstance.Claim(name))
        {
            Assert.NotNull(first);
            // Daha dinlemeye başlamadan gelen haber de kaybolmaz.
            Assert.Null(SingleInstance.Claim(name));
            first.OnReopened(() => reopened.Release());
            Assert.True(reopened.Wait(TimeSpan.FromSeconds(2)));

            Assert.Null(SingleInstance.Claim(name));
            Assert.True(reopened.Wait(TimeSpan.FromSeconds(2)));
        }
        using var next = SingleInstance.Claim(name);
        Assert.NotNull(next);
    }

    [Fact]
    public async Task Calisan_kopya_o_sirada_kapaniyorsa_yeni_kopya_yerine_gecer()
    {
        var name = $@"Local\WordurakTest-{Guid.NewGuid():N}";
        var closing = SingleInstance.Claim(name)!;
        var claim = Task.Run(() => SingleInstance.Claim(name));
        await Task.Delay(300);
        closing.Dispose();
        using var next = await claim;
        Assert.NotNull(next);
    }

    [Theory]
    [InlineData(@"C:\Users\Ayse", @"at C:\Users\AYSEYI~1\AppData\Temp\x")]
    [InlineData(@"C:\Users\Ayse Yilmaz", "file:///C:/Users/Ayse Yilmaz/x")]
    [InlineData("", @"C:\Users\Ayse\x")]
    public void Hata_dosyasinda_kullanici_adi_baska_yazimla_da_kalmaz(string userFolder, string error)
    {
        var crash = new CrashReport(_folder);
        crash.Write(error, "1", "2", userFolder, DateTimeOffset.UnixEpoch);
        var text = File.ReadAllText(crash.File);
        Assert.Contains("%USERPROFILE%", text);
        Assert.DoesNotContain("ayse", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Hata_dosyasinda_surumler_vardir_kullanici_klasoru_yoktur()
    {
        var crash = new CrashReport(Path.Combine(_folder, "yok"));
        Assert.False(crash.IsWaiting);
        crash.Write(@"System.IO.IOException: C:\Users\Ayse\AppData\x ve c:\users\ayse\y", "1.2.3", "Microsoft Windows 10.0.26100",
            @"C:\Users\Ayse", new DateTimeOffset(2027, 1, 4, 9, 0, 0, TimeSpan.Zero));
        Assert.True(crash.IsWaiting);
        var text = File.ReadAllText(crash.File);
        Assert.Contains("Wordurak 1.2.3", text);
        Assert.Contains("Microsoft Windows 10.0.26100", text);
        Assert.Contains(@"%USERPROFILE%\AppData\x ve %USERPROFILE%\y", text);
        Assert.DoesNotContain("ayse", text, StringComparison.OrdinalIgnoreCase);

        crash.Dismiss();
        Assert.False(crash.IsWaiting);
        Assert.False(new CrashReport(Path.Combine(_folder, "yok")).IsWaiting);
    }

    [Fact]
    public void Windows_kitapliklari_yalniz_sistem_klasorunden_yuklenir() => Assert.Equal(
        DllImportSearchPath.System32,
        typeof(SingleInstance).Assembly.GetCustomAttribute<DefaultDllImportSearchPathsAttribute>()?.Paths);
}
