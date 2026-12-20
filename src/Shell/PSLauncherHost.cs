using PSLauncher.Views;
using System.Diagnostics;
using System.Globalization;
using System.Management.Automation;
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

    private int _nestedPromptLevel;

    public override void EnterNestedPrompt()
    {
        _nestedPromptLevel++;
#if DEBUG
        Debug.Print($"[Host] EnterNestedPrompt Level = {_nestedPromptLevel}");
#endif
        var currentLevel = _nestedPromptLevel;
        using var powershell = PowerShellRunner.Main.GetNestedShell();

        while (_nestedPromptLevel > 0)
        {
            try
            {
                var requestTask = _win.Dispatcher.Invoke(() => _win.VirtualTerminal.CommandPromptAsync(_nestedPromptLevel));
                var eventArgs = requestTask.GetAwaiter().GetResult();

                switch (eventArgs)
                {
                    case CommandExecuteRequestedEventArgs execEventArgs:
                        _win.Dispatcher.Invoke(_win.VirtualTerminal.OutputPrompt);
                        try
                        {
                            _win.VirtualTerminal.NestedShell = powershell;
#if DEBUG
                            Debug.Print($"[Host] Execute: {new string('>', currentLevel + 1)} {execEventArgs.CommandLine}");
#endif
                            var results = powershell.AddScript(execEventArgs.CommandLine)
                                                    .Invoke();
#if DEBUG
                            Debug.Print($"[Host] Result.Count: {results.Count}, State: {powershell.InvocationStateInfo.State}");
#endif
                            if (results.Count == 0)
                                break;

                            _win.Dispatcher.Invoke(() => _win.VirtualTerminal.WritePSResult(results));
                        }
                        catch (Exception ex)
                        {
#if DEBUG
                            Debug.Print($"{ex}");
#endif
                            UI.WriteErrorLine($"{ex}");
                        }
                        finally
                        {
                            _win.VirtualTerminal.NestedShell = null;
                            powershell.Commands.Clear();
                            powershell.Streams.ClearStreams();
                        }
                        break;
                    case CommandCompletionRequestedEventArgs completionEventArgs:
                        var commandCompletion = CompletionWindow.GetCompletions(powershell,
                                                                                completionEventArgs.CommandLine,
                                                                                completionEventArgs.CursorPosition,
                                                                                completionEventArgs.CurorOffset);
                        _win.Dispatcher.Invoke(() =>
                            completionEventArgs.CommandBox.HandleCompletion(commandCompletion, completionEventArgs.AutoAcceptSingleMatch));
                        break;
                }

                if (_nestedPromptLevel < currentLevel)
                {
                    break;
                }
            }
            catch (OperationCanceledException canceledException)
            {
                _nestedPromptLevel = 0;
                _win.Dispatcher.Invoke(_win.VirtualTerminal.ClearCommandPrompt);
                throw new PipelineStoppedException("Prompt was canceled", canceledException);
            }
        }

        _win.Dispatcher.Invoke(_win.VirtualTerminal.ClearCommandPrompt);
#if DEBUG
        Debug.Print($"[Host] Exit NestedPrompt");
#endif
    }

    public override void ExitNestedPrompt()
    {
        _nestedPromptLevel--;
#if DEBUG
        Debug.Print($"[Host] ExitNestedPrompt Level = {_nestedPromptLevel}");
#endif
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
