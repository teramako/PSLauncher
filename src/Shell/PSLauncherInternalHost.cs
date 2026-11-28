using PSLauncher.Views;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Management.Automation;
using System.Management.Automation.Host;
using System.Security;

namespace PSLauncher.Shell;

internal class PSLauncherInternalHost(MainWindow window) : PSHostUserInterface
{
    private readonly MainWindow _window = window;
    public override PSHostRawUserInterface? RawUI => null;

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
        throw new NotImplementedException();
    }

    public override PSCredential PromptForCredential(string caption, string message, string userName, string targetName)
    {
        throw new NotImplementedException();
    }

    public override PSCredential PromptForCredential(string caption, string message, string userName, string targetName, PSCredentialTypes allowedCredentialTypes, PSCredentialUIOptions options)
    {
        throw new NotImplementedException();
    }

    public override string ReadLine()
    {
        throw new NotImplementedException();
    }

    public override SecureString ReadLineAsSecureString()
    {
        throw new NotImplementedException();
    }

    public override void Write(string value)
    {
        throw new NotImplementedException();
    }

    public override void Write(ConsoleColor foregroundColor, ConsoleColor backgroundColor, string value)
    {
        throw new NotImplementedException();
    }

    public override void WriteDebugLine(string message)
    {
        throw new NotImplementedException();
    }

    public override void WriteErrorLine(string value)
    {
        throw new NotImplementedException();
    }

    public override void WriteLine(string value)
    {
        throw new NotImplementedException();
    }

    public override void WriteProgress(long sourceId, ProgressRecord record)
    {
        throw new NotImplementedException();
    }

    public override void WriteVerboseLine(string message)
    {
        throw new NotImplementedException();
    }

    public override void WriteWarningLine(string message)
    {
        throw new NotImplementedException();
    }
}
