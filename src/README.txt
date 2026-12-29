OBS Replay Helper | Windows 10/11, 64-bit OBS Studio

Setup
1. Extract the entire folder somewhere permanent. Keep the files together.
2. Run Setup.vbs to create a separate profile for import into OBS, or use your
   current profile: open Settings > Output. Check your recording path and enable Replay
   Buffer. Under Settings > Hotkeys, assign a key to Save Replay.
3. Open Tools > Scripts, click + and select replay-notify.lua.
4. Start Replay Buffer, wait a few seconds, then press your Save Replay key.

Optional: press Win + R and enter shell:startup. In Setup.vbs > Startup,
choose Prepare shortcut, select obs64.exe, confirm, then paste into that folder.
For an existing shortcut, edit Properties > Target and append a space and:
--startreplaybuffer --minimize-to-tray
This starts buffering in the background at sign-in.

The helper plays a sound and moves each new replay into a game subfolder
inside your OBS recording folder. It renames clips using the game and time,
keeping the file extension. Existing clips are left alone. Detection uses the
active app and window title, so a non-game window title can become a filename.
Check filenames before sharing. If detection fails, look in Desktop under your
recording folder. The five-second banner follows the active monitor. For games
that hide desktop overlays in exclusive fullscreen, try borderless mode.

Options
Open Setup.vbs > Notifications or Clip storage and click Save changes. Changes
apply on the next replay. Advanced users can also edit app/config.lua.
- triggerNotification and triggerSfx control the banner and sound separately.
- Set createSubdirectories and matchNvidiaFilenames both to false to keep the
  original OBS folder and filenames.
- Leave replayRootPath as "OBS" to follow the recording folder automatically.
- Use Choose WAV to pick a PCM WAV. Clear the path to restore the default.
  Included sound: ShareX, TaskCompletedSound.wav (see app/licenses/NOTICE.txt).

Troubleshooting
OBS must run in normal mode. The helper uses Windows Script Host (VBScript),
Windows PowerShell and .NET Windows Forms. No downloads or WebSocket needed.
If only the sound works, check whether Windows permits these scripts to run.
Keep diagnostic logs private:
%LOCALAPPDATA%\OBS Replay Helper\replay-notify.log
To stop the helper, remove replay-notify.lua from Tools > Scripts.
