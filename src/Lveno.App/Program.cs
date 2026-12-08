using Avalonia;

namespace Lveno.App;

internal static class Program
{
    // Held for the life of the app: a second copy can't take it, so it quits instead of running twice.
    private static FileStream? _singleInstance;

    [STAThread]
    public static void Main(string[] args)
    {
        // macOS keeps freed big memory blocks (a closed window's pixel buffers, ~40 MB) cached unless this
        // is set before the process starts, so start once more with it. The driver inherits it too.
        if (OperatingSystem.IsMacOS() && Environment.GetEnvironmentVariable("MallocLargeCache") != "0"
            && Environment.ProcessPath is { } self)
        {
            var again = new System.Diagnostics.ProcessStartInfo(self) { UseShellExecute = false };
            foreach (var arg in args) again.ArgumentList.Add(arg);
            again.Environment["MallocLargeCache"] = "0";
            if (System.Diagnostics.Process.Start(again) != null) return;
        }

        try
        {
            Directory.CreateDirectory(Services.DriverService.AppDataDirectory);
            _singleInstance = new FileStream(Path.Combine(Services.DriverService.AppDataDirectory, "app.lock"),
                FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            Console.Error.WriteLine("InkDot is already running.");
            return;
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>
    /// Starts a fresh copy in the menu bar and quits this one. A window leaves its code loaded for good,
    /// so this is how InkDot gets back to its small menu bar size. The driver keeps running throughout.
    /// </summary>
    public static void RestartQuietly()
    {
        if (Environment.ProcessPath is not { } self) return;
        _singleInstance?.Dispose(); // let the new copy take the lock
        _singleInstance = null;
        var again = new System.Diagnostics.ProcessStartInfo(self) { UseShellExecute = false, ArgumentList = { "--background" } };
        if (System.Diagnostics.Process.Start(again) is null) return;
        (Avalonia.Application.Current?.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.Shutdown();
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .With(new MacOSPlatformOptions { ShowInDock = true })
            // CPU drawing: the GPU renderer keeps ~100 MB of graphics caches for the life of the app.
            .With(new AvaloniaNativePlatformOptions { RenderingMode = [AvaloniaNativeRenderingMode.Software] })
            .LogToTrace();
}
