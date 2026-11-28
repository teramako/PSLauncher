using System.Collections.ObjectModel;
using System.Management.Automation;
using System.Management.Automation.Host;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PSLauncher.Views;

/// <summary>
/// Represents a dialog for collecting values for PowerShell prompt fields.
/// </summary>
/// <remarks>
/// Creates input controls based on each field description and validates mandatory values before
/// returning the results.
/// </remarks>
public partial class PSPromptDialog : Window
{
    public PSPromptDialog()
    {
        InitializeComponent();
    }
    public PSPromptDialog(string? caption, string? message, Collection<FieldDescription> descriptions) : this()
    {
        Caption = caption;
        Message = message;
        BuildPrompts(descriptions);
    }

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

    private readonly Dictionary<string, PromptRecord> fieldDict = [];
    private record PromptRecord(FieldDescription Description, Label LabelBox, UIElement InputBox)
    {
        private object? GetValue()
        {
            object? value = InputBox switch
            {
                CheckBox checkBox=> checkBox.IsChecked,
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

    public Dictionary<string, PSObject?> GetResult()
    {
        return fieldDict.Values.Select(val => val.ToKeyValuePair()).ToDictionary();
    }

    public void BuildPrompts(Collection<FieldDescription> descriptions)
    {
        var rowIndex = 0;

        GridBox.Children.Clear();
        GridBox.RowDefinitions.Clear();
        fieldDict.Clear();

        foreach (var desc in descriptions)
        {
            GridBox.RowDefinitions.Add(new() { MinHeight = 40 });

            var name = desc.Name;
            var labelBox = CreateLabel(desc);
            Grid.SetRow(labelBox, rowIndex);
            Grid.SetColumn(labelBox, 0);
            GridBox.Children.Add(labelBox);

            if (desc.IsMandatory)
            {
/// <summary>
/// PromptDialog.xaml の相互作用ロジック
/// </summary>
                var indicator = new TextBlock
                {
                    Text = "*",
                    Foreground = Brushes.Magenta,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                Grid.SetRow(indicator, rowIndex);
                Grid.SetColumn(indicator, 1);
                GridBox.Children.Add(indicator);
            }

            var inputBox = CreateInputBox(desc);
            Grid.SetRow(inputBox, rowIndex);
            Grid.SetColumn(inputBox, 2);
            GridBox.Children.Add(inputBox);

            labelBox.Target = inputBox;

            fieldDict[name] = new(desc, labelBox, inputBox);
            rowIndex++;
        }
    }
    private static UIElement CreateInputBox(FieldDescription desc)
    {
        switch (desc.ParameterTypeFullName)
        {
            case "System.Boolean":
                return new CheckBox
                {
                    IsChecked = desc.DefaultValue?.BaseObject is true,
                    VerticalAlignment = VerticalAlignment.Center
                };
            case "System.Security.SecureString":
                return new PasswordBox()
                {
                    VerticalAlignment = VerticalAlignment.Center
                };
            case "System.String":
            default:
                return new TextBox
                {
                    Text = $"{desc.DefaultValue}",
                    VerticalAlignment = VerticalAlignment.Center
                };
        }
    }
    private static Label CreateLabel(FieldDescription desc)
    {
        return CreateLabel(desc.Name, desc.Label, desc.HelpMessage);
    }
    private static Label CreateLabel(string name, string? contentText, string? helpMessage = null)
    {
        if (string.IsNullOrEmpty(contentText))
        {
            contentText = name;
        }
        var accessText = new AccessText { Text = contentText };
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

    private bool ValidateResults()
    {
        return fieldDict.Values.All(val => val.Validate());
    }

    private void OnOK(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (!ValidateResults())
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
        Close();
    }
}
