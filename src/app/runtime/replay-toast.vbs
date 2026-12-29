Option Explicit
Dim shell, fso, env, command, args, replayPath, workerPath, notificationEnabled, rootPath, createSubdirectories, nvidiaStyleNames, replayTimestamp
Set args = WScript.Arguments
Set shell = CreateObject("WScript.Shell")
Set fso = CreateObject("Scripting.FileSystemObject")
Set env = shell.Environment("PROCESS")
If args.Count >= 3 Then
    replayPath = ""
    notificationEnabled = "true"
    rootPath = ""
    createSubdirectories = "true"
    nvidiaStyleNames = "true"
    replayTimestamp = ""
    If args.Count > 0 Then replayPath = args(0)
    If args.Count > 1 Then notificationEnabled = LCase(args(1))
    If args.Count > 2 Then rootPath = args(2)
    If args.Count > 3 Then createSubdirectories = LCase(args(3))
    If args.Count > 4 Then nvidiaStyleNames = LCase(args(4))
    If args.Count > 5 Then replayTimestamp = args(5)
    workerPath = fso.BuildPath(fso.GetParentFolderName(WScript.ScriptFullName), "replay-worker.ps1")
    env("OBS_REPLAY_PATH") = replayPath
    env("OBS_TRIGGER_NOTIFICATION") = notificationEnabled
    env("OBS_REPLAY_ROOT") = rootPath
    env("OBS_CREATE_SUBDIRECTORIES") = createSubdirectories
    env("OBS_NVIDIA_STYLE_NAMES") = nvidiaStyleNames
    env("OBS_REPLAY_TIMESTAMP") = replayTimestamp
    If args.Count > 6 Then env("OBS_REPLAY_DURATION") = args(6)
    If args.Count > 7 Then env("OBS_REPLAY_SIZE") = args(7)
    env("OBS_REPLAY_HELPER") = workerPath
Else
    WScript.Quit 1
End If
command = "powershell.exe -NoLogo -NoProfile -NonInteractive -WindowStyle Hidden -Command " & _
    Chr(34) & "Invoke-Expression (Get-Content -Raw -LiteralPath $env:OBS_REPLAY_HELPER)" & Chr(34)
shell.Run command, 0, False
