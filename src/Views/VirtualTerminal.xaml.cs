using PSLauncher.Models;
using PSLauncher.Shell;
using System.Collections.ObjectModel;
using System.IO;
using System.Management.Automation;
using System.Management.Automation.Host;
using System.Security;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
        Outputs.Blocks.Clear();
    }

    public void Init(CancellationToken cancellationToken)
    {
        LastLine = null;
        CancellationToken = cancellationToken;
        Visibility = Visibility.Collapsed;
        Outputs.Blocks.Clear();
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
        Visibility = Visibility.Visible;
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
            Outputs.Blocks.Add(LastLine);
        }

        _cursorPosition = LastLine is null
            ? new(0, Outputs.Blocks.Count + 1)
            : new(new TextRange(LastLine.ElementStart, LastLine.ElementEnd).Text.Length, Outputs.Blocks.Count);
    }

    private static readonly Regex eolReg = EolReg();

    [GeneratedRegex(@"(?:\r\n|\r|\n)")]
    private static partial Regex EolReg();

    private static readonly Regex labelReg = LabelRegex();

    [GeneratedRegex(@"&[a-zA-Z0-9]")]
    private static partial Regex LabelRegex();

    private static string NormalizeLabel(string text)
    {
        var m = labelReg.Match(text);
        if (m.Success)
        {
            return $"{text[..m.Index]}_{m.ValueSpan[1]}{text[(m.Index + m.ValueSpan.Length)..]}";
        }
        return text;
    }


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

    private static int AddCaptionAndMessage(Section root, string? caption, string? message)
    {
        int count = 0;
        if (root.Blocks.Count > 0)
        {
            root.Blocks.Add(new Paragraph());
            count++;
        }

        if (!string.IsNullOrEmpty(caption))
        {
            root.Blocks.Add(new Paragraph(new Run(caption)));
            count++;
        }

        if (!string.IsNullOrEmpty(message))
        {
            root.Blocks.Add(new Paragraph(new Run(message)));
            count++;
        }
        return count;
    }

    private static (Button Button, BlockUIContainer Container) AddOKButton(FlowDocument root,
                                                                           Thickness margin = default,
                                                                           TextAlignment alignment = TextAlignment.Left)
    {
        var button = new Button { Content = "_OK", Margin = margin };
        var container = new BlockUIContainer(button) { TextAlignment = alignment };
        root.Blocks.Add(container);
        return (button, container);
    }

    private delegate bool TryReadResult<T>(out T result);
    private sealed class InputSession<T>
    {
        private readonly TaskCompletionSource<T> _tcs = new();
        private readonly IInputElement _keyTarget;
        private readonly TryReadResult<T> _tryReadResult;
        private readonly Func<KeyEventArgs, bool>? _shouldSubmitOnEnter;
        private readonly Action _lockUi;
        private readonly KeyEventHandler _keyHandler;
        private readonly CancellationTokenRegistration _registration;
        public InputSession(VirtualTerminal owner,
                            IInputElement keyTarget,
                            TryReadResult<T> tryReadResult,
                            Action lockUi,
                            Func<KeyEventArgs, bool>? shouldSubmitOnenter = null)
        {
            _keyTarget = keyTarget;
            _tryReadResult = tryReadResult;
            _lockUi = lockUi;
            _shouldSubmitOnEnter = shouldSubmitOnenter;

            _keyHandler = OnPreviewKeyDown;
            _keyTarget.AddHandler(Keyboard.PreviewKeyDownEvent, _keyHandler);

            var token = owner.CancellationToken;
            _registration = token.Register(() =>
            {
                _tcs.TrySetCanceled(token);
                owner.Dispatcher.Invoke(Close);
            });
        }
        public Task<T> Completion => _tcs.Task;
        public bool TrySubmit()
        {
            if (!_tryReadResult(out var result))
                return false;

            _tcs.TrySetResult(result);
            Close();
            return true;
        }
        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Enter:
                    if (_shouldSubmitOnEnter?.Invoke(e) ?? true)
                    {
                        TrySubmit();
                    }
                    break;
                case Key.C when Keyboard.Modifiers is ModifierKeys.Control:
                    _tcs.TrySetCanceled();
                    Close();
                    break;
                default:
                    return;
            }
            e.Handled = true;
        }
        private void Close()
        {
            _registration.Dispose();
            _keyTarget.RemoveHandler(Keyboard.PreviewKeyDownEvent, _keyHandler);
            _lockUi();
        }
    }

    private void FocusLater(UIElement element)
        => Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, element.Focus);

    private void AppendInputControl(FrameworkElement control)
    {
        if (LastLine is null)
        {
            Outputs.Blocks.Add(new BlockUIContainer(control));
        }
        else
        {
            var rect = LastLine.ElementEnd.GetCharacterRect(LogicalDirection.Forward);
            control.Width = Math.Max(0, ActualWidth - rect.Right - DocumentRoot.PagePadding.Right - DocumentRoot.PagePadding.Left);
            LastLine.Inlines.Add(new InlineUIContainer(control));
            LastLine = null;
        }
        _cursorPosition = new(0, _cursorPosition.Y + 1);
    }

    public Task<string?> ReadLineAsync()
        => ReadInputAsync<TextBox, string?>(new TextBox(),
                                            textBox => textBox.Text ?? string.Empty,
                                            textBox => textBox.IsReadOnly = true);
    public Task<SecureString?> ReadLineAsSecureStringAsync()
        => ReadInputAsync<PasswordBox, SecureString?>(new PasswordBox(),
                                                      passwordBox => passwordBox.SecurePassword,
                                                      passwordBox => passwordBox.IsEnabled = false);
    private Task<T> ReadInputAsync<TControl, T>(TControl control,
                                                Func<TControl, T> getValue,
                                                Action<TControl> lockControl)
        where TControl : FrameworkElement
    {
        Visibility = Visibility.Visible;
        AppendInputControl(control);
        var session = new InputSession<T>(this,
                                          control,
                                          (out result) => { result = getValue(control); return true; },
                                          () => lockControl(control));
        FocusLater(control);
        return session.Completion;
    }

    #region PromptAsync
    public Task<Dictionary<string, PSObject?>?> PromptAsync(string? caption,
                                                            string? message,
                                                            Collection<FieldDescription> descriptions)
    {
        Visibility = Visibility.Visible;
        var lineCount = AddCaptionAndMessage(Outputs, caption, message);

        var (grid, fieldDict) = BuildPromptGrid(descriptions);
        DocumentRoot.Blocks.Add(new BlockUIContainer(grid));
        var (okButton, okContainer) = AddOKButton(DocumentRoot);

        lineCount += descriptions.Count;
        _cursorPosition = new(0, _cursorPosition.Y + lineCount);

        var session = new InputSession<Dictionary<string, PSObject?>?>(this,
                                                                       grid,
                                                                       TryReadFields,
                                                                       CloseUi,
                                                                       MoveFocusOrSubmit);

        okButton.Click += (_, e) =>
        {
            e.Handled = true;
            session.TrySubmit();
        };

        if (fieldDict.Values.FirstOrDefault() is { } firstRecord)
            FocusLater(firstRecord.InputBox);

        return session.Completion;

        bool TryReadFields(out Dictionary<string, PSObject?>? result)
        {
            result = null;
            if (!fieldDict.Values.All(field => field.Validate()))
                return false;

            result = fieldDict.Values.Select(field => field.ToKeyValuePair()).ToDictionary();
            return true;
        }

        bool MoveFocusOrSubmit(KeyEventArgs e)
        {
            var fields = fieldDict.Values.ToList();
            var index = fields.FindIndex(field => ReferenceEquals(field.InputBox, e.Source));
            if (index < 0 || !fields[index].Validate())
                return false;

            if (index + 1 < fields.Count)
            {
                fields[index + 1].InputBox.Focus();
                return false;
            }
            return true;
        }

        void CloseUi()
        {
            foreach (var field in fieldDict.Values)
            {
                field.InputBox.IsEnabled = false;
            }
            DocumentRoot.Blocks.Remove(okContainer);
        }
    }

    private static (Grid Grid, Dictionary<string, PromptRecord> Fields) BuildPromptGrid(Collection<FieldDescription> descriptions)
    {
        var grid = new Grid()
        {
            ColumnDefinitions =
            {
                new() { Width = GridLength.Auto },
                new() { Width = GridLength.Auto },
                new() { Width = new GridLength(1.0, GridUnitType.Star) },
            }
        };

        Dictionary<string, PromptRecord> fieldDict = [];
        for (var row = 0; row < descriptions.Count; row++)
        {
            var desc = descriptions[row];
            grid.RowDefinitions.Add(new RowDefinition());

            var labelBox = CreateLabel(desc.Name, desc.Label, desc.HelpMessage);
            var inputBox = CreateInputBox(desc);
            labelBox.Target = inputBox;

            AddToGrid(grid, labelBox, row, 0);
            if (desc.IsMandatory)
            {
                AddToGrid(grid, new TextBlock
                {
                    Text = "*",
                    Foreground = Brushes.Magenta,
                    VerticalAlignment = VerticalAlignment.Center,
                }, row, 1);
            }
            AddToGrid(grid, inputBox, row, 2);

            fieldDict[desc.Name] = new(desc, labelBox, inputBox);
        }
        return (grid, fieldDict);
    }

    private static void AddToGrid(Grid grid, UIElement element, int row, int column)
    {
        Grid.SetRow(element, row);
        Grid.SetColumn(element, column);
        grid.Children.Add(element);
    }
    #endregion

    #region PromptForChoiceAsync
    public Task<int> PromptForChoiceAsync(string? caption,
                                          string? message,
                                          Collection<ChoiceDescription> choices,
                                          int defaultChoice)
    {
        Visibility = Visibility.Visible;
        var lineCount = AddCaptionAndMessage(Outputs, caption, message);

        var groupName = Guid.NewGuid().ToString();
        var (line, choiceList) = BuildChoiceLine(choices,
                                                 index => new RadioButton
                                                 {
                                                     GroupName = groupName,
                                                     IsChecked = index == defaultChoice
                                                 });

        Outputs.Blocks.Add(line);
        var (okButton, okContainer) = AddOKButton(DocumentRoot);

        var session = new InputSession<int>(this,
                                            line,
                                            TryReadChoice,
                                            () => CloseChoices(choiceList, okContainer));

        okButton.Click += (_, e) =>
        {
            e.Handled = true;
            session.TrySubmit();
        };
        FocusLater(okButton);

        _cursorPosition = new(0, _cursorPosition.Y + lineCount + 1);

        return session.Completion;

        bool TryReadChoice(out int result)
        {
            var item = choiceList.FirstOrDefault(item => item.IsChecked);
            result = item?.Index ?? -1;
            return item is not null;
        }
    }

    public Task<Collection<int>> PromptForChoiceAsync(string? caption,
                                                      string? message,
                                                      Collection<ChoiceDescription> choices,
                                                      IEnumerable<int> defaultChoices)
    {
        Visibility = Visibility.Visible;
        var lineCount = AddCaptionAndMessage(Outputs, caption, message);

        var defaultChoiceSet = defaultChoices.ToHashSet();
        var (line, choiceList) = BuildChoiceLine(choices,
                                                 index => new CheckBox
                                                 {
                                                     IsChecked = defaultChoiceSet.Contains(index)
                                                 });

        Outputs.Blocks.Add(line);
        var (okButton, okContainer) = AddOKButton(DocumentRoot);

        var session = new InputSession<Collection<int>>(this,
                                                        line,
                                                        TryReadChoices,
                                                        () => CloseChoices(choiceList, okContainer));

        okButton.Click += (_, e) =>
        {
            e.Handled = true;
            session.TrySubmit();
        };
        FocusLater(okButton);

        _cursorPosition = new(0, _cursorPosition.Y + lineCount + 1);

        return session.Completion;

        bool TryReadChoices(out Collection<int> results)
        {
            results = [.. choiceList.Where(item => item.IsChecked)
                                    .Select(item => item.Index)];
            return true;
        }
    }

    private static (Paragraph Line, List<ChoiceRecord> Choices) BuildChoiceLine(Collection<ChoiceDescription> choices,
                                                                                Func<int, ToggleButton> createButton)
    {
        var line = new Paragraph();
        List<ChoiceRecord> choiceList = [];
        for (var index = 0; index < choices.Count; index++)
        {
            var button = createButton(index);
            button.Content = NormalizeLabel(choices[index].Label);
            button.ToolTip = choices[index].HelpMessage;

            line.Inlines.Add(button);
            choiceList.Add(new(index, button));
        }
        return (line, choiceList);
    }

    private void CloseChoices(List<ChoiceRecord> choiceList, Block okBlock)
    {
        foreach (var choice in choiceList)
        {
            choice.Element.IsEnabled = false;
        }
        DocumentRoot.Blocks.Remove(okBlock);
    }
    #endregion

    private static Label CreateLabel(string name, string? contentText, string? helpMessage = null)
    {
        if (string.IsNullOrEmpty(contentText))
        {
            contentText = name;
        }
        var accessText = new AccessText { Text = NormalizeLabel(contentText) };
        var label = new Label
        {
            Content = accessText,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (!string.IsNullOrEmpty(helpMessage))
        {
            label.ToolTip = helpMessage;
        }
        return label;
    }

    private static UIElement CreateInputBox(FieldDescription desc) => desc.ParameterTypeFullName switch
    {
        "System.Boolean" => new CheckBox { IsChecked = desc.DefaultValue?.BaseObject is true },
        "System.Security.SecureString" => new PasswordBox(),
        _ => new TextBox { Text = $"{desc.DefaultValue}" },
    };

    private record PromptRecord(FieldDescription Description, Label LabelBox, UIElement InputBox)
    {
        private object? GetValue()
        {
            object? value = InputBox switch
            {
                CheckBox checkBox => checkBox.IsChecked,
                PasswordBox passwordBox => passwordBox.SecurePassword,
                TextBox textBox => string.IsNullOrEmpty(textBox.Text) ? null : textBox.Text,
                _ => null
            };
            var type = Type.GetType(Description.ParameterTypeFullName);
            if (type is not null && LanguagePrimitives.TryConvertTo(value, type, out var resultValue))
            {
                return resultValue;
            }
            return null;
        }
        public bool Validate()
        {
            if (!Description.IsMandatory)
                return true;

            var value = GetValue();
            return value is not null;
        }
        public KeyValuePair<string, PSObject?> ToKeyValuePair()
        {
            var val = GetValue();
            var value = val is not null ? PSObject.AsPSObject(val) : null;
            return new(Description.Name, value);
        }
    };

    private record ChoiceRecord(int Index, ToggleButton Element)
    {
        public bool IsChecked => Element.IsChecked ?? false;
    };

    public void WriteCommandLine(string promptText, TextRange commandLine)
    {
        Visibility = Visibility.Visible;
        Paragraph line = new(new Run($"{promptText} "));
        Outputs.Blocks.Add(line);

        using MemoryStream cmdLineStream = new();
        commandLine.Save(cmdLineStream, DataFormats.XamlPackage);

        var toRange = new TextRange(line.ContentEnd, line.ContentEnd);
        toRange.Load(cmdLineStream, DataFormats.XamlPackage);
        toRange.ApplyPropertyValue(TextElement.FontSizeProperty, Outputs.FontSize);
    }

    public void WritePSResult(ICollection<PSObject> psResults)
    {
        Visibility = Visibility.Visible;
        LastLine = null;
        if (psResults.Count == 0)
            return;

        Section outputSection = new();
        Outputs.Blocks.Add(outputSection);

        Collection<PSObject> formatedObjects = [];
        Collection<object> remainingObjects = [];
        foreach (var pso in psResults)
        {
            if (pso is null)
                continue;
            var obj = Utils.GetBaseObject(pso);
            switch (obj)
            {
                case string:
                case int or uint or long or ulong or short or ushort or byte or sbyte or float or double or decimal:
                case bool:
                case Enum:
                    WriteFormattedObjects(formatedObjects, outputSection);
                    WriteObjects(remainingObjects, outputSection);
                    outputSection.Blocks.Add(new Paragraph(new Run($"{obj}")));
                    continue;
            }
            var t = obj.GetType();
            if (t.Namespace == "Microsoft.PowerShell.Commands.Internal.Format")
            {
                WriteObjects(remainingObjects, outputSection);
                switch (t.Name)
                {
                    case "FormatStartData":
                        WriteFormattedObjects(formatedObjects, outputSection);
                        formatedObjects.Add(pso);
                        continue;
                    case "GroupStartData":
                    case "FormatEntryData":
                    case "GroupEndData":
                        formatedObjects.Add(pso);
                        continue;
                    case "FormatEndData":
                        formatedObjects.Add(pso);
                        WriteFormattedObjects(formatedObjects, outputSection);
                        continue;
                }
            }
            WriteFormattedObjects(formatedObjects, outputSection);
            remainingObjects.Add(obj);
        }
        WriteFormattedObjects(formatedObjects, outputSection);
        WriteObjects(remainingObjects, outputSection);
    }

    private static void WriteFormattedObjects(Collection<PSObject> formatedObjects, Section outputSection)
    {
        if (formatedObjects.Count == 0)
            return;

        try
        {
            var cmd = new PSCommand();
            cmd.AddCommand("Out-String")
               .AddParameter("Stream")
               .AddParameter("InputObject", formatedObjects);
            var lines = PowerShellRunner.Sub.SimpleInvoke<string>(cmd);
            Paragraph paragraph = new();
            outputSection.Blocks.Add(paragraph);
            foreach (var line in lines)
            {
                paragraph.Inlines.Add(line);
                paragraph.Inlines.Add(new LineBreak());
            }
        }
        finally
        {
            formatedObjects.Clear();
        }
    }

    private static void WriteObjects(Collection<object> objects, Section outputSection)
    {
        if (objects.Count == 0)
            return;

        try
        {
            var objectTreeList = objects.Count == 1
                ? ObjectTreeList.Build(objects[0])
                : ObjectTreeList.Build(objects);
            if (objectTreeList is null)
                return;

            if (objectTreeList.HasDisplayData)
            {
                Paragraph line = new(new Run(objectTreeList.DisplayData));
                outputSection.Blocks.Add(line);
            }
            if (objectTreeList.Count > 0)
            {
                var objectTree = new ObjectListView()
                {
                    DataContext = objectTreeList
                };
                var expander = new Expander()
                {
                    Header = objectTreeList.Description,
                    Content = objectTree,
                    MaxHeight = 500,
                    IsExpanded = true
                };
                outputSection.Blocks.Add(new BlockUIContainer(expander));
            }
        }
        finally
        {
            objects.Clear();
        }
    }
}
