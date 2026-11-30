using System.Diagnostics;
using System.Management.Automation.Host;

namespace PSLauncher.Shell;

internal class PSLauncherHostRawUserInterface(MainWindow window) : PSHostRawUserInterface
{
    private readonly MainWindow _window = window;
    public override ConsoleColor ForegroundColor
    {
        get => _window.VirtualTerminal.ForegroundColor;
        set => _window.VirtualTerminal.ForegroundColor = value;
    }
    public override ConsoleColor BackgroundColor
    {
        get => _window.VirtualTerminal.BackgroundColor;
        set => _window.VirtualTerminal.BackgroundColor = value;
    }

    public override Coordinates CursorPosition
    {
        get => _window.VirtualTerminal.CursorPosition;
        set => _window.VirtualTerminal.CursorPosition = value;
    }

    /// <remarks>
    /// Dummy
    /// </remarks>
    /// <inheritdoc/>
    public override Coordinates WindowPosition { get; set; }

    /// <remarks>
    /// Dummy
    /// </remarks>
    /// <inheritdoc/>
    public override int CursorSize { get; set => field = Math.Clamp(value, 1, 100); } = 25;

    /// <remarks>
    /// Dummy
    /// </remarks>
    /// <inheritdoc/>
    public override Size BufferSize { get; set; } = new(120, 50);

    /// <remarks>
    /// Dummy
    /// </remarks>
    /// <inheritdoc/>
    public override Size WindowSize { get; set; } = new(120, 50);

    /// <remarks>
    /// Dummy
    /// </remarks>
    /// <inheritdoc/>
    public override Size MaxWindowSize { get; } = new(120, 50);

    /// <remarks>
    /// Dummy
    /// </remarks>
    /// <inheritdoc/>
    public override Size MaxPhysicalWindowSize { get; } = new(120, 50);

    public override bool KeyAvailable => _window.VirtualTerminal.KeyAvailable;

    public override string WindowTitle
    {
        get => _window.VirtualTerminal.WindowTitle;
        set => _window.VirtualTerminal.WindowTitle = value;
    }

    /// <remarks>
    /// Do nothing
    /// </remarks>
    /// <inheritdoc/>
    public override void FlushInputBuffer()
    {
#if DEBUG
        Debug.Print("[RawUI] FlushInputBuffer()");
#endif
    }

    public override BufferCell[,] GetBufferContents(Rectangle rectangle)
    {
#if DEBUG
        Debug.Print($"[RawUI] BufferCell({rectangle})");
#endif
        return new BufferCell[rectangle.Bottom - rectangle.Top + 1, rectangle.Right - rectangle.Left + 1];
    }

    /// <remarks>
    /// Not supported currently.
    /// </remarks>
    /// <inheritdoc/>
    public override KeyInfo ReadKey(ReadKeyOptions options)
    {
#if DEBUG
        Debug.Print($"[RawUI] ReadKey({options})");
#endif
        throw new NotSupportedException("PSLauncher doesn't support ReadKey");
    }

    /// <remarks>
    /// Do nothing
    /// </remarks>
    /// <inheritdoc/>
    public override void ScrollBufferContents(Rectangle source, Coordinates destination, Rectangle clip, BufferCell fill)
    {
#if DEBUG
        Debug.Print($"[RawUI] ScrollBufferContents({source}, {destination}, {clip}, {fill})");
#endif
    }

    /// <remarks>
    /// Do nothing
    /// </remarks>
    /// <inheritdoc/>
    public override void SetBufferContents(Coordinates origin, BufferCell[,] contents)
    {
#if DEBUG
        Debug.Print($"[RawUI] SetBufferContents({origin}, {contents})");
#endif
    }

    /// <remarks>
    /// Do nothing
    /// </remarks>
    /// <inheritdoc/>
    public override void SetBufferContents(Rectangle rectangle, BufferCell fill)
    {
#if DEBUG
        Debug.Print($"[RawUI] SetBufferContents({rectangle}, {fill})");
#endif
    }
}
