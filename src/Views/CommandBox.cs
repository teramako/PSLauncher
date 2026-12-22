using PSLauncher.Models;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Management.Automation;
using System.Management.Automation.Language;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace PSLauncher.Views;

/// <summary>
/// Command input box with PowerShell based <seealso cref="RichTextBox"/>.
/// <para>
/// Provides:
/// <list type="bullet">
/// <item>Syntax highlighting</item>
/// <item>IME Support</item>
/// <item>Command history</item>
/// <item>Event based completion and execution requests</item>
/// </list>
/// </para>
/// </summary>
public class CommandBox : RichTextBox
{
    static CommandBox()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(CommandBox), new FrameworkPropertyMetadata(typeof(CommandBox)));
    }

    public CommandBox()
    {
        TextCompositionManager.AddPreviewTextInputStartHandler(this, OnTextCompositionStarted);
        TextCompositionManager.AddPreviewTextInputHandler(this, OnTextCompositionEnded);
        DataObject.AddPastingHandler(this, OnPaste);
    }
    public const string CommandPrefix = @"Start-Process";

    public CommandHistory History => field ??= new();

    /// <summary>
    /// IME conversion status
    /// </summary>
    public bool ImeComposing { get; private set; }

    /// <summary>
    /// Handler for the <seealso cref="RootBox"/>'s IME conversion start event
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    /// <see cref="TextCompositionEventHandler"/>
    private void OnTextCompositionStarted(object sender, TextCompositionEventArgs e)
    {
        ImeComposing = true;
    }
    /// <summary>
    /// Handler for the <seealso cref="RootBox"/>'s IME conversion completion event
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    /// <see cref="TextCompositionEventHandler"/>
    private void OnTextCompositionEnded(object sender, TextCompositionEventArgs e)
    {
        ImeComposing = false;
    }

    /// <summary>
    /// Pastes Unicode text from the data object into the command box selection.
    /// </summary>
    /// <param name="sender">The source of the paste event.</param>
    /// <param name="e">The data object paste event arguments.</param>
    /// <see cref="DataObject.AddPastingHandler"/>
    private static void OnPaste(object sender, DataObjectPastingEventArgs e)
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

    public static readonly RoutedEvent CommandExecuteRequestedEvent = EventManager.RegisterRoutedEvent(
        "CommandExecuteRequested", RoutingStrategy.Bubble, typeof(EventHandler<CommandExecuteRequestedEventArgs>), typeof(CommandBox));
    public event EventHandler<CommandExecuteRequestedEventArgs> CommandExecuteRequested
    {
        add { AddHandler(CommandExecuteRequestedEvent, value); }
        remove { RemoveHandler(CommandExecuteRequestedEvent, value); }
    }
    public static readonly RoutedEvent CommandCancelRequestedEvent = EventManager.RegisterRoutedEvent(
        "CommandCancelRequested", RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(CommandBox));

    public event RoutedEventHandler CommandCancelRequested
    {
        add { AddHandler(CommandCancelRequestedEvent, value); }
        remove { RemoveHandler(CommandCancelRequestedEvent, value); }
    }
    public static readonly RoutedEvent CommandCompletionRequestedEvent = EventManager.RegisterRoutedEvent(
        "CommandCompletionRequested", RoutingStrategy.Bubble, typeof(EventHandler<CommandCompletionRequestedEventArgs>), typeof(CommandBox));

    public event EventHandler<CommandCompletionRequestedEventArgs> CommandCompletionReqested
    {
        add { AddHandler(CommandCompletionRequestedEvent, value); }
        remove { RemoveHandler(CommandCompletionRequestedEvent, value); }
    }

    protected override async void OnPreviewKeyDown(KeyEventArgs e)
    {
        // Debug.Print($"[CommandBox] OnPreviewKeyDown: {e.Key} , {Keyboard.Modifiers}");
        if (ImeComposing)
        {
            // Skip processing while IME input is active
            base.OnKeyDown(e);
            return;
        }

        if (IsCompletionWindowVisible)
        {
            if (SharedCompletionWindow.TryOnKeyDown(e))
            {
                e.Handled = true;
            }
            return;
        }

        switch (e.Key)
        {
            case Key.Enter:
                if (Keyboard.Modifiers is ModifierKeys.Shift)
                {
                    break;
                }
                e.Handled = true;
                RaiseEvent(new CommandExecuteRequestedEventArgs(CommandExecuteRequestedEvent, this)
                {
                    CommandLine = GetCommandLineText()
                });
                break;
            case Key.C when Keyboard.Modifiers is ModifierKeys.Control:
                var cancelEvent = new RoutedEventArgs(CommandCancelRequestedEvent, this);
                RaiseEvent(cancelEvent);
                if (cancelEvent.Handled)
                    return;
                break;
            case Key.Tab:
                e.Handled = true;
                RaiseCompletionRequestEvent(autoAcceptSingleMatch: true);
                break;
            case Key.Space when Keyboard.Modifiers is ModifierKeys.Control:
                e.Handled = true;
                RaiseCompletionRequestEvent(autoAcceptSingleMatch: false);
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
        base.OnPreviewKeyDown(e);
    }

    private void RaiseCompletionRequestEvent(bool autoAcceptSingleMatch)
    {
        int cursorPos = GetCaretIndex();
        int offset = 0;
        string script = GetInnerText();
        if (script.StartsWith('!'))
        {
            script = $"{CommandPrefix} {script[1..]}";
            offset = CommandPrefix.Length;
        }
        RaiseEvent(new CommandCompletionRequestedEventArgs(CommandCompletionRequestedEvent, this)
        {
            CommandLine = script,
            CursorPosition = cursorPos,
            CurorOffset = offset,
            AutoAcceptSingleMatch = autoAcceptSingleMatch
        });
    }

    /// <summary>
    /// Gets a text range that spans the document content.
    /// </summary>
    /// <returns>A text range from the start of the document to the end of the document.</returns>
    public TextRange GetDocumentRange()
        => new(Document.ContentStart, Document.ContentEnd.GetInsertionPosition(LogicalDirection.Backward));

    /// <summary>
    /// Gets the normalized command-line text.
    /// </summary>
    /// <returns>The normalized inner text of the rich text box.</returns>
    public string GetInnerText()
        => NormalizeString(GetDocumentRange().Text);

    /// <summary>
    /// Gets the caret offset in the normalized command-line text.
    /// </summary>
    /// <returns>The character offset from the start of the document to the caret, using normalized line breaks.</returns>
    public int GetCaretIndex()
        => NormalizeString(new TextRange(Document.ContentStart, CaretPosition).Text).Length;

    private static string NormalizeString(string value) => value.Replace("\r\n", "\n");

    /// <summary>
    /// Gets the command-line text from the command box.
    /// </summary>
    /// <returns>The command-line text, with a leading exclamation mark replaced by the command prefix.</returns>
    public string GetCommandLineText()
    {
        string commandLine = GetInnerText();
        if (commandLine.StartsWith('!'))
        {
            commandLine = $@"{CommandPrefix} {commandLine[1..]}";
        }
        return commandLine;
    }

    /// <summary>
    /// Clears the command box and moves the caret to the end of the document.
    /// </summary>
    public void ClearCommandBox()
    {
        ChangeCommandBoxDocument(() =>
        {
            Document.Blocks.Clear();
            CaretPosition = Document.ContentEnd;
        });
    }

    /// <summary>
    /// Replaces the command box text with the specified command line.
    /// </summary>
    /// <remarks>Updating the text raises the TextChanged event.</remarks>
    /// <param name="commandLine">The command line to place in the command box.</param>
    private void ReplaceCommandLine(string commandLine)
    {
        ChangeCommandBoxDocument(() =>
        {
            _ = new TextRange(Document.ContentStart, Document.ContentEnd)
            {
                Text = commandLine
            };
            HighlightCommandBox();
        });
    }

    /// <summary>
    /// Changes the command box document while preventing recursive document updates.
    /// </summary>
    /// <remarks>The command box document change is enclosed by begin and end change operations.</remarks>
    /// <param name="action">The action that modifies the command box.</param>
    /// <exception cref="InvalidOperationException">Thrown when the method is called recursively.</exception>
    private void ChangeCommandBoxDocument(Action action)
    {
        if (_isChangingCommandBoxDocument)
        {
            throw new InvalidOperationException(
                $"{nameof(ChangeCommandBoxDocument)} must not be called recursively.");
        }

        try
        {
            _isChangingCommandBoxDocument = true;
            BeginChange();
            action();
        }
        finally
        {
            EndChange();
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
    /// <param name="e"></param>
    protected override void OnTextChanged(TextChangedEventArgs e)
    {
        if (_isChangingCommandBoxDocument)
        {
            base.OnTextChanged(e);
            return;
        }

        History.ResetIndex();

        CommandBoxHighlightTimer.Stop();
        CommandBoxHighlightTimer.Start();

        if (IsCompletionWindowVisible)
        {
            SharedCompletionWindow.Hide();
        }
        base.OnTextChanged(e);
    }

    private DispatcherTimer CommandBoxHighlightTimer => field ??= new(TimeSpan.FromMicroseconds(60),
                                                                      DispatcherPriority.Background,
                                                                      Highlight_Tick,
                                                                      Dispatcher);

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
    private void HighlightCommandBox()
    {
        var script = GetInnerText();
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
            var fullRange = new TextRange(Document.ContentStart, Document.ContentEnd);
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
            var range = GetRange(token.Extent.StartOffset - offset, token.Extent.EndOffset - offset);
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
            var range = GetRange(err.Extent.StartOffset - offset, err.Extent.EndOffset - offset);
            range.ApplyPropertyValue(Inline.TextDecorationsProperty, decos);
        }
    }

    /// <summary>
    /// Gets a text range from character offsets in the command-line text.
    /// </summary>
    public TextRange GetRange(int start, int end)
    {
        var startPointer = GetTextPointerAtOffset(Document.ContentStart, start + 1);
        if (start < end)
        {
            var endPointer = GetTextPointerAtOffset(startPointer, end - start);
            return new TextRange(startPointer, endPointer);
        }
        return new TextRange(startPointer, startPointer);
    }

    private static TextPointer GetTextPointerAtOffset(TextPointer start, int offset)
    {
        var pointer = start;
        int currentOffset = 0;
        while (currentOffset < offset)
        {
            var next = pointer.GetNextInsertionPosition(LogicalDirection.Forward);
            if (next is null)
            {
                break;
            }
            pointer = next;
            currentOffset++;
        }

        return pointer;
    }

    #region CompletionWindow
    /// <summary>
    /// The completion window that shows the list of possible completions.
    /// </summary>
    internal static CompletionWindow? SharedCompletionWindow { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the completion window is visible.
    /// </summary>
    [MemberNotNullWhen(true, nameof(SharedCompletionWindow))]
    public static bool IsCompletionWindowVisible => SharedCompletionWindow is { IsVisible: true };

    public static void CloseCompletionWindow()
    {
        SharedCompletionWindow?.Close();
        SharedCompletionWindow = null;
    }

    /// <summary>
    /// Shows the completion window with the provided command completions.
    /// </summary>
    /// <param name="commandCompletion"></param>
    private void ShowCompletionWindow(CommandCompletion commandCompletion)
    {
        if (SharedCompletionWindow is null)
        {
            SharedCompletionWindow = new CompletionWindow(commandCompletion);
        }
        else
        {
            SharedCompletionWindow.CurrentCommandCompletion = commandCompletion;
        }
        Rect rect = CaretPosition.GetCharacterRect(LogicalDirection.Forward);
        Point point = PointToScreen(new(rect.X, rect.Bottom));
        SharedCompletionWindow.Show(this, point);
        Focus();
    }

    /// <summary>
    /// Accepts the currently selected completion from the provided command completions
    /// </summary>
    /// <param name="commandCompletion"></param>
    public void AcceptCompletion(CommandCompletion commandCompletion)
    {
        var i = commandCompletion.CurrentMatchIndex;
        if (i < 0 || i > commandCompletion.CompletionMatches.Count - 1)
        {
            return;
        }
        var completionResult = commandCompletion.CompletionMatches[i];
        var startOffset = commandCompletion.ReplacementIndex;
        var length = commandCompletion.ReplacementLength;

        ChangeCommandBoxDocument(() =>
        {
            var textRange = GetRange(startOffset, startOffset + length);
            textRange.Text = completionResult.CompletionText;
            CaretPosition = textRange.End;
            HighlightCommandBox();
        });
    }

    public void HandleCompletion(CommandCompletion? commandCompletion, bool autoAcceptSingleMatch)
    {
        switch (commandCompletion?.CompletionMatches.Count)
        {
            case null:
            case 0:
                return;
            case 1:
                commandCompletion.CurrentMatchIndex = 0;
                if (autoAcceptSingleMatch)
                {
                    AcceptCompletion(commandCompletion);
                }
                else
                {
                    ShowCompletionWindow(commandCompletion);
                }
                return;
            default:
                ShowCompletionWindow(commandCompletion);
                return;
        }
    }
    #endregion
}
