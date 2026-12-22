using System.Windows;

namespace PSLauncher.Views;

public class CommandExecuteRequestedEventArgs(RoutedEvent routedEvent, CommandBox source)
    : RoutedEventArgs(routedEvent, source)
{
    public CommandBox CommandBox { get; } = source;
    public required string CommandLine { get; init; }
    public DateTime StartTime { get; } = DateTime.UtcNow;
}
