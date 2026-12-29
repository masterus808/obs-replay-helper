param([Parameter(Mandatory)][string]$Archive, [string]$Screenshots)
$ErrorActionPreference = 'Stop'
$sandbox = Join-Path ([IO.Path]::GetTempPath()) ('replay-check-' + [guid]::NewGuid())
Expand-Archive -LiteralPath $Archive -DestinationPath $sandbox
$env:LOCALAPPDATA = $sandbox
$homeDir = Join-Path $sandbox 'OBS Replay Helper'
$items = (Get-ChildItem -LiteralPath $homeDir | Sort-Object Name).Name
if (($items -join ',') -ne 'app,README.txt,replay-notify.lua,Setup.vbs') { throw 'Unexpected package layout' }
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
$refs = @([Windows.Window].Assembly.Location,[Windows.Media.Brush].Assembly.Location,
    [Windows.DependencyObject].Assembly.Location,'System.Xaml','System.Windows.Forms','System.Xml','System.Drawing')
Add-Type -LiteralPath @("$homeDir\app\setup\ReplaySetup.cs","$homeDir\app\runtime\ReplayOverlay.cs") -ReferencedAssemblies $refs
$wizard = [ReplaySetup]::new($homeDir)
function Click([string]$name) {
    $wizard.View.FindName($name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
}
function Preview([string]$name) {
    if (!$Screenshots) { return }
    $view = $wizard.View.Content
    $view.Measure([Windows.Size]::new(936,614))
    $view.Arrange([Windows.Rect]::new(0,0,936,614))
    $view.UpdateLayout()
    $image = [Windows.Media.Imaging.RenderTargetBitmap]::new(936,614,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $image.Render($view)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($image))
    $file = [IO.File]::Open((Join-Path $Screenshots "$name.png"),'CreateNew')
    try { $encoder.Save($file) } finally { $file.Dispose() }
}
Preview setup
Click LightMode
Preview light
$second = [ReplaySetup]::new($homeDir)
if ($second.View.Resources['Base'].Color.ToString() -ne '#FFFFFFFF') { throw 'Light preference not saved' }
Click SystemMode
Click DarkMode
if ($wizard.View.Resources['Base'].Color.ToString() -ne '#FF101113') { throw 'Dark theme failed' }
Click NotifyTab
Preview notifications
Click ClipsTab
Preview storage
Click BootTab
Preview startup
Click ProfileTab
$wizard.View.FindName('Seconds').Text = '137'
$wizard.View.FindName('Memory').Text = '1234'
$target = $wizard.Export($sandbox)
$ini = Get-Content -Raw -LiteralPath (Join-Path $target 'basic.ini')
if ($ini -notmatch 'RecRBTime=137' -or $ini -notmatch 'RecRBSize=1234') { throw 'Invalid export' }
try { $wizard.Export($sandbox); throw 'Replaced existing folder' } catch [IO.IOException] { }
[ReplaySetup].GetMethod('Finish',[Reflection.BindingFlags]'NonPublic,Instance').Invoke($wizard,@($target))
Preview connect
$wizard.View.FindName('Banner').IsChecked = $false
$wizard.View.FindName('Folders').IsChecked = $false
$wizard.View.FindName('Duration').Text = '9'
$wizard.View.FindName('Scale').Text = '124'
$wizard.Save()
$loaded = [ReplaySetup]::new($homeDir)
if ($loaded.View.FindName('Banner').IsChecked -or $loaded.View.FindName('Folders').IsChecked -or
    $loaded.View.FindName('Duration').Text -ne '9' -or $loaded.View.FindName('Scale').Text -ne '124') {
    throw 'Settings did not persist'
}
$loaded.View.FindName('Duration').Text = '0'
try { $loaded.Save(); throw 'Invalid duration accepted' } catch [ArgumentException] { }
Write-Output "Verified layout, profile export and settings in $sandbox"
