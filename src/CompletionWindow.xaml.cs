using PSLauncher.Shell;
using PSLauncher.Views;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Management.Automation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace PSLauncher;

public partial class CompletionWindow : Window
{
    public CompletionWindow(CommandCompletion commandCompletion)
    {
        InitializeComponent();
        DataContext = this;
        CurrentCommandCompletion = commandCompletion;
        SetTheme();
    }

    public CommandBox? CommandBox { get; private set; }

    public void Show(CommandBox commandBox, Point point)
    {
        CommandBox = commandBox;
        (Left, Top) = (point.X, point.Y);
        Show();
    }

    private void SetTheme()
    {
#pragma warning disable WPF0001
        switch (ThemeMode.Value)
        {
            case "Dark":
                Resources["PopupBackgroundColor"] = Color.FromRgb(44, 44, 44);
                break;
            case "Light":
            default:
                Resources["PopupBackgroundColor"] = Color.FromRgb(211, 211, 211);
                break;

        }
#pragma warning restore WPF0001
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_ACTIVATEAPP)
        {
            bool activated = wParam != IntPtr.Zero;
            if (!activated)
            {
                // Hide Completion Window when the other application is activated
                Hide();
            }
        }

        return IntPtr.Zero;
    }

    /// <summary>
    /// Handle the Loaded event of the window to set the window styles and add a hook for window messages
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
        NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE,
            exStyle | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW);

        HwndSource source = HwndSource.FromHwnd(hwnd);
        source.AddHook(WndProc);

        // Set ScrollViewer in the CompletionList(ListBox)
        CompletionList.TryFindChild<ScrollViewer>(out _completionScrollViewer);
    }

    /// <summary>
    /// Ensure detail popup is closed, when Visibility is changed
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void Window_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        PopupTimer?.Stop();
        DetailPopup.IsOpen = false;
    }

    /// <summary>
    /// Get or set the current <seealso cref="CommandCompletion"/> object
    /// </summary>
    public CommandCompletion CurrentCommandCompletion
    {
        get;
        set
        {
            field = value;
            CompletionList.ItemsSource = value.CompletionMatches;
            CompletionList.SelectedIndex = Math.Max(value.CurrentMatchIndex, 0);
        }
    }

    /// <summary>
    /// Select the next item in the completion list
    /// </summary>
    public void SelectNext()
    {
        var currentIndex = CompletionList.SelectedIndex;
        var index = currentIndex;
        if (currentIndex < 0)
        {
            index = 0;
        }
        else if (currentIndex >= CompletionList.Items.Count - 1)
        {
            index = -1;
        }
        else
        {
            index++;
        }
        CompletionList.SelectedIndex = index;
        ScrollIntoView(index);
    }

    /// <summary>
    /// Select the previous item in the completion list
    /// </summary>
    public void SelectPrevious()
    {
        var currentIndex = CompletionList.SelectedIndex;
        var index = currentIndex switch
        {
            < 0 => CompletionList.Items.Count - 1,
            0 => -1,
            _ => currentIndex - 1
        };
        CompletionList.SelectedIndex = index;
        ScrollIntoView(index);
    }

    /// <summary>
    /// Select the first item in the completion list
    /// </summary>
    public void SelectFirstItem()
    {
        CompletionList.SelectedIndex = 0;
        ScrollIntoView(0);
    }

    /// <summary>
    /// Select the last item in the completion list
    /// </summary>
    public void SelectLastItem()
    {
        var index = CurrentCommandCompletion.CompletionMatches.Count - 1;
        CompletionList.SelectedIndex = index;
        ScrollIntoView(index);
    }

    /// <summary>
    /// ScrollViewer in the <seealso cref="CompletionList"/>.
    /// </summary>
    private ScrollViewer? _completionScrollViewer;

    /// <summary>
    /// Scroll the selected item into view in the completion list
    /// </summary>
    /// <param name="index"></param>
    private void ScrollIntoView(int index)
    {
        if (index < 0 || index > CurrentCommandCompletion.CompletionMatches.Count - 1)
            return;
        CompletionList.ScrollIntoView(CurrentCommandCompletion.CompletionMatches[index]);
    }

    /// <summary>
    /// Move down or up through the selection list by 1 page * <paramref name="factor"/>.
    /// </summary>
    /// <param name="down"></param>
    /// <param name="factor"></param>
    private void MovePage(bool down, double factor)
    {
        if (_completionScrollViewer is null)
            return;
        var sv = _completionScrollViewer;

        int currentIndex = CompletionList.SelectedIndex;
        int delta = (int)(sv.ViewportHeight * factor);
        var index = Math.Clamp(currentIndex + (down ? delta : -delta),
                               0,
                               CurrentCommandCompletion.CompletionMatches.Count - 1);
        sv.ScrollSelectedIndexToCenterLogical(index);
        CompletionList.SelectedIndex = index;
    }

    /// <summary>
    /// DispatcherTimer to show the detail popup for the selected item in the completion list
    /// </summary>
    private DispatcherTimer? PopupTimer;
    /// <summary>
    /// Handle the tick event of the <seealso cref="PopupTimer"/>
    /// to show the detail popup for the selected item in the completion list
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void PopupTimer_Tick(object? sender, EventArgs e)
    {
        PopupTimer?.Stop();
        PopupDetail();
    }
    /// <summary>
    /// Show the detail popup for the selected item in the completion list
    /// </summary>
    private void PopupDetail()
    {
        if (CompletionList.SelectedItem is CompletionResult item && !string.IsNullOrEmpty(item.ToolTip))
        {
            DetailText.Text = item.ToolTip;
            var container = CompletionList.ItemContainerGenerator.ContainerFromItem(item) as FrameworkElement;
            if (container is null)
                return;
            DetailPopup.PlacementTarget = container;
            DetailPopup.IsOpen = true;
        }
    }

    /// <summary>
    /// Handle selection changed event on the completion list
    /// to update the current match index and show the detail popup
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        CurrentCommandCompletion.CurrentMatchIndex = CompletionList.SelectedIndex;
        DetailPopup.IsOpen = false;
        PopupTimer ??= new(TimeSpan.FromMicroseconds(200), DispatcherPriority.Background, PopupTimer_Tick, Dispatcher);
        PopupTimer.Stop();
        PopupTimer.Start();
    }

    /// <summary>
    /// Handle double-click event on the completion list
    /// to accept the selected completion
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void OnDoubleClick(object sender, RoutedEventArgs e)
    {
        if (CompletionList.SelectedIndex < 0)
            return;
        CurrentCommandCompletion.CurrentMatchIndex = CompletionList.SelectedIndex;
        CommandBox?.AcceptCompletion(CurrentCommandCompletion);
        Hide();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (TryOnKeyDown(e))
        {
            e.Handled = true;
            return;
        }
        base.OnPreviewKeyDown(e);
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (TryOnKeyDown(e))
        {
            e.Handled = true;
            return;
        }
        base.OnKeyDown(e);
    }

    /// <summary>
    /// Try to handle the key down event
    /// </summary>
    /// <param name="e"></param>
    /// <returns>true if the event was handled; otherwise, false</returns>
    public bool TryOnKeyDown(KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter:
            case Key.Tab:
                CommandBox?.AcceptCompletion(CurrentCommandCompletion);
                Hide();
                return true;
            case Key.Escape:
                Hide();
                return true;
            case Key.Down:
            case Key.N when Keyboard.Modifiers is ModifierKeys.Control:
                SelectNext();
                return true;
            case Key.Up:
            case Key.P when Keyboard.Modifiers is ModifierKeys.Control:
                SelectPrevious();
                return true;
            case Key.Home:
                SelectFirstItem();
                return true;
            case Key.End:
                SelectLastItem();
                return true;
            case Key.PageDown:
            case Key.F when Keyboard.Modifiers is ModifierKeys.Control:
                MovePage(true, 1);
                return true;
            case Key.PageUp:
            case Key.B when Keyboard.Modifiers is ModifierKeys.Control:
                MovePage(false, 1);
                return true;
            case Key.D when Keyboard.Modifiers is ModifierKeys.Control:
                MovePage(true, 0.5);
                return true;
            case Key.U when Keyboard.Modifiers is ModifierKeys.Control:
                MovePage(false, 0.5);
                return true;
            case Key.LeftAlt or Key.RightAlt:
            case Key.LeftCtrl or Key.RightCtrl:
            case Key.LeftShift or Key.RightShift:
                return false;
        }

        if ((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) > 0)
        {
            Hide();
            return false;
        }

        if (CurrentCommandCompletion.CurrentMatchIndex >= 0)
        {
            CommandBox?.AcceptCompletion(CurrentCommandCompletion);
            Hide();
        }
        return false;
    }

    private static PSCommand CreateTabExpansion2Command(string inputScript , int cursorPosition, int cursorOffset = 0)
    {
        PSCommand cmd = new();
        cmd.AddCommand("TabExpansion2")
           .AddParameter("inputScript", inputScript)
           .AddParameter("cursorColumn", cursorPosition + cursorOffset);
        return cmd;
    }

    /// <summary>
    /// Asynchronously retrieves command completions for the current text in the command box.
    /// </summary>
    /// <remarks>
    /// This method uses the PowerShell TabExpansion2 command to retrieve possible
    /// completions based on the current text and cursor position in the command box.
    /// <para>
    /// If the command box starts with '!', it prepends the CommandPrefix to the script before invoking TabExpansion2.
    /// </para>
    /// </remarks>
    /// <returns></returns>
    public static async Task<CommandCompletion?> GetCompletionsAsync(string inputScript , int cursorPosition, int cursorOffset = 0)
    {
        if (PowerShellRunner.Main.IsRunning)
            return null;

        using CancellationTokenSource cts = new(1000); // timeout: 1 second
        try
        {
            PSCommand cmd = CreateTabExpansion2Command(inputScript, cursorPosition, cursorOffset);
            PSDataCollection<CommandCompletion> results =
                await PowerShellRunner.Main.SimpleInvokeAsync<CommandCompletion>(cmd, cts.Token);
            if (results.Count > 0 && results[0] is CommandCompletion cc)
            {
                cc.ReplacementIndex -= cursorOffset;
                return cc;
            }
        }
        catch (Exception ex)
        {
            Debug.Print($"Exception: {ex}");
        }
        return null;
    }

    public static CommandCompletion? GetCompletions(PowerShell shell, string inputScript, int cursorPosition, int cursorOffset = 0)
    {
        try
        {
            shell.Commands = CreateTabExpansion2Command(inputScript, cursorPosition, cursorOffset);
            Collection<CommandCompletion> results = shell.Invoke<CommandCompletion>();
            if (results.Count > 0 && results[0] is CommandCompletion cc)
            {
                cc.ReplacementIndex -= cursorOffset;
                return cc;
            }
        }
        catch (Exception ex)
        {
            Debug.Print($"Exception: {ex}");
        }
        finally
        {
            shell.Commands.Clear();
            shell.Streams.ClearStreams();

        }
        return null;
    }
}
