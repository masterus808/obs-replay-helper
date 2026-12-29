# OBS Replay Helper

Press your OBS **Save Replay** hotkey to hear a confirmation sound, see a five-second banner on the active monitor, and find the clip in a folder named for the game.

![Replay saved banner for Counter-Strike 2 with a green countdown bar](docs/overlay.png)

**[Download the latest ZIP](https://github.com/masterus808/obs-replay-buffer/releases/latest/download/OBS-Replay-Helper.zip)** · Windows 10/11 · 64-bit OBS Studio

## Set up

1. Extract the ZIP to a permanent, writable folder. Keep all six files together.
2. In OBS, open **Settings → Output**. Check your recording path, enable **Replay Buffer**, and choose how many seconds to keep.
3. Under **Settings → Hotkeys**, assign **Save Replay** to a key combination that your game doesn't use.
4. Open **Tools → Scripts**, click **+**, and select `replay-notify.lua` from the extracted folder.
5. Click **Start Replay Buffer**, wait a few seconds, then press your hotkey.

For automatic buffering, add `--startreplaybuffer` to your OBS shortcut. Add `--minimize-to-tray` if you want OBS to start in the background. Use normal mode; safe mode disables scripts.

## Where clips go

OBS records the clip first. The helper then moves and renames that new file under your OBS recording folder. For example:

```text
Fortnite/
  Fortnite 2026.12.29 - 18.42.07.31.DVR.mp4
Desktop/
  Desktop 2026.12.29 - 19.03.22.84.DVR.mkv
```

The helper keeps the original extension and adds a numeric suffix if the destination already exists. It checks the foreground application when processing the save. Switching windows immediately can affect the result. If it can't identify a game, check `Desktop` inside the recording folder.

**Privacy:** An unfamiliar window's title can become a folder or filename. Check names before sharing clips. Local diagnostics can contain window titles and paths.

## Customize

Edit `CONFIG` near the top of [`replay-notify.lua`](OBS%20Replay%20Helper/replay-notify.lua), save, and reload the script in **Tools → Scripts**.

| Option | Default | Effect |
| --- | --- | --- |
| `triggerNotification` | `true` | Show the click-through banner and countdown. |
| `triggerSfx` | `true` | Play the sound when OBS reports a save. |
| `createSubdirectories` | `true` | Sort clips into game folders. |
| `matchNvidiaFilenames` | `true` | Use game names and timestamps. |
| `replayRootPath` | `"OBS"` | Follow the OBS recording path. An absolute folder path also works; use forward slashes in Lua. |
| `wavPath` | Bundled WAV | Choose a different PCM WAV file. |

For sound and notifications only, set both `createSubdirectories` and `matchNvidiaFilenames` to `false` and leave `replayRootPath` as `"OBS"`.

The banner's `DurationMs` and `SizeMultiplier` are in [`ReplayOverlay.cs`](OBS%20Replay%20Helper/ReplayOverlay.cs). Changes apply on the next save.

## Troubleshooting

| Symptom | Check |
| --- | --- |
| No clip | Confirm the buffer is running and the hotkey works in OBS. |
| Sound only | Look on the monitor with the active window. Try borderless mode if exclusive fullscreen hides the banner. |
| No sorting or banner | Check that the files stayed together and that Windows Script Host with VBScript, Windows PowerShell, and .NET Windows Forms are available. |
| Folder warning | Check the original recording folder, destination permissions, and `%LOCALAPPDATA%\OBS Replay Helper\replay-notify.log`. |

The Lua script launches `replay-toast.vbs`, which runs `replay-worker.ps1` in the background. The worker sorts the clip and loads the C# overlay. No OBS WebSocket connection, NVIDIA software, or network download is required.

To uninstall, remove the Lua script from **Tools → Scripts**. Previously saved clips stay where they are.

## Credit

The bundled completion sound is [TaskCompletedSound.wav from ShareX](https://github.com/ShareX/ShareX/blob/master/ShareX/Resources/TaskCompletedSound.wav). See the [ShareX repository](https://github.com/ShareX/ShareX) for its licensing information.
