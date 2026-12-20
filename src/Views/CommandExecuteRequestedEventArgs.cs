using System.Windows;

namespace PSLauncher.Views;

public class CommandExecuteRequestedEventArgs : RoutedEventArgs
{
    public CommandExecuteRequestedEventArgs(RoutedEvent routedEvent, object source)
        : base(routedEvent, source)
    {
    }

    public required string CommandLine { get; init; }
    public DateTime StartTime { get; } = DateTime.UtcNow;
}
