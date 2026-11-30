using PSLauncher.Models;
using PSLauncher.Shell;
using System.Management.Automation.Language;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace PSLauncher;

public partial class MainWindow
{
    private void InitCommandBox()
    {
        TextCompositionManager.AddPreviewTextInputStartHandler(CommandBox, CommandBox_TextCompositionStarted);
        TextCompositionManager.AddPreviewTextInputHandler(CommandBox, CommandBox_TextCompositionEnded);
        DataObject.AddPastingHandler(CommandBox, CommandBox_Paste);
    }

    public CommandHistory History => field ??= new();

    /// <summary>
    /// IME conversion status for <seealso cref="CommandBox"/>
    /// </summary>
    public bool ImeComposing { get; private set; }

    /// <summary>
    /// Handler for the <seealso cref="CommandBox"/>'s IME conversion start event
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    /// <see cref="TextCompositionEventHandler"/>
    private void CommandBox_TextCompositionStarted(object sender, TextCompositionEventArgs e)
    {
        ImeComposing = true;
    }
    /// <summary>
    /// Handler for the <seealso cref="CommandBox"/>'s IME conversion completion event
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    /// <see cref="TextCompositionEventHandler"/>
    private void CommandBox_TextCompositionEnded(object sender, TextCompositionEventArgs e)
    {
        ImeComposing = false;
    }

    /// <summary>
    /// Pastes Unicode text from the data object into the command box selection.
    /// </summary>
    /// <param name="sender">The source of the paste event.</param>
    /// <param name="e">The data object paste event arguments.</param>
    /// <see cref="DataObject.AddPastingHandler"/>
    private static void CommandBox_Paste(object sender, DataObjectPastingEventArgs e)
    {
        if (!e.DataObject.GetDataPresent(DataFormats.UnicodeText))
        {
            e.CancelCommand();
            return;
        }
        var text = e.DataObject.GetData(DataFormats.UnicodeText) as string ?? string.Empty;
        e.CancelCommand();
        ((RichTextBox)sender).Selection.Text = text;
    }

