using PSLauncher.Models;
using System.Management.Automation;

namespace PSLauncher.PSCommands;

[Cmdlet(VerbsCommon.Get, "CommandHistory")]
[Alias("gch")]
public class GetCommandHistoryCommand : Cmdlet
{
    [Parameter(Position = 0)]
    [ValidateRange(ValidateRangeKind.Positive)]
    public int Count { get; set; }

    protected override void EndProcessing()
    {
        var histories = App.Current.Dispatcher.Invoke(GetHistories,
                                                      System.Windows.Threading.DispatcherPriority.Background);

        if (Count > 0)
            histories = histories.TakeLast(Count);

        WriteObject(histories, true);
    }

    private IEnumerable<CommandHistory.HistoryInfo> GetHistories()
    {
        return App.Current.MainWindow is MainWindow mainWindow
            ? mainWindow.MainCommandBox.History.GetHistories()
            : [];
    }
}
