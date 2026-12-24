using System.Collections;
using System.Globalization;
using System.Management.Automation;
using System.Management.Automation.Language;

namespace PSLauncher.PSCompleters;

public sealed class CultureInfoCompleter : IArgumentCompleter
{
    public IEnumerable<CompletionResult> CompleteArgument(string commandName,
                                                          string parameterName,
                                                          string wordToComplete,
                                                          CommandAst commandAst,
                                                          IDictionary fakeBoundParameters)
    {
        if (string.IsNullOrEmpty(wordToComplete))
        {
            yield return new("''",
                             CultureInfo.InvariantCulture.EnglishName,
                             CompletionResultType.ParameterValue,
                             CultureInfo.InvariantCulture.DisplayName);
        }
        foreach (var culture in CultureInfo.GetCultures(CultureTypes.SpecificCultures))
        {
            if (culture.Name.StartsWith(wordToComplete, StringComparison.OrdinalIgnoreCase))
            {
                yield return new(culture.Name,
                                 $"{culture.Name} - {culture.EnglishName}",
                                 CompletionResultType.ParameterValue,
                                 culture.DisplayName);
            }
        }
    }
}
