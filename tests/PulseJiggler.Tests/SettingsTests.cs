using PulseJiggler.Core;
using Xunit;

namespace PulseJiggler.Tests;

public class SettingsTests
{
    [Theory]
    [InlineData("{\"Session\":{\"IntervalSeconds\":-1}}")]
    [InlineData("{\"Session\":{\"MotionSeconds\":0}}")]
    [InlineData("{\"Session\":{\"Distance\":100000}}")]
    [InlineData("{\"Schedules\":[{\"Start\":\"25:99\"}]}")]
    [InlineData("{\"Session\":null}")]
    [InlineData("[]")]
    public void Import_RejectsMalformedOrOutOfRangeJson(string json) =>
        Assert.ThrowsAny<Exception>(() => SettingsStore.Import(json));

    [Fact]
    public void LegacyImport_PreservesMotionWithoutEnablingAutostartOrKeys()
    {
        var settings = SettingsStore.Import(
            "{\"pattern\":\"figure8\",\"interval\":0,\"distance\":110,\"speed\":75,\"auto_start\":true,\"key_mode\":\"Shift Key\"}");

        Assert.Equal(MotionPattern.FigureEight, settings.Session.Pattern);
        Assert.Equal(0, settings.Session.IntervalSeconds);
        Assert.Equal(110, settings.Session.Distance);
        Assert.Equal(KeyPulse.None, settings.Session.KeyboardPulse);
        Assert.False(settings.LaunchAtLogin);
    }

    [Fact]
    public void SaveAndLoad_RecoversCleanlyFromCorruptPrimaryViaBackup()
    {
        string folder = Path.Combine(Path.GetTempPath(), "PulseJigglerTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "settings.json");
            var store = new SettingsStore(path);
            store.Save(new AppSettings { Theme = "Dark" });
            store.Save(new AppSettings { Theme = "Light" });
            Assert.Equal("Light", store.Load().Theme);

            File.WriteAllText(path, "corrupt json <<<");
            Assert.Equal("Dark", store.Load().Theme);
            Assert.NotNull(store.RecoveryMessage);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void PrepareImport_DisablesSchedulesAndAutostart()
    {
        var incoming = new AppSettings
        {
            Schedules = [new ScheduleRule { Enabled = true }],
            LaunchAtLogin = true
        };
        var sanitized = SettingsValidation.PrepareImport(incoming);
        Assert.False(sanitized.Schedules.Single().Enabled);
        Assert.False(sanitized.LaunchAtLogin);
    }

    [Fact]
    public void AppSettings_DefaultsUpdateChecksToOfflineAndRoundtripsOptIn()
    {
        var initial = new AppSettings();
        Assert.False(initial.CheckForUpdatesOnStartup);

        string folder = Path.Combine(Path.GetTempPath(), "PulseJigglerTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "settings.json");
            var store = new SettingsStore(path);
            store.Save(initial with
            {
                CheckForUpdatesOnStartup = true
            });
            Assert.True(store.Load().CheckForUpdatesOnStartup);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Theory]
    [InlineData("System", true)]
    [InlineData("Obsidian", true)]
    [InlineData("Aurora", true)]
    [InlineData("OLED", true)]
    [InlineData("Daylight", true)]
    [InlineData("Dark", true)]
    [InlineData("Light", true)]
    [InlineData("NeonInvalid", false)]
    public void SettingsValidation_AcceptsAllSupportedThemePalettes(string themeName, bool valid)
    {
        var settings = new AppSettings { Theme = themeName };
        if (valid)
        {
            SettingsValidation.Validate(settings);
        }
        else
        {
            Assert.Throws<ArgumentException>(() => SettingsValidation.Validate(settings));
        }
    }
}
