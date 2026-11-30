using System.ComponentModel;
using System.Diagnostics;
using System.Management.Automation;
using System.Windows;

namespace PSLauncher.Models;

/// <summary>
/// Represents the state of a PowerShell progress record for data binding.
/// </summary>
internal class PSProgressDataContext : INotifyPropertyChanged
{
    public PSProgressDataContext(ProgressRecord record, int indentLevel = 0)
    {
        Id = record.ActivityId;
        ParentId = record.ParentActivityId;
        IndentLevel = indentLevel;

        SetRecord(record);
    }

    public void SetRecord(ProgressRecord record)
    {
        if (record.RecordType is ProgressRecordType.Completed)
        {
            _stopWatch.Stop();
            Visibility = Visibility.Collapsed;
            return;
        }
        Visibility = Visibility.Visible;

        Activity = record.Activity;
        StatusDescription = record.StatusDescription;
        CurrentOperation = record.CurrentOperation;

        if (record.PercentComplete < 0)
        {
            if (record.SecondsRemaining < 0)
            {
                IsIndeterminate = true;
                SecondsRemaining = -1;
                PercentComplete = -1;
            }
            else
            {
                // See: https://github.com/PowerShell/PowerShell/blob/5fe72b3dfa98de0512497e1f4e4d8aaba99ecd59/src/System.Management.Automation/engine/ProgressRecord.cs#L361-L426
                int secondsRemaining = record.SecondsRemaining;
                TimeSpan timeElapsed = _stopWatch.Elapsed;
                double b = secondsRemaining / 9.0;
                double a = 100.0 * b;
                double percentageRemaining = a / (timeElapsed.TotalSeconds + b);
                double percentageCompleted = 100.0 - percentageRemaining;

                IsIndeterminate = false;
                SecondsRemaining = secondsRemaining;
                PercentComplete = (int)Math.Floor(percentageCompleted);
            }
        }
        else
        {
            IsIndeterminate = false;
            PercentComplete = record.PercentComplete;
        }
    }

    private Stopwatch _stopWatch = Stopwatch.StartNew();

    public int Id { get; }
    public int ParentId { get; }
    public int IndentLevel { get; }
    public Visibility Visibility
    {
        get;
        private set
        {
            if (field != value)
            {
                field = value;
                PropertyChanged?.Invoke(this, new(nameof(Visibility)));
            }
        }
    }
    public string Activity
    {
        get;
        private set
        {
            var val = value ?? string.Empty;
            if (field != val)
            {
                field = val;
                PropertyChanged?.Invoke(this, new(nameof(Activity)));
            }
        }
    } = string.Empty;
    public string StatusDescription
    {
        get;
        private set
        {
            var val = value ?? string.Empty;
            if (field != val)
            {
                field = val;
                PropertyChanged?.Invoke(this, new(nameof(StatusDescription)));
            }
        }
    } = string.Empty;
    public string CurrentOperation
    {
        get;
        private set
        {
            var val = value ?? string.Empty;
            if (field != val)
            {
                field = val;
                PropertyChanged?.Invoke(this, new(nameof(CurrentOperation)));
            }
        }
    } = string.Empty;
    public bool IsIndeterminate
    {
        get;
        private set
        {
            if (field != value)
            {
                field = value;
                PropertyChanged?.Invoke(this, new(nameof(IsIndeterminate)));
            }
        }
    }
    public bool IsAvailablePercentComplete
    {
        get;
        private set
        {
            if (field != value)
            {
                field = value;
                PropertyChanged?.Invoke(this, new(nameof(IsAvailablePercentComplete)));
            }
        }
    }
    public int PercentComplete
    {
        get;
        private set
        {
            IsAvailablePercentComplete = value >= 0;
            if (field != value)
            {
                field = value;
                PropertyChanged?.Invoke(this, new(nameof(PercentComplete)));
            }
        }
    } = -1;

    public bool IsAvailableSecondsRemaining
    {
        get;
        private set
        {
            if (field != value)
            {
                field = value;
                PropertyChanged?.Invoke(this, new(nameof(IsAvailableSecondsRemaining)));
            }
        }
    }
    public int SecondsRemaining
    {
        get;
        private set
        {
            IsAvailableSecondsRemaining = value > 0;
            if (field != value)
            {
                field = value;
                PropertyChanged?.Invoke(this, new(nameof(SecondsRemaining)));
            }
        }
    } = -1;
    public event PropertyChangedEventHandler? PropertyChanged;
}
