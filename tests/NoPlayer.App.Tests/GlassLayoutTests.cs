using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using No.Appearance;
using No.AppUpdates;
using No.AppUpdates.Tests;
using Xunit;

namespace NoPlayer.App.Tests;

public sealed partial class MainWindowTests
{
    [AvaloniaTheory]
    [InlineData(480, 320, false)]
    [InlineData(480, 320, true)]
    [InlineData(1040, 680, true)]
    public void GlassModesKeepUpdatesAndExpandedSettingsInsideTheWindow(int width, int height, bool glass)
    {
        var directory = System.IO.Directory.CreateTempSubdirectory("NoPlayer-glass-layout-");
        try
        {
            var settings = new BackdropSettingsFile(Path.Combine(directory.FullName, "settings.json"));
            Assert.True(settings.SaveIntensity(glass ? 100 : 0));
            var updates = new UpdatesWindowTests.FakeUpdates(new UpdateSnapshot
            {
                Phase = UpdatePhase.Current, CurrentVersion = "0.2.0", CanCheck = true
            });
            using var session = new WindowSession(backdropSettings: settings, updates: updates);
            var window = session.Window;
            window.Width = width;
            window.Height = height;
            window.OpenFiles([session.CreateFile("A short film.mp4"), session.CreateFile("Another film.mp4")]);
            Flush();
            OpenSettings(window);
            Click(Control<ToggleButton>(window, "AdvancedButton"));
            Assert.Equal(glass, window.Backdrop.Preferred);
            Assert.Equal(glass ? 100 : 0, settings.LoadIntensity());
            Assert.False(window.Backdrop.IsActive); // This renderer has no system backdrop.
            foreach (var name in new[] { "OpenButton", "SettingsButton" })
            {
                var button = Control<Button>(window, name);
                Assert.True(button.CornerRadius.TopLeft >= button.Bounds.Height / 2,
                    $"{name} should keep its capsule shape in either material.");
            }
            var surface = TopLevel.GetTopLevel(Control<RadioButton>(window, "GlassModeChoice"));
            Assert.NotNull(surface);
            foreach (var name in new[]
                     { "NormalModeChoice", "GlassModeChoice", "UpdatesButton",
                         "AdvancedButton", "IconSimpleChoice", "IconDotChoice", "IconPixelChoice" })
            {
                var control = Control<Control>(window, name);
                Assert.True(control.IsEffectivelyVisible, name);
                var position = control.TranslatePoint(default, surface);
                Assert.NotNull(position);
                Assert.True(new Rect(surface.ClientSize).Inflate(0.5).Contains(
                    new Rect(position.Value, control.Bounds.Size)), $"{name} leaves the settings surface.");
            }
            SaveScreenshot(surface, $"settings-{(glass ? "glass" : "normal")}-{width}-{height}");
            Assert.IsType<Flyout>(Control<Button>(window, "SettingsButton").Flyout).Hide();
            Flush();
            SaveScreenshot(window, $"panes-{(glass ? "glass" : "normal")}-{width}-{height}");
        }
        finally { directory.Delete(recursive: true); }
    }
}
