using System.Windows;

namespace PSLauncher.Views;

public class CommandCompletionRequestedEventArgs(RoutedEvent routedEvent, CommandBox source)
    : RoutedEventArgs(routedEvent, source)
{
    public CommandBox CommandBox { get; } = source;
    public required string CommandLine { get; init; }
    public required int CursorPosition { get; init; }
    public required int CurorOffset { get; init; }
    /// <summary>
    /// If set to true, automatically accepts the single match if only one completion is found.
    /// </summary>
    public bool AutoAcceptSingleMatch { get; init; }
}
