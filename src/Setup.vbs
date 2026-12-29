Option Explicit
Dim shell, fs, env, code, result
Set shell = CreateObject("WScript.Shell")
Set fs = CreateObject("Scripting.FileSystemObject")
Set env = shell.Environment("PROCESS")
env("REPLAY_SETUP_DIR") = fs.GetParentFolderName(WScript.ScriptFullName)
code = "$ErrorActionPreference='Stop'; Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase; " & _
       "$refs=@([Windows.Window].Assembly.Location,[Windows.Media.Brush].Assembly.Location,[Windows.DependencyObject].Assembly.Location,'System.Xaml','System.Windows.Forms','System.Xml','System.Drawing'); " & _
       "Add-Type -LiteralPath @((Join-Path $env:REPLAY_SETUP_DIR 'app\setup\ReplaySetup.cs'),(Join-Path $env:REPLAY_SETUP_DIR 'app\runtime\ReplayOverlay.cs')) -ReferencedAssemblies $refs; " & _
       "[ReplaySetup]::Launch($env:REPLAY_SETUP_DIR)"
result = shell.Run("powershell.exe -NoLogo -NoProfile -STA -WindowStyle Hidden -Command " & Chr(34) & code & Chr(34), 0, True)
If result <> 0 Then MsgBox "Setup could not open. Extract all files together or follow the manual instructions in README.txt.", 48, "OBS Replay Helper"
