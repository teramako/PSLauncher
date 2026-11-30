using PSLauncher.Views;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Management.Automation;
using System.Management.Automation.Host;
using System.Security;

namespace PSLauncher.Shell;

internal class PSLauncherInternalHost(MainWindow window) : PSHostUserInterface, IHostUISupportsMultipleChoiceSelection
{
    private readonly MainWindow _window = window;
    public override PSHostRawUserInterface? RawUI { get; } = new PSLauncherHostRawUserInterface(window);
    public override bool SupportsVirtualTerminal => _window.VirtualTerminal.SupportsVirtualTerminal;
    public override Dictionary<string, PSObject?>? Prompt(string caption, string message, Collection<FieldDescription> descriptions)
    {
#if DEBUG
        Debug.Print($"[Host] Prompt {{ Captoin = {caption}, Message = {message} }}");
        foreach (var desc in descriptions)
        {
            Debug.Print($"{{ Label = {desc.Label}, Name = {desc.Name}, Type = {desc.ParameterTypeFullName}, Attributes = [{string.Join(',', desc.Attributes.Select(attr => $"{attr}"))}] }}");
        }
#endif

        var response = _window.Dispatcher.Invoke(() =>
        {
            var dialog = new PSPromptDialog(caption, message, descriptions);
            var dialogResult = dialog.ShowDialog();
            if (dialogResult is true)
            {
                return dialog.GetResult();
            }
            return null;
        }, System.Windows.Threading.DispatcherPriority.Normal);

        return response;
    }

    public override int PromptForChoice(string caption, string message, Collection<ChoiceDescription> choices, int defaultChoice)
    {
#if DEBUG
        Debug.Print($"[Host] PromptForChoice {{ Caption = {caption}, Message = {message}, Default = {defaultChoice}, Choices = [{string.Join(',', choices.Select(c => c.Label))}] }}");
#endif
        var response = _window.Dispatcher.Invoke(() =>
        {
            var dialog = new PSChoiceDialog(caption, message, choices, defaultChoice);
            var dialogResult = dialog.ShowDialog();
            if (dialogResult is true)
            {
                var results = dialog.Results;
                if (results.Count == 1)
                {
                    return results[0];
                }
            }
            throw new PromptingException("The prompt was canceled.", null, "PromptForChoiceCanceled", ErrorCategory.OperationStopped);
        }, System.Windows.Threading.DispatcherPriority.Normal);

#if DEBUG
        Debug.Print($"Result: {response}");
#endif
        return response;
    }

    public Collection<int> PromptForChoice(string? caption, string? message, Collection<ChoiceDescription> choices, IEnumerable<int>? defaultChoices)
    {
        defaultChoices ??= [];
#if DEBUG
        Debug.Print($"[Host] PromptForChoice {{ Caption = {caption}, Message = {message}, Default = [{string.Join(',', defaultChoices)}], Choices = [{string.Join(',', choices.Select(c => c.Label))}] }}");
#endif
        var response = _window.Dispatcher.Invoke(() =>
        {
            var dialog = new PSChoiceDialog(caption, message, choices, defaultChoices);
            var dialogResult = dialog.ShowDialog();
            if (dialogResult is true)
            {
                return dialog.Results;
            }

            throw new PromptingException("The prompt was canceled.", null, "PromptForChoiceCanceled", ErrorCategory.OperationStopped);
        }, System.Windows.Threading.DispatcherPriority.Normal);

        if (response.Count == 0)
        {
#if DEBUG
            Debug.Print($"Result: [{string.Join(',', defaultChoices)}] (Default)");
#endif
            return [.. defaultChoices];
        }
#if DEBUG
        Debug.Print($"Result: [{string.Join(',', response)}]");
#endif
        return response;
    }

    public override PSCredential? PromptForCredential(string? caption,
                                                      string? message,
                                                      string? userName,
                                                      string? targetName)
    {
#if DEBUG
        Debug.Print($"[Host] PromptForCredential {{ Caption = {caption}, Message = {message}, UserName = {userName}, TargetName = {targetName} }}");
#endif
        return PromptForCredential(caption, message, userName, targetName, PSCredentialTypes.Default, PSCredentialUIOptions.Default);
    }

