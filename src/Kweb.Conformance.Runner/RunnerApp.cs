using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;

namespace Kweb.Conformance.Runner;

/// <summary>Headless Avalonia application with the real Skia renderer.</summary>
internal sealed class RunnerApp : Application
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<RunnerApp>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    public override void Initialize() => Styles.Add(new FluentTheme());
}
