using System.Diagnostics;
using System.Management.Automation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;

namespace PSLauncher.Views;

public partial class VirtualTerminal
{

    internal class CommandPrompt : IDisposable
    {
        public CommandBox CommandBox { get; }
        public TextBlock Prompt { get; } = new();
        public int Level {
            get;
            private set
            {
                if (field != value)
                {
                    field = value;
                    Prompt.Text = new string('>', value + 1);
                }
            }
        }

        public readonly BlockUIContainer Block;

        public TaskCompletionSource<RoutedEventArgs>? Completion { get; set; }

        public string CommandLineText { get; private set; } = string.Empty;

        private CancellationTokenRegistration? _registration;

        public CommandPrompt()
        {
            Grid grid = new()
            {
                ColumnDefinitions = {
                    new(){ Width = GridLength.Auto },
                    new(){ Width = new GridLength(1, GridUnitType.Star) }
                },
            };
            RowDefinition rowDefinition = new();
            grid.RowDefinitions.Add(rowDefinition);

            Grid.SetColumn(Prompt, 0);
            Grid.SetRow(Prompt, 0);
            grid.Children.Add(Prompt);

            CommandBox = new();
            Grid.SetColumn(CommandBox, 1);
            Grid.SetRow(CommandBox, 0);
            grid.Children.Add(CommandBox);

            Block = new(grid) { Tag = "CommandPromptUI" };
            CommandBox.CommandExecuteRequested += OnCommandExecuteRequested;
            CommandBox.CommandCompletionReqested += OnCommandCompletionRequested;
        }
        public void Init(int nestedLevel, TaskCompletionSource<RoutedEventArgs> tcs, CancellationToken cancellationToken)
        {
            Level = nestedLevel;
            Completion = tcs;
            if (_registration is not null)
            {
                _registration?.Unregister();
                _registration?.Dispose();
            }
            _registration = cancellationToken.Register(() =>
            {
                Debug.Print($"[CommandPrompt] Canceled: {_registration?.Token}");
                Completion?.TrySetCanceled(cancellationToken);
                Reset();
            });
        }
        private void Reset()
        {
            Completion = null;
            if (_registration is not null)
            {
                _registration?.Unregister();
                _registration?.Dispose();
                _registration = null;
            }
        }
        private void OnCommandExecuteRequested(object? sender, CommandExecuteRequestedEventArgs e)
        {
            if (!string.IsNullOrEmpty(e.CommandLine))
            {
                CommandLineText = e.CommandLine;
                Completion?.TrySetResult(e);
                Reset();
            }
        }
        private void OnCommandCompletionRequested(object? sender, CommandCompletionRequestedEventArgs e)
        {
            Completion?.TrySetResult(e);
            Reset();
        }

        public void Dispose()
        {
            Reset();
            CommandBox.CommandExecuteRequested -= OnCommandExecuteRequested;
            CommandBox.CommandCompletionReqested -= OnCommandCompletionRequested;
            Debug.Print("[CommandPrompt] Disposed");
        }
    }

    private CommandPrompt? _commandPrompt;

    internal Task<RoutedEventArgs> CommandPromptAsync(int nestedLevel)
    {
        var tcs = new TaskCompletionSource<RoutedEventArgs>();

        _commandPrompt ??= new CommandPrompt();
        _commandPrompt.Init(nestedLevel, tcs, CancellationToken);

        if (DocumentRoot.Blocks.LastBlock != _commandPrompt.Block)
        {
            DocumentRoot.Blocks.Add(_commandPrompt.Block);
        }
        FocusLater(_commandPrompt.CommandBox.RootBox);

        return tcs.Task;
    }
    internal void OutputPrompt()
    {
        if (_commandPrompt is null)
            return;

        WriteCommandLine(_commandPrompt.Prompt.Text, WpfUtils.GetDocumentRange(_commandPrompt.CommandBox.RootBox));

        _commandPrompt.CommandBox.ClearCommandBox();
        DocumentRoot.Blocks.Remove(_commandPrompt.Block);
        DocumentRoot.Focus();
    }

    internal void ClearCommandPrompt()
    {
        if (_commandPrompt is null)
            return;

        DocumentRoot.Blocks.Remove(_commandPrompt.Block);
        _commandPrompt.Dispose();
        _commandPrompt = null;
    }

    internal PowerShell? NestedShell { get; set; }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (NestedShell is null)
            return;

        Debug.Print($"[VirtualTerminal] OnPreviewKeyDown: {e.Key} , {Keyboard.Modifiers}");
        switch (e.Key)
        {
            case Key.C when Keyboard.Modifiers == ModifierKeys.Control:
                e.Handled = true;
                _ = NestedShell.StopAsync(null, null);
                break;
        }
    }
}