    private async void CommandBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (ImeComposing)
        {
            // Skip processing while IME input is active
            return;
        }
        if (IsCompletionWindowVisible)
        {
            if (_completionWindow.TryOnKeyDown(e))
            {
                e.Handled = true;
                return;
            }
        }
        switch (e.Key)
        {
            case Key.Enter:
                if (Keyboard.Modifiers is ModifierKeys.Shift)
                {
                    return;
                }
                e.Handled = true;
                var timestamp = DateTime.UtcNow;
                string script = GetCommandLineText();
                if (await ExecuteScript(script))
                {
                    History.Add(script, timestamp);
                    ClearCommandBox();
                }
                History.ResetIndex();
                break;
            case Key.Escape:
                e.Handled = true;
                Hide();
                break;
            case Key.C when Keyboard.Modifiers is ModifierKeys.Control:
                if (PowerShellRunner.Main.IsRunning)
                {
                    // Ctrl+C always stops a running command,
                    // even when text is selected.
                    e.Handled = true;
                    StopExcution(sender, e);
                }
                else if (!CommandBox.Selection.IsEmpty)
                {
                    // Handle the default Ctrl-C key event for the RichTextBox
                    // (this will likely copy the selected text)
                    e.Handled = false;
                    return;
                }
                else
                {
                    e.Handled = true;
                    ClearCommandBox();
                    History.ResetIndex();
                }
                break;
            case Key.Tab:
                e.Handled = true;
                StartCompletionAsync(autoAcceptSingleMatch: true);
                break;
            case Key.Space when Keyboard.Modifiers is ModifierKeys.Control:
                e.Handled = true;
                StartCompletionAsync(autoAcceptSingleMatch: false);
                break;
            case Key.P when Keyboard.Modifiers is ModifierKeys.Control:
                e.Handled = true;
                if (History.TryGetPrevious(out var previousHistory))
                {
                    ReplaceCommandLine(previousHistory.CommandLine);
                }
                else
                {
                    ClearCommandBox();
                    History.ResetIndex();
                }
                break;
            case Key.N when Keyboard.Modifiers is ModifierKeys.Control:
                e.Handled = true;
                if (History.TryGetNext(out var nextHistory))
                {
                    ReplaceCommandLine(nextHistory.CommandLine);
                }
                else
                {
                    ClearCommandBox();
                    History.ResetIndex();
                }
                break;
        }
    }

    /// <summary>
    /// Gets the command-line text from the command box.
    /// </summary>
    /// <returns>The command-line text, with a leading exclamation mark replaced by the command prefix.</returns>
    private string GetCommandLineText()
    {
        string commandLine = WpfUtils.GetInnerText(CommandBox);
        if (commandLine.StartsWith('!'))
        {
            commandLine = $@"{CommandPrefix} {commandLine[1..]}";
        }
        return commandLine;
    }

    /// <summary>
    /// Clears the command box and moves the caret to the end of the document.
    /// </summary>
    private void ClearCommandBox()
    {
        ChangeCommandBoxDocument(richTextBox =>
        {
            richTextBox.Document.Blocks.Clear();
            richTextBox.CaretPosition = richTextBox.Document.ContentEnd;
        });
    }

    /// <summary>
    /// Replaces the command box text with the specified command line.
    /// </summary>
    /// <remarks>Updating the text raises the TextChanged event.</remarks>
    /// <param name="commandLine">The command line to place in the command box.</param>
    private void ReplaceCommandLine(string commandLine)
    {
        ChangeCommandBoxDocument(richTextBox =>
        {
            _ = new TextRange(richTextBox.Document.ContentStart, richTextBox.Document.ContentEnd)
            {
                Text = commandLine
            };
            HighlightCommandBox(richTextBox);
        });
    }

    /// <summary>
    /// Changes the command box document while preventing recursive document updates.
    /// </summary>
    /// <remarks>The command box document change is enclosed by begin and end change operations.</remarks>
    /// <param name="action">The action that modifies the command box.</param>
    /// <exception cref="InvalidOperationException">Thrown when the method is called recursively.</exception>
    private void ChangeCommandBoxDocument(Action<RichTextBox> action)
    {
        if (_isChangingCommandBoxDocument)
        {
            throw new InvalidOperationException(
                $"{nameof(ChangeCommandBoxDocument)} must not be called recursively.");
        }

        try
        {
            _isChangingCommandBoxDocument = true;
            CommandBox.BeginChange();
            action(CommandBox);
        }
        finally
        {
            CommandBox.EndChange();
            _isChangingCommandBoxDocument = false;
        }
    }
    private bool _isChangingCommandBoxDocument = false;

    /// <summary>
    /// <seealso cref="TextChangedEventHandler"/> of <seealso cref="CommandBox"/>
    /// <para>
    /// Stops or starts <seealso cref="CommandBoxHighlightTimer"/> to highlight PowerShell code
    /// </para>
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void CommandBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isChangingCommandBoxDocument)
            return;

        History.ResetIndex();

        CommandBoxHighlightTimer.Stop();
        CommandBoxHighlightTimer.Start();

        if (IsCompletionWindowVisible)
        {
            _completionWindow.Hide();
        }
    }

    private DispatcherTimer CommandBoxHighlightTimer => field ??= new(TimeSpan.FromMicroseconds(60),
                                                                      DispatcherPriority.Background,
                                                                      Highlight_Tick,
                                                                      CommandBox.Dispatcher);

    /// <summary>
    /// <seealso cref="DispatcherTimer.Tick"/> event handler for <seealso cref="CommandBoxHighlightTimer"/>
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private async void Highlight_Tick(object? sender, EventArgs e)
    {
        CommandBoxHighlightTimer.Stop();
        ChangeCommandBoxDocument(HighlightCommandBox);
    }

    /// <summary>
    /// Highlight the PowerShell code in <seealso cref="CommandBox"/>
    /// </summary>
    private static void HighlightCommandBox(RichTextBox richTextBox)
    {
        var script = WpfUtils.GetInnerText(richTextBox);
        int offset = 0;
        if (script.StartsWith('!'))
        {
            script = $@"{CommandPrefix} {script[1..]}";
            offset = CommandPrefix.Length;
        }
        ResetFormat();
        if (string.IsNullOrWhiteSpace(script))
        {
            return;
        }

        var ast = Parser.ParseInput(script, out var tokens, out var errors);
        Format(tokens);
        if (errors is not null)
        {
            FormatError(errors);
        }

        void ResetFormat()
        {
            var fullRange = new TextRange(richTextBox.Document.ContentStart, richTextBox.Document.ContentEnd);
            fullRange.ApplyPropertyValue(Inline.TextDecorationsProperty, null);
            fullRange.ApplyPropertyValue(TextElement.ForegroundProperty, Brushes.White);
        }
        void Format(IEnumerable<Token> tokens, bool nesting = false)
        {
            foreach (var token in tokens)
            {
                switch (token.Kind)
                {
                    case TokenKind.EndOfInput:
                        return;
                    case TokenKind.Generic:
                    case TokenKind.Identifier:
                        if (token.TokenFlags.HasFlag(TokenFlags.CommandName))
                        {
                            Apply(token, Brushes.Yellow);
                            break;
                        }
                        Apply(token, Brushes.White);
                        break;
                    case TokenKind.Parameter:
                        Apply(token, Brushes.DodgerBlue);
                        break;
                    case TokenKind.Comment:
                        Apply(token, Brushes.Green);
                        break;
                    case TokenKind.StringLiteral:
                        Apply(token, Brushes.LightGreen);
                        break;
                    case TokenKind.StringExpandable:
                        Apply(token, Brushes.LightPink);
                        if (nesting && token is StringExpandableToken expandableToken and { NestedTokens.Count: > 0 })
                        {
                            Format(expandableToken.NestedTokens, nesting);
                        }
                        break;
                    case TokenKind.Variable:
                    case TokenKind.SplattedVariable:
                        Apply(token, Brushes.Cyan);
                        break;
                    default:
                        Apply(token, Brushes.Gray);
                        break;
                }
            }
        }
        void Apply(Token token, SolidColorBrush brush)
        {
            var range = WpfUtils.GetRange(richTextBox, token.Extent.StartOffset - offset, token.Extent.EndOffset - offset);
            range.ApplyPropertyValue(TextElement.ForegroundProperty, brush);
        }
        void FormatError(ParseError[] errors)
        {
            if (errors.Length == 0)
                return;
            var deco = new TextDecoration
            {
                Pen = new Pen(Brushes.Red, 1)
                {
                    DashStyle = DashStyles.Dot
                }
            };
            var decos = new TextDecorationCollection { deco };
            foreach (var err in errors)
            {
                ApplyError(err, decos);
            }
        }
        void ApplyError(ParseError err, TextDecorationCollection decos)
        {
            var range = WpfUtils.GetRange(richTextBox ,err.Extent.StartOffset - offset, err.Extent.EndOffset - offset);
            range.ApplyPropertyValue(Inline.TextDecorationsProperty, decos);
        }
    }
}
