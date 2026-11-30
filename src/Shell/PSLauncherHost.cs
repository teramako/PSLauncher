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

    public override Version Version { get; } = new Version(0, 0, 1);

    public override Guid InstanceId { get; } = Guid.NewGuid();

    public override PSHostUserInterface UI { get; }

    public override CultureInfo CurrentCulture => CultureInfo.InvariantCulture;

    public override CultureInfo CurrentUICulture => CultureInfo.InstalledUICulture;

    public override void EnterNestedPrompt()
    {
        throw new NotImplementedException();
    }

    public override void ExitNestedPrompt()
    {
        throw new NotImplementedException();
    }

    public override void NotifyBeginApplication()
    {
        throw new NotImplementedException();
    }

    public override void NotifyEndApplication()
    {
        throw new NotImplementedException();
    }

    public override void SetShouldExit(int exitCode)
    {
        throw new NotImplementedException();
    }
}
