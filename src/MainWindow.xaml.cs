using PSLauncher.Shell;
using PSLauncher.Views;
using System.ComponentModel;
using System.Management.Automation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace PSLauncher;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        MainCommandBox.Focus();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = true;
        CommandBox.CloseCompletionWindow();
        Hide();
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        MainCommandBox.Focus();
        InitLocationBox();
    }

    private void Window_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            if (CommandBox.IsCompletionWindowVisible)
            {
                CommandBox.SharedCompletionWindow.Hide();
            }
            DragMove();
        }
    }

    private void StopExcution(object sender, RoutedEventArgs e)
    {
        if (ExecutionStatus.IsRunning
            && psExectionStopSource is { IsCancellationRequested: false })
        {
            e.Handled = true;
            if (VirtualTerminal.NestedShell is { InvocationStateInfo.State: PSInvocationState.Running } nestedShell)
            {
                _ = nestedShell.StopAsync(null, null);
                return;
            }
            psExectionStopSource.Cancel();
        }
    }

    private void CanStopExecution(object sender, CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = ExecutionStatus.IsRunning;
    }

    private CancellationTokenSource? psExectionStopSource;

    private async Task<bool> ExecuteScript(string script, CommandBox commandBox)
    {
        var runner = PowerShellRunner.Main;
        if (runner.IsRunning)
            return false;

        if (string.IsNullOrWhiteSpace(script))
        {
            return false;
        }

        bool isSuccess = false;

        runner.OnOutput += OnOutput;

        StreamStatusPanel.ClearStreams();

        psExectionStopSource = new();
        VirtualTerminal.Init(psExectionStopSource.Token);
        VirtualTerminal.WriteCommandLine(">", commandBox.GetDocumentRange());
#if DEBUG
        Debug.Print($"[ExecutionScript] > {script}");
#endif

        using (psExectionStopSource)
        {
            try
            {
                PSDataCollection<PSObject> psResults;
                try
                {
                    ExecutionStatus.Start();
                    psResults = await runner.InvokeAsync(script, cancellationToken: psExectionStopSource.Token);
                }
                finally
                {
                    ExecutionStatus.Stop();
                }

                VirtualTerminal.WritePSResult(psResults);
                isSuccess = true;
            }
            catch (PipelineStoppedException stoppedException)
            {
                ExecutionStatus.TooltipText = stoppedException.Message;
            }
            catch (ParseException parseException)
            {
                ExecutionStatus.TooltipText = parseException.Message;
            }
            catch (Exception ex)
            {
                VirtualTerminal.Write(ConsoleColor.Red, (ConsoleColor)(-1), $"{ex}", true);
            }
            finally
            {
                runner.OnOutput -= OnOutput;
                UpdateStatus();
                ClearProgressBox();
                // Keep interactive output visible until the next command starts.
                // VirtualTerminal.Clear();
            }
            return isSuccess;
        }

        void OnOutput(object? sender, PSOutputEventArgs e)
        {
            StreamStatusPanel.Dispatcher.InvokeAsync(() => StreamStatusPanel.AddRecord(e.Record), DispatcherPriority.Background);
        }
    }

    private void UpdateStatus()
    {
        var cwd = RunspaceManager.MainRunspace.SessionStateProxy.Path.CurrentLocation.Path;
        PushLocation(cwd);
#if DEBUG
        Debug.Print($"[UpdateStatus] Location   : {cwd}");
#endif
    }

    private void ExitApplication(object sender, ExecutedRoutedEventArgs e)
    {
        Application.Current.Shutdown(0);
    }

    private void HideWindow(object sender, ExecutedRoutedEventArgs e)
    {
        Hide();
    }

    private async void OnCommandExecuteRequested(object sender, CommandExecuteRequestedEventArgs e)
    {
        var commandBox = e.CommandBox;
        var commandLine = e.CommandLine;
        if (await ExecuteScript(commandLine, commandBox))
        {
            commandBox.History.Add(commandLine, e.StartTime);
            commandBox.ClearCommandBox();
        }
        commandBox.History.ResetIndex();
    }

    /// <summary>
    /// Starts the completion process asynchronously by retrieving possible completions
    /// and displaying them in a completion window if necessary.
    /// </summary>
    /// <remarks>
    /// This method is <c>async void</c> because it is intended to be called from UI events
    /// and does not need to return a task.
    /// </remarks>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private async void OnCommandCompletionRequested(object sender, CommandCompletionRequestedEventArgs e)
    {
        CommandCompletion? commandCompletion = await CompletionWindow.GetCompletionsAsync(e.CommandLine, e.CursorPosition, e.CurorOffset);
        e.CommandBox.HandleCompletion(commandCompletion, e.AutoAcceptSingleMatch);
    }

    private async void OnCommandCancelRequested(object sender, RoutedEventArgs e)
    {
        var commandBox = (CommandBox)e.Source;
        if (PowerShellRunner.Main.IsRunning)
        {
            // Ctrl+C always stops a running command,
            // even when text is selected.
            e.Handled = true;
            StopExcution(sender, e);
        }
        else if (!commandBox.Selection.IsEmpty)
        {
            // Handle the default Ctrl-C key event for the RichTextBox
            // (this will likely copy the selected text)
            e.Handled = false;
            return;
        }
        else
        {
            e.Handled = true;
            commandBox.ClearCommandBox();
            commandBox.History.ResetIndex();
        }
    }
}
