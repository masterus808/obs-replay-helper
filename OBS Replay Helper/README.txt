OBS Replay Helper | Windows 10/11, 64-bit OBS Studio

Setup
1. Extract the entire folder somewhere permanent. Keep all six files together.
2. In OBS, open Settings > Output. Check your recording path and enable Replay
   Buffer. Under Settings > Hotkeys, assign a key to Save Replay.
3. Open Tools > Scripts, click + and select replay-notify.lua.
4. Start Replay Buffer, wait a few seconds, then press your Save Replay key.

The helper plays a sound and moves each new replay into a game subfolder
inside your OBS recording folder. It renames clips using the game and time,
keeping the file extension. Existing clips are left alone. Detection uses the
active app and window title, so a non-game window title can become a filename.
Check filenames before sharing. If detection fails, look in Desktop under your
recording folder. The five-second banner follows the active monitor. For games
that hide desktop overlays in exclusive fullscreen, try borderless mode.

Options
Edit CONFIG near the top of replay-notify.lua, then reload it in Tools > Scripts.
- triggerNotification and triggerSfx control the banner and sound separately.
- Set createSubdirectories and matchNvidiaFilenames both to false to keep the
  original OBS folder and filenames.
- Leave replayRootPath as "OBS" to follow the recording folder automatically.
- To use a different WAV sound, replace TaskCompletedSound.wav with a PCM WAV.
  Included sound: ShareX, TaskCompletedSound.wav (github.com/ShareX/ShareX).

Troubleshooting
OBS must run in normal mode. The helper uses Windows Script Host (VBScript),
Windows PowerShell and .NET Windows Forms. No downloads or WebSocket needed.
If only the sound works, check whether Windows permits these scripts to run.
Diagnostic logs can include local paths and window titles. Keep them private:
%LOCALAPPDATA%\OBS Replay Helper\replay-notify.log
To stop the helper, remove replay-notify.lua from Tools > Scripts.
