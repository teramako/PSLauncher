using System.Collections.ObjectModel;
using System.Management.Automation.Host;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace PSLauncher.Views;

/// <summary>
/// Represents a dialog that presents one or more choices and returns the selected choice indices.
/// </summary>
/// <remarks>
/// Use the constructor that accepts one default choice for single selection or an enumerable of default
/// choices for multiple selection.
/// </remarks>
public partial class PSChoiceDialog : Window
{
    public PSChoiceDialog()
    {
        InitializeComponent();
    }
    public PSChoiceDialog(string? caption, string? message, Collection<ChoiceDescription> choices, int defaultChoice) : this()
    {
        Caption = caption;
        Message = message;
        BuildChoices(choices, defaultChoice);
    }
    public PSChoiceDialog(string? caption, string? message, Collection<ChoiceDescription> choices, IEnumerable<int> defaultChoices) : this()
    {
        CanSelectMultiple = true;
        Caption = caption;
        Message = message;
        BuildChoices(choices, defaultChoices);
    }

    public bool CanSelectMultiple { get; }

    public string? Caption
    {
        get;
        set
        {
            if (!string.IsNullOrEmpty(value))
            {
                Title = value;
            }
            field = value;
        }
    }
    public string? Message
    {
        get;
        set
        {
            if (string.IsNullOrEmpty(value))
            {
                MessageBox.Visibility = Visibility.Collapsed;
            }
            else
            {
                MessageBox.Text = value;
                MessageBox.Visibility = Visibility.Visible;
            }
            field = value;
        }
    }

    private record ChoiceRecord(int Index, UIElement Element)
    {
        public bool IsChecked => Element switch
        {
            CheckBox checkBox => checkBox.IsChecked ?? false,
            RadioButton radioButton => radioButton.IsChecked ?? false,
            _ => false
        };
    };

    private List<ChoiceRecord> choiceList = [];

    private void BuildChoices(Collection<ChoiceDescription> choices, int defaultChoice)
    {
        var rowIndex = 0;

        ChoiceBox.Children.Clear();
        choiceList.Clear();

        foreach (var choice in choices)
        {
            var radioButton = new RadioButton
            {
                Content = NormalizeLabel(choice.Label),
                IsChecked = rowIndex == defaultChoice,
                ToolTip = choice.HelpMessage,
                VerticalAlignment = VerticalAlignment.Center
            };

            ChoiceBox.Children.Add(radioButton);
            choiceList.Add(new(rowIndex, radioButton));

            rowIndex++;
        }
    }
    private void BuildChoices(Collection<ChoiceDescription> choices, IEnumerable<int> defaultChoices)
    {
        var rowIndex = 0;

        ChoiceBox.Children.Clear();
        choiceList.Clear();

        var defaultChoiseSet = defaultChoices.ToHashSet();
        foreach (var choice in choices)
        {
            var checkBox = new CheckBox
            {
                Content = NormalizeLabel(choice.Label),
                IsChecked = defaultChoices.Contains(rowIndex),
                ToolTip = choice.HelpMessage,
                VerticalAlignment = VerticalAlignment.Center
            };

            ChoiceBox.Children.Add(checkBox);
            choiceList.Add(new(rowIndex, checkBox));

            rowIndex++;
        }
    }

    [GeneratedRegex(@"&[a-zA-Z0-9]")]
    private static partial Regex LabelRegex();
    private static readonly Regex labelReg = LabelRegex();

    private static string NormalizeLabel(string text)
    {
        var m = labelReg.Match(text);
        if (m.Success)
        {
            return $"{text[..m.Index]}_{m.ValueSpan[1]}{text[(m.Index + m.ValueSpan.Length)..]}";
        }
        return text;
    }

    public Collection<int> Results { get; private set; } = [];

    private void OnOK(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (CanSelectMultiple)
        {
            Results = [.. choiceList.Where(item => item.IsChecked).Select(item => item.Index)];
        }
        else
        {
            var item = choiceList.FirstOrDefault(item => item.IsChecked);
            Results = item is null ? [] : [item.Index];
        }
        if (Results.Count == 0)
        {
            return;
        }
        DialogResult = true;
        Close();
    }
    private void OnCancel(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        DialogResult = false;
        Results = [];
        Close();
    }
}