    public override PSCredential? PromptForCredential(string? caption,
                                                      string? message,
                                                      string? userName,
                                                      string? targetName,
                                                      PSCredentialTypes allowedCredentialTypes,
                                                      PSCredentialUIOptions options)
    {
#if DEBUG
        Debug.Print($"[Host] PromptForCredential {{ Caption = {caption}, Message = {message}, UserName = {userName}, TargetName = {targetName}, Types = {allowedCredentialTypes}, Options = {options} }}");
#endif

        const string userNameFieldName = "UserName";
        const string passwordFieldName = "Password";
        var userNameField = new FieldDescription(userNameFieldName)
        {
            Label = "_UserName",
            DefaultValue = userName ?? string.Empty,
            IsMandatory = true,
        };
        var passwordField = new FieldDescription(passwordFieldName)
        {
            Label = "_Password",
            IsMandatory = true
        };
        passwordField.SetParameterType(typeof(SecureString));

        var response = _window.Dispatcher.Invoke(() =>
        {
            var dialog = new PSPromptDialog(caption, message, [userNameField, passwordField]);
            var dialogResult = dialog.ShowDialog();
            if (dialogResult is true)
            {
                return dialog.GetResult();
            }
            return null;
        }, System.Windows.Threading.DispatcherPriority.Normal);

        if (response is null)
            return null;

        var resultUserName = response[userNameFieldName]?.BaseObject as string;
        var resultPassword = response[passwordFieldName]?.BaseObject as SecureString;
        if (string.IsNullOrEmpty(resultUserName) || resultPassword is null)
            return null;

        if (!string.IsNullOrEmpty(targetName))
            resultUserName = $"{targetName}\\{resultUserName}";

        return new(resultUserName, resultPassword);
    }

    public override string? ReadLine()
    {
#if DEBUG
        Debug.Print($"[Host] ReadLine()");
#endif
        try
        {
            var task = _window.Dispatcher.Invoke(_window.VirtualTerminal.ReadLineAsync,
                                                 System.Windows.Threading.DispatcherPriority.Normal);
            return task.GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            throw new PipelineStoppedException("ReadLine was stopped", ex);
        }
    }

    public override SecureString? ReadLineAsSecureString()
    {
#if DEBUG
        Debug.Print($"[Host] ReadLineAsSecureString()");
#endif
        try
        {
            var task = _window.Dispatcher.Invoke(_window.VirtualTerminal.ReadLineAsSecureString,
                                                 System.Windows.Threading.DispatcherPriority.Normal);
            return task.GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            throw new PipelineStoppedException("ReadLineAsSecureString was stopped", ex);
        }
    }

    public override void Write(string value)
    {
#if DEBUG
        Debug.Print($"[Host] Write {{ Value = {value} }}");
#endif
        WriteToVirtualTerminal((ConsoleColor)(-1), (ConsoleColor)(-1), value);
    }

    public override void Write(ConsoleColor foregroundColor, ConsoleColor backgroundColor, string value)
    {
#if DEBUG
        Debug.Print($"[Host] Write {{ Value = {value}, [{foregroundColor}, {backgroundColor}] }}");
#endif
        WriteToVirtualTerminal(foregroundColor, backgroundColor, value);
    }

    private void WriteToVirtualTerminal(ConsoleColor foregroundColor, ConsoleColor backgroundColor, string value, bool asLine = false)
    {
        _window.Dispatcher.Invoke(() =>
        {
            _window.VirtualTerminal.Write(foregroundColor, backgroundColor, value, asLine);
        });
    }

    public override void WriteDebugLine(string message)
    {
#if DEBUG
        Debug.Print($"[Host] WriteDebugLine {{ Message = {message} }}");
#endif
        WriteToVirtualTerminal(ConsoleColor.Yellow, (ConsoleColor)(-1), message, true);
    }

    public override void WriteErrorLine(string value)
    {
#if DEBUG
        Debug.Print($"[Host] WriteErrorLine {{ Value = {value} }}");
#endif
        WriteToVirtualTerminal(ConsoleColor.Red, (ConsoleColor)(-1), value, true);
    }

    public override void WriteLine(string value)
    {
#if DEBUG
        Debug.Print($"[Host] WriteLine {{ Value = {value} }}");
#endif
        WriteToVirtualTerminal((ConsoleColor)(-1), (ConsoleColor)(-1), value, true);
    }

    public override void WriteProgress(long sourceId, ProgressRecord record)
    {
#if DEBUG
        Debug.Print($"[Host] WriteProgress {{ SourceId = {sourceId}, {{ Id = {record.ActivityId}, Ac = {record.Activity}, SD = {record.StatusDescription}, CP = {record.CurrentOperation}, PC = {record.PercentComplete}, SR = {record.SecondsRemaining} }} }}");
#endif
        _ = _window.Dispatcher.InvokeAsync(() =>
        {
            _window.WriteProgress(sourceId, record);
        }, System.Windows.Threading.DispatcherPriority.Background);
    }

    public override void WriteVerboseLine(string message)
    {
#if DEBUG
        Debug.Print($"[Host] WriteVerboseLine {{ Message = {message} }}");
#endif
        WriteToVirtualTerminal(ConsoleColor.Yellow, (ConsoleColor)(-1), message, true);
    }

    public override void WriteWarningLine(string message)
    {
#if DEBUG
        Debug.Print($"[Host] WriteWarningLine {{ Message = {message} }}");
#endif
        WriteToVirtualTerminal(ConsoleColor.Yellow, (ConsoleColor)(-1), message, true);
    }
}
