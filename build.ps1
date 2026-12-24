# Rebuilds MonitorHub.exe from the source files, using the compiler that comes with Windows.
# Exit Monitor Hub from its tray icon first, or the file will be in use.
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$exe = "$PSScriptRoot\MonitorHub.exe"
$ico = "$PSScriptRoot\MonitorHub.ico"
$common = '/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/codepage:65001', "/lib:$fw\WPF", '/r:PresentationFramework.dll', '/r:PresentationCore.dll', '/r:WindowsBase.dll',
    '/r:UIAutomationTypes.dll', '/r:System.Xaml.dll', '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Management.dll', '/r:System.Runtime.Serialization.dll', "/resource:$PSScriptRoot\Theme.xaml,Theme.xaml", "/out:$exe"
$common += Get-ChildItem "$PSScriptRoot\art\*.png" | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" }
$src = 'App.cs', 'Core.cs', 'RealScreens.cs', 'Demo.cs', 'Themes.cs', 'Mascot.cs' | ForEach-Object { "$PSScriptRoot\$_" }

if (-not (Test-Path $ico)) {
    & "$fw\csc.exe" $common $src
    if ($LASTEXITCODE) { exit 1 }
    Start-Process $exe -ArgumentList '--icon', "`"$ico`"" -Wait
}
& "$fw\csc.exe" $common "/win32icon:$ico" $src
exit $LASTEXITCODE
