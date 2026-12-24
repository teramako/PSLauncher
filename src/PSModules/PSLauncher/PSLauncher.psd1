@{
RootModule = 'PSLauncher.psm1'
ModuleVersion = '0.0.5'
CompatiblePSEditions = 'Core'
GUID = 'b2b20172-d2b4-4af4-ba91-5e88801b1ff6'
Author = 'teramako'
CompanyName = ''
Copyright = '(c) teramako.All rights reserved.'
NestedModules = '..\..\PSLauncher.dll'
FunctionsToExport = @()
CmdletsToExport = @(
    'Get-GridColumn'
    'Set-GridColumn'
    'Out-GridView'
    'Get-CommandHistory'
    'Set-PSLauncherCulture'
)
VariablesToExport = @()
AliasesToExport = @(
    'gch'
    'spslc'
)
}
