using PSLauncher.PSCompleters;
using System.Globalization;
using System.Management.Automation;

namespace PSLauncher.PSCommands;

[Cmdlet(VerbsCommon.Set, "PSLauncherCulture")]
[OutputType(typeof(void))]
[Alias("spslc")]
public class SetPSLauncherCultureCommand : PSCmdlet
{
    [Parameter(Position = 0)]
    [AllowEmptyString]
    [ArgumentCompleter(typeof(CultureInfoCompleter))]
    public string? Culture { get; set; }

    [Parameter(Position = 1)]
    [AllowEmptyString]
    [ArgumentCompleter(typeof(CultureInfoCompleter))]
    public string? UICulture { get; set; }

    private CultureInfo? _culture;
    private CultureInfo? _uiculture;

    protected override void BeginProcessing()
    {
        if (Culture is not null)
        {
            _culture = string.IsNullOrEmpty(Culture)
                ? CultureInfo.InvariantCulture
                : CultureInfo.GetCultureInfo(Culture);
        }

        if (UICulture is not null)
        {
            _uiculture = string.IsNullOrEmpty(UICulture)
                ? CultureInfo.InvariantCulture
                : CultureInfo.GetCultureInfo(UICulture);
        }
    }

    protected override void EndProcessing()
    {
        if (_culture is not null)
        {
            WriteVerbose($"Set CultureInfo: {_culture}");
            CultureInfo.CurrentCulture = _culture;
        }

        if (_uiculture is not null)
        {
            WriteVerbose($"Set UI CultureInfo: {_uiculture}");
            CultureInfo.CurrentUICulture = _uiculture;
        }

        App.Current.Dispatcher.Invoke(() =>
        {
            if (_culture is not null)
            {
                CultureInfo.CurrentCulture = _culture;
            }

            if (_uiculture is not null)
            {
                CultureInfo.CurrentUICulture = _uiculture;
            }
        });
    }
}
