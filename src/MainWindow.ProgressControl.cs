using PSLauncher.Models;
using PSLauncher.Views;
using System.Management.Automation;
using System.Windows;
using ProgressId = (long SourceId, int ActivityId);

namespace PSLauncher;

public partial class MainWindow
{
    private readonly Dictionary<ProgressId, PSProgressDataContext> ProgressList = [];

    public void WriteProgress(long sourceId, ProgressRecord record)
    {
        ProgressId id = (sourceId, record.ActivityId);
        PSProgressDataContext? progressData;
        if (ProgressList.TryGetValue(id, out progressData))
        {
            progressData.SetRecord(record);
            return;
        }

        var indentLevel = ProgressList.TryGetValue((sourceId, record.ParentActivityId), out var perentProgressData)
            ? perentProgressData.IndentLevel + 1
            : 0;

        progressData = new(record, indentLevel);
        var progressControl = new PSProgressBarControl
        {
            DataContext = progressData
        };
        ProgressBox.Children.Add(progressControl);
        ProgressList.Add(id, progressData);

        ProgressBox.Visibility = Visibility.Visible;
    }

    public void ClearProgressBox()
    {
        ProgressList.Clear();
        ProgressBox.Children.Clear();
        ProgressBox.Visibility = Visibility.Collapsed;
    }
}
