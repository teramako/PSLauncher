using System.Security;
using System.Text.RegularExpressions;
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
        DefaultForgroundBrush = (SolidColorBrush)Resources["DefaultForegroundColorBrush"];
        DefaultBackgroundBrush = (SolidColorBrush)Resources["DefaultBackgroundColorBrush"];
    }

    public void Clear()
    {
        LastLine = null;
        CancellationToken = default;
        Root.Children.Clear();
    }

    public void Init(CancellationToken cancellationToken)
    {
        LastLine = null;
        CancellationToken = cancellationToken;
        Root.Children.Clear();
    }

    private readonly SolidColorBrush DefaultForgroundBrush;
    private readonly SolidColorBrush DefaultBackgroundBrush;
    private TextBlock? LastLine;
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
            Root.Children.Add(LastLine);
        }
    }

    public Task<string?> ReadLineAsync()
    {
        var tcs = new TaskCompletionSource<string?>();

        var textBox = new TextBox();
        Root.Children.Add(textBox);

        CancellationTokenRegistration registration = default;
        registration = CancellationToken.Register(() =>
        {
            tcs.TrySetCanceled(CancellationToken);
            Dispatcher.Invoke(Cleanup);
        });

        textBox.PreviewKeyDown += OnPreviewKeyDown;
        textBox.Focus();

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
        Root.Children.Add(passwordBox);

        CancellationTokenRegistration registration = default;
        registration = CancellationToken.Register(() =>
        {
            tcs.TrySetCanceled(CancellationToken);
            Dispatcher.Invoke(Cleanup);
        });

        passwordBox.PreviewKeyDown += OnPreviewKeyDown;
        passwordBox.Focus();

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
        switch (consoleColor)
        {
            case < 0:
                return forBackground ? DefaultBackgroundBrush : DefaultForgroundBrush;
            case ConsoleColor.Black:
                return DefaultBackgroundBrush;
            case ConsoleColor.White:
                return DefaultForgroundBrush;
            default:
                var prop = typeof(Brushes).GetProperty($"{consoleColor}",
                                                       System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                var brush = prop?.GetValue(null) as SolidColorBrush;
                return brush is not null
                    ? brush
                    : forBackground ? DefaultBackgroundBrush : DefaultForgroundBrush;
        }
    }
}
