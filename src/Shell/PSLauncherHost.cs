using System.Diagnostics;
using System.Globalization;
using System.Management.Automation.Host;

namespace PSLauncher.Shell;

internal class PSLauncherHost : PSHost
{
    internal PSLauncherHost(App app)
    {
        _win = (MainWindow)app.MainWindow;
        UI = new PSLauncherInternalHost(_win);
    }
    private readonly MainWindow _win;
    public override string Name { get; } = "PSLauncher Host";

    public override Version Version { get; } = new Version(1, 0, 0);

    public override Guid InstanceId { get; } = Guid.NewGuid();

    public override PSHostUserInterface UI { get; }

    public override CultureInfo CurrentCulture => CultureInfo.CurrentCulture;

    public override CultureInfo CurrentUICulture => CultureInfo.CurrentUICulture;

    public override void EnterNestedPrompt()
    {
        throw new NotSupportedException("Nested PowerShell prompts are not supported.");
    }

    public override void ExitNestedPrompt()
    {
        throw new NotSupportedException("Nested PowerShell prompts are not supported.");
    }

    public override void NotifyBeginApplication()
    {
#if DEBUG
        Debug.Print("[Host] NottifyBeginApplication");
#endif
        // Do nothing
    }

    public override void NotifyEndApplication()
    {
#if DEBUG
        Debug.Print("[Host] NottifyEndApplication");
#endif
        // Do nothing
    }

    public override void SetShouldExit(int exitCode)
    {
#if DEBUG
        Debug.Print($"[Host] SetShouldExit({exitCode})");
#endif
        // Do nothing
    }
}
