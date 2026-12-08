using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Presenters;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using No.Appearance;
using NoPlayer.Core;
using Xunit;

namespace NoPlayer.App.Tests;

public sealed class GlassMaterialTests
{
    [AvaloniaFact]
    public void PlaybackOrderHasAVisibleSelectedShapeWithoutHover()
    {
        var directory = Path.Combine(Path.GetTempPath(), "NoPlayer order state " + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var window = new MainWindow(new FakePlayerEngine(),
            new PlaybackHistory(Path.Combine(directory, "history.json")), backdropPolicy: new Policy());
        try
        {
            window.RequestedThemeVariant = ThemeVariant.Dark;
            window.Show();
            window.FindControl<ToggleButton>("PlaylistButton")!
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            foreach (var strength in new[] { 0, 100 })
            {
                window.Backdrop.Preferred = strength != 0;
                if (strength != 0)
                    typeof(TopLevel).GetMethod("HandleTransparencyLevelChanged",
                        BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(window, [WindowTransparencyLevel.AcrylicBlur]);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                foreach (var name in new[] { "ShuffleButton", "RepeatButton" })
                {
                    var button = window.FindControl<ToggleButton>(name)!;
                    var presenter = Assert.Single(button.GetVisualDescendants().OfType<ContentPresenter>(),
                        control => control.Name == "PART_ContentPresenter");
                    Assert.True(button.IsVisible);
                    Assert.False(button.IsChecked == true);
                    var resting = Assert.IsAssignableFrom<ISolidColorBrush>(presenter.Background);
                    Assert.Equal(0, resting.Color.A * resting.Opacity);
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Dispatcher.UIThread.RunJobs();
                    Assert.True(button.IsChecked == true);
                    Assert.False(button.IsPointerOver);
                    var selected = Assert.IsAssignableFrom<ISolidColorBrush>(presenter.Background);
                    Assert.True(selected.Color.A * selected.Opacity > 0,
                        $"{name}, {strength}% glass: an enabled playback mode needs a visible selected shape, not only a hue change.");
                    // Repeat moves through All and One before Off; Shuffle is simply On and Off.
                    if (name == "RepeatButton")
                        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Dispatcher.UIThread.RunJobs();
                    Assert.False(button.IsChecked == true);
                    resting = Assert.IsAssignableFrom<ISolidColorBrush>(presenter.Background);
                    Assert.Equal(0, resting.Color.A * resting.Opacity);
                }
            }
        }
        finally
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
            Directory.Delete(directory, recursive: true);
        }
    }

    [AvaloniaFact]
    public void MediaTracksRemainVisibleOverBrightAndDarkDesktops()
    {
        var directory = Path.Combine(Path.GetTempPath(), "NoPlayer glass tracks " + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var policy = new Policy();
        var engine = new FakePlayerEngine();
        var window = new MainWindow(engine, new PlaybackHistory(Path.Combine(directory, "history.json")),
            backdropPolicy: policy);
        try
        {
            window.RequestedThemeVariant = ThemeVariant.Dark;
            window.Show();
            var path = Path.Combine(directory, "sample.mp4");
            File.WriteAllText(path, "The injected player does not decode this file.");
            window.OpenFiles([path]);
            engine.Update(engine.Snapshot with
            {
                IsPlaying = true, DurationMs = 120_000, PositionMs = 30_000, Volume = 25
            });
            window.Backdrop.Preferred = false;
            Dispatcher.UIThread.RunJobs();
            var sliders = new[] { window.FindControl<Slider>("SeekSlider")!, window.FindControl<Slider>("VolumeSlider")! };
            Color TrackColor(Slider slider)
            {
                Assert.True(slider.IsEnabled);
                var increase = Assert.Single(slider.GetVisualDescendants().OfType<RepeatButton>(),
                    control => control.Name == "PART_IncreaseButton");
                var track = Assert.Single(increase.GetVisualDescendants().OfType<Border>(),
                    control => control.Name == "TrackBackground");
                return Assert.IsAssignableFrom<ISolidColorBrush>(track.Background).Color;
            }
            var original = sliders.Select(TrackColor).ToArray();
            Thumb PositionMarker(Slider slider) => Assert.Single(slider.GetVisualDescendants().OfType<Thumb>());
            var originalMarkerOpacity = sliders.Select(slider => PositionMarker(slider).Opacity).ToArray();
            foreach (var strength in new[] { 100 })
            {
                window.Backdrop.Preferred = strength != 0;
                var callback = typeof(TopLevel).GetMethod("HandleTransparencyLevelChanged",
                    BindingFlags.Instance | BindingFlags.NonPublic)!;
                callback.Invoke(window, [WindowTransparencyLevel.AcrylicBlur]);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.True(window.Backdrop.IsActive);
                foreach (var slider in sliders)
                {
                    var marker = PositionMarker(slider);
                    Assert.Equal(1, marker.Opacity);
                    var track = slider.GetVisualDescendants().OfType<Border>()
                        .First(control => control.Name == "TrackBackground");
                    Assert.True(marker.Bounds.Height >= track.Bounds.Height + 4,
                        "The position marker should extend beyond the rail without hover or focus.");
                }
                foreach (var desktop in new[] { Colors.Black, Colors.White })
                {
                    var background = Over(Solid(window, "GlassBaseBrush"), desktop);
                    foreach (var slider in sliders)
                    {
                        Legible(Over(TrackColor(slider), background), background, 3, slider.Name + " unplayed track");
                        var marker = Assert.IsAssignableFrom<ISolidColorBrush>(PositionMarker(slider).Background).Color;
                        Legible(Over(marker, background), background, 3, slider.Name + " position");
                    }
                }
            }
            policy.Availability = BackdropAvailability.TransparencyOff;
            window.Backdrop.Refresh();
            Dispatcher.UIThread.RunJobs();
            Assert.False(window.Backdrop.IsActive);
            Assert.Equal(original, sliders.Select(TrackColor));
            Assert.Equal(originalMarkerOpacity, sliders.Select(slider => PositionMarker(slider).Opacity));
        }
        finally
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
            Directory.Delete(directory, recursive: true);
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void GlassModeKeepsItsThemeToneAndReadableControlsOverContrastingDesktops(bool dark)
    {
        var policy = new Policy();
        var window = new Window
        {
            Width = 400, Height = 300, RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light
        };
        var backdrop = WindowBackdrop.Attach(window, "SurfaceBaseBrush", null, policy);
        try
        {
            window.Show();
            backdrop.Preferred = false;
            Dispatcher.UIThread.RunJobs();
            Assert.False(backdrop.IsActive);
            Assert.Equal(255, Assert.IsAssignableFrom<ISolidColorBrush>(window.Background).Color.A);
            Assert.False(window.Resources.ContainsKey("GlassBaseBrush"));
            backdrop.Preferred = true;
            // Exercise resource selection; the headless renderer cannot provide native blur.
            typeof(TopLevel).GetMethod("HandleTransparencyLevelChanged",
                BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(window, [WindowTransparencyLevel.AcrylicBlur]);
            Dispatcher.UIThread.RunJobs();
            Assert.True(backdrop.IsActive);
            var surface = Solid(window, "GlassBaseBrush");
            Assert.InRange(surface.A, 1, 254);
            Assert.Equal(surface, Assert.IsAssignableFrom<ISolidColorBrush>(window.Background).Color);
            var primary = Solid(window, "TextPrimaryBrush");
            foreach (var desktop in new[] { Colors.Black, Colors.White, Color.Parse("#808080"),
                         Colors.Red, Colors.Lime, Colors.Blue, Colors.Yellow, Colors.Cyan, Colors.Magenta })
            {
                var ground = Over(surface, desktop);
                if (dark)
                    Assert.True(Luminance(ground) <= 0.033,
                        $"The dark window became a grey veil over {desktop}: {ground}.");
                else
                    Assert.True(Luminance(ground) >= 0.658,
                        $"The light window became grey over {desktop}: {ground}.");
                Legible(primary, ground, 4.5, "primary text");
                Legible(Solid(window, "ChromeSecondaryBrush"), ground, 4.5, "secondary controls");
                Legible(Solid(window, "TextSecondaryBrush"), ground, 4.5, "secondary content");
                Legible(Solid(window, "TextTertiaryBrush"), ground, 4.5, "inactive window title");
                Legible(Solid(window, "GlassAccentBrush"), ground, 4.5, "accent text");
                Legible(Solid(window, "DangerBrush"), ground, 3, "error icon");
                Legible(Solid(window, "SuccessBrush"), ground, 3, "success icon");
                Legible(Solid(window, "DangerBrush"), Solid(window, "SurfaceBaseBrush"), 4.5, "overlay error text");
                var selection = Over(Solid(window, "SelectionBrush"), ground);
                Legible(primary, selection, 4.5, "selected row text");
                Legible(Solid(window, "GlassAccentBrush"), selection, 3, "selected row icon");
                foreach (var key in new[] { "FillHoverBrush", "FillPressedBrush" })
                {
                    var control = Over(Solid(window, key), ground);
                    Legible(primary, control, 4.5, key + " text");
                    Legible(Solid(window, "GlassAccentBrush"), control, 3, key + " selected icon");
                }
                var input = Over(Solid(window, "ControlFillBrush"), ground);
                Legible(primary, input, 4.5, "input text");
                Legible(Solid(window, "ChromeSecondaryBrush"), input, 4.5, "input placeholder");
            }
            policy.Availability = BackdropAvailability.TransparencyOff;
            backdrop.Refresh();
            Assert.False(backdrop.IsActive);
            Assert.Equal(255, Assert.IsAssignableFrom<ISolidColorBrush>(window.Background).Color.A);
            foreach (var key in new[] { "GlassBaseBrush", "ChromeSecondaryBrush", "TextSecondaryBrush",
                         "TextTertiaryBrush", "GlassAccentBrush", "DangerBrush", "SuccessBrush" })
                Assert.False(window.Resources.ContainsKey(key), $"A glass override remained after fallback: {key}");
        }
        finally { window.Close(); }
    }

    private static Color Solid(Window window, string key)
    {
        if (!window.Resources.TryGetResource(key, window.ActualThemeVariant, out var value))
            Assert.True(Application.Current!.TryGetResource(key, window.ActualThemeVariant, out value), key);
        var brush = Assert.IsAssignableFrom<ISolidColorBrush>(value);
        var color = brush.Color;
        return Color.FromArgb((byte)Math.Round(color.A * brush.Opacity), color.R, color.G, color.B);
    }

    private static Color Over(Color color, Color background)
    {
        var alpha = color.A / 255.0;
        byte Mix(byte first, byte second) => (byte)Math.Round(first * alpha + second * (1 - alpha));
        return Color.FromRgb(Mix(color.R, background.R), Mix(color.G, background.G), Mix(color.B, background.B));
    }

    private static double Luminance(Color color)
    {
        static double Linear(byte channel)
        {
            var value = channel / 255.0;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
    }

    private static void Legible(Color foreground, Color background, double minimum, string area)
    {
        var first = Luminance(foreground);
        var second = Luminance(background);
        var ratio = (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);
        Assert.True(ratio >= minimum, $"{area}: {foreground} over {background} is {ratio:F3}:1.");
    }

    private sealed class Policy : IBackdropPolicy
    {
        public BackdropAvailability Availability { get; set; } = BackdropAvailability.Available;
        public BackdropAvailability Read(TopLevel topLevel) => Availability;
    }
}
