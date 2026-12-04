using System.Management.Automation.Host;
using System.Security;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace PSLauncher.Views;

/// <summary>
/// VirtualTerminal for <seealso cref="Shell.PSLauncherInternalHost"/>
/// </summary>
/// <remarks>
/// This control is intended to support only PSHostUserInterface text output.
/// ANSI/VT escape sequences are currently not supported.
/// </remarks>
public partial class VirtualTerminal : UserControl
{
    public VirtualTerminal()
    {
        InitializeComponent();
        ColorMap[ConsoleColor.White] = (SolidColorBrush)Resources["DefaultForegroundColorBrush"];
        ColorMap[ConsoleColor.Black] = (SolidColorBrush)Resources["DefaultBackgroundColorBrush"];
    }

    public void Clear()
    {
        LastLine = null;
        CancellationToken = default;
        Visibility = Visibility.Collapsed;
        Root.Blocks.Clear();
    }

    public void Init(CancellationToken cancellationToken)
    {
        LastLine = null;
        CancellationToken = cancellationToken;
        Root.Blocks.Clear();
        Visibility = Visibility.Visible;
    }

    /// <inheritdoc cref="PSHostUserInterface.SupportsVirtualTerminal"/>
    public bool SupportsVirtualTerminal => false;

    /// <inheritdoc cref="PSHostRawUserInterface.ForegroundColor"/>
    public ConsoleColor ForegroundColor { get; set; } = ConsoleColor.White;

    /// <inheritdoc cref="PSHostRawUserInterface.BackgroundColor"/>
    public ConsoleColor BackgroundColor { get; set; } = ConsoleColor.Black;

    /// <inheritdoc cref="PSHostRawUserInterface.CursorPosition"/>
    /// <remarks>
    /// Returns an approximate cursor position.
    /// PSLauncher does not maintain a real terminal cursor.
    /// </remarks>
    public Coordinates CursorPosition
    {
        get => _cursorPosition;
        set => throw new NotSupportedException("PSLauncher doesn't support set_CursorPositon");
    }
    private Coordinates _cursorPosition = new(0, 0);

    /// <inheritdoc cref="PSHostRawUserInterface.KeyAvailable"/>
    public bool KeyAvailable => false;

    /// <inheritdoc cref="PSHostRawUserInterface.WindowTitle"/>
    public string WindowTitle { get; set; } = "PSLauncher";

    private readonly Dictionary<ConsoleColor, SolidColorBrush> ColorMap = [];
    private Paragraph? LastLine;
    private CancellationToken CancellationToken;

    public void Write(ConsoleColor foregroundColor, ConsoleColor backgroundColor, string value, bool asLine = false)
    {
        if (asLine)
        {
            value = $"{value}{Environment.NewLine}";
        }
        var lines = eolReg.Split(value);
        var foreground = ConsoleColorToBrush(foregroundColor);
        var background = ConsoleColorToBrush(backgroundColor, true);

        int i = 0;
        if (LastLine is not null)
        {
            if (!string.IsNullOrEmpty(lines[0]))
            {
                LastLine.Background = background;
                LastLine.Inlines.Add(new Run(lines[0]) { Foreground = foreground, Background = background });
            }
            i++;
        }
        for (; i < lines.Length; i++)
        {
            var line = lines[i];
            if (string.IsNullOrEmpty(line) && i == lines.Length - 1)
            {
                LastLine = null;
                break;
            }
            LastLine = new(new Run(line) { Foreground = foreground, Background = background }) { Background = background };
            Root.Blocks.Add(LastLine);
        }

        _cursorPosition = LastLine is null
            ? new(0, Root.Blocks.Count + 1)
            : new(new TextRange(LastLine.ElementStart, LastLine.ElementEnd).Text.Length, Root.Blocks.Count);
    }

    public Task<string?> ReadLineAsync()
    {
        var tcs = new TaskCompletionSource<string?>();

        var textBox = new TextBox();
        if (LastLine is null)
        {
            Root.Blocks.Add(new BlockUIContainer(textBox));
        }
        else
        {
            var rect = LastLine.ElementEnd.GetCharacterRect(LogicalDirection.Forward);
            textBox.Width = ActualWidth - rect.Right - Root.PagePadding.Right - Root.PagePadding.Left;
            LastLine.Inlines.Add(new InlineUIContainer(textBox));
            LastLine = null;
        }
        _cursorPosition = new(0, _cursorPosition.Y + 1);

        CancellationTokenRegistration registration = default;
        registration = CancellationToken.Register(() =>
        {
            tcs.TrySetCanceled(CancellationToken);
            Dispatcher.Invoke(Cleanup);
        });

        textBox.PreviewKeyDown += OnPreviewKeyDown;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, textBox.Focus);

        return tcs.Task;

        void OnPreviewKeyDown(object? sender, KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Enter:
                    tcs.TrySetResult(textBox.Text ?? string.Empty);
                    break;
                case Key.C when Keyboard.Modifiers is ModifierKeys.Control:
                    tcs.TrySetCanceled();
                    break;
                default:
                    return;
            }
            e.Handled = true;
            Cleanup();
        }
        void Cleanup()
        {
            registration.Dispose();
            textBox.PreviewKeyDown -= OnPreviewKeyDown;
            textBox.IsReadOnly = true;
        }
    }

    public Task<SecureString?> ReadLineAsSecureString()
    {
        var tcs = new TaskCompletionSource<SecureString?>();

        var passwordBox = new PasswordBox();
        if (LastLine is null)
        {
            Root.Blocks.Add(new BlockUIContainer(passwordBox));
        }
        else
        {
            LastLine.Inlines.Add(new InlineUIContainer(passwordBox));
            LastLine = null;
        }
        _cursorPosition = new(0, _cursorPosition.Y + 1);

        CancellationTokenRegistration registration = default;
        registration = CancellationToken.Register(() =>
        {
            tcs.TrySetCanceled(CancellationToken);
            Dispatcher.Invoke(Cleanup);
        });

        passwordBox.PreviewKeyDown += OnPreviewKeyDown;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, passwordBox.Focus);

        return tcs.Task;

        void OnPreviewKeyDown(object? sender, KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Enter:
                    tcs.TrySetResult(passwordBox.SecurePassword);
                    break;
                case Key.C when Keyboard.Modifiers is ModifierKeys.Control:
                    tcs.TrySetCanceled();
                    break;
                default:
                    return;
            }
            e.Handled = true;
            Cleanup();
        }
        void Cleanup()
        {
            registration.Dispose();
            passwordBox.PreviewKeyDown -= OnPreviewKeyDown;
            passwordBox.IsEnabled = false;
        }
    }

    private static readonly Regex eolReg = EolReg();

    [GeneratedRegex(@"(?:\r\n|\r|\n)")]
    private static partial Regex EolReg();

    private SolidColorBrush ConsoleColorToBrush(ConsoleColor consoleColor, bool forBackground = false)
    {
        if (consoleColor < 0)
            consoleColor = forBackground ? ConsoleColor.Black : ConsoleColor.White;

        if (ColorMap.TryGetValue(consoleColor, out var brush))
            return brush;

        var prop = typeof(Brushes).GetProperty($"{consoleColor}",
                                               System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
        brush = prop?.GetValue(null) as SolidColorBrush;
        return brush is not null
            ? (ColorMap[consoleColor] = brush)
            : ColorMap[forBackground ? ConsoleColor.Black : ConsoleColor.White];
    }
}
