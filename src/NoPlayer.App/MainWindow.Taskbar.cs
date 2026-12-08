using System.Reflection;
using Avalonia.Platform;

namespace NoPlayer.App;

public partial class MainWindow
{
    partial void InitializeTaskbarIcons()
    {
        if (!OperatingSystem.IsWindows() || Assembly.GetEntryAssembly()?.GetName().Name != "NoPlayer")
            return;
        Opened += (_, _) => UpdateTaskbarIcon();
        PropertyChanged += (_, change) =>
        {
            if (change.Property == IconProperty)
                UpdateTaskbarIcon();
        };
    }

    private void UpdateTaskbarIcon()
    {
        if (this.TryGetPlatformHandle() is not { HandleDescriptor: "HWND", Handle: var handle } || handle == IntPtr.Zero)
            return;
        using var icon = AssetLoader.Open(AppIcons.Assets.GetUri(IconStyle));
        NoShellIcons.SetWindowIcon(handle, "NoPlayer", icon);
    }
}
