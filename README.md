<div align="center">

# OBS Replay Helper

**NVIDIA App–style Instant Replay notifications for OBS Studio**

Press your save hotkey. Hear the chime, see the game name, and find the clip in its own folder.

<img src="docs/overlay.png" alt="Replay saved for Counter-Strike 2, with a green countdown bar">

**[Download for Windows](https://github.com/masterus808/obs-replay-helper/releases/latest/download/OBS-Replay-Helper.zip)** &nbsp; · &nbsp; [Setup](#setup) &nbsp; · &nbsp; [Customize](#customize) &nbsp; · &nbsp; [Releases](https://github.com/masterus808/obs-replay-helper/releases)

Windows 10 / 11 &nbsp; · &nbsp; 64-bit OBS Studio &nbsp; · &nbsp; No NVIDIA software required

</div>

The five-second banner appears on the active monitor and lets clicks pass through. OBS handles recording. The helper uses its own overlay and works independently of the NVIDIA App.

## Setup

Extract **OBS-Replay-Helper.zip** to a permanent folder. Keep the files together. Open OBS in normal mode and check that your game appears in the preview and the audio meters move.

### Option A · Create a profile with the wizard

Double-click **`Setup.vbs`** to open the settings window without a terminal. The optional `app/Setup.cmd` launcher closes its terminal after launch. Exporting a profile leaves your existing profiles and scenes alone.

![Replay Helper setup with duration, memory, shortcut, folder and preview](docs/setup.png)

**Appearance** is at the bottom of the sidebar. Choose **Dark** (default), **Light**, or **System** (follows the Windows app theme). Setup remembers your choice on this PC.

<details>
<summary>Preview the light theme</summary>

![Replay buffer settings in light mode](docs/light.png)

</details>

1. Name the profile, choose the replay length and memory limit, and click the shortcut to record a key combination. Leave the recording folder blank to use the OBS default.
2. Select **Export profile** and choose a parent folder. This is where the wizard saves the settings for import.
3. In OBS, choose **Profile → Import** and select the new folder. Then select the imported profile under **Profile**.
4. Check **Settings → Output → Recording Path** and **Settings → Hotkeys → Save Replay**. The shortcut targets OBS 33. On older versions, assign it manually. Continue to [Connect the helper](#connect-the-helper).

<details>
<summary>After export: copy the profile and script paths</summary>

![Import instructions and optional Windows startup guide](docs/connect.png)

</details>

### Option B · Keep your current OBS profile

Save any footage you want to keep before stopping the buffer. Stop active outputs if OBS has locked the settings.

1. Open **Settings → Output**. In **Simple** mode, scroll below Recording and enable **Replay Buffer**. In **Advanced** mode, use **Recording → Type → Standard**, then open the **Replay Buffer** tab and enable it.
2. Set **Maximum Replay Time**. Try **60 seconds** for highlights. If **Maximum Memory** is shown, start with **512 MB**. High bitrates can fill that memory sooner. Check the recording path and click **Apply**.

   <img src="https://storage.ghost.io/c/1f/f4/1ff41619-63d0-4562-aeda-c43118aa7da0/content/images/2026/11/obs-replay-estimate-native-v2.webp" width="620" alt="OBS Replay Buffer settings showing maximum replay time and estimated memory for a six-minute example">

3. Open **Settings → Hotkeys** and search for **Save Replay**. Click its input and press a free combination, such as <kbd>Ctrl</kbd> + <kbd>F12</kbd>. Click **Apply → OK**.

   <img src="https://storage.ghost.io/c/1f/f4/1ff41619-63d0-4562-aeda-c43118aa7da0/content/images/2026/11/obs-replay-save-hotkey.webp" width="620" alt="OBS Save Replay shortcut set to Ctrl + F12">

4. Want OBS ready when you sign in? Follow the [optional startup steps](#start-obs-with-windows).

### Connect the helper

1. In **Tools → Scripts**, click **+** and select `replay-notify.lua` in the extracted folder.
2. In **Controls**, click **Start Replay Buffer** before playing. Wait a few seconds, then press your **Save Replay** shortcut.
3. Open **File → Show Recordings** and check the game folder. Play the clip to confirm the picture and sound.

### Start OBS with Windows

Optional for both setup methods. OBS will capture your configured sources in the background each time you sign in.

1. Press <kbd>Win</kbd> + <kbd>R</kbd>, enter `shell:startup`, then press <kbd>Enter</kbd>.
2. **New shortcut:** In `Setup.vbs` open **Startup → Prepare shortcut**. Choose your local `obs64.exe`, verify the path, and confirm. Return to the Startup folder and press <kbd>Ctrl</kbd> + <kbd>V</kbd>. Both flags are already included. Skip to step 4.
3. **Existing shortcut:** Right-click OBS Studio → **Properties → Shortcut**. In **Target**, keep the executable path intact. Add a space after its closing quote and append:

   ```text
   --startreplaybuffer --minimize-to-tray
   ```

4. If editing a shortcut, leave **Start in** unchanged and click **OK**. At the next sign-in, open OBS from the tray. **Stop Replay Buffer** means the buffer is running.

To undo this, remove just the OBS shortcut from `shell:startup`. The wizard also offers **Start OBS with Windows?** after export, with a button to copy the flags.

<details>
<summary>Show the startup guide</summary>

![Optional startup instructions and Copy launch flags button](docs/startup.png)

</details>

## Where clips go

OBS records the clip first. The helper then moves and renames that new file under your OBS recording folder. For example:

```text
Fortnite/
  Fortnite 2026.12.29 - 18.42.07.31.DVR.mp4
Desktop/
  Desktop 2026.12.29 - 19.03.22.84.DVR.mkv
```

The helper keeps the original extension and adds a numeric suffix if the destination already exists. It checks the foreground application when processing the save. Switching windows immediately can affect the result. If it can't identify a game, check `Desktop` inside the recording folder.

**Privacy:** An unfamiliar window's title can become a folder or filename. Check names before sharing clips. Keep local diagnostic logs private.

## Customize

Open **`Setup.vbs`** any time. Choose **Notifications** or **Clip storage**, change your settings, and click **Save changes**. The next replay picks them up without restarting OBS or exporting another profile.

| Notifications | Clip storage |
| :---: | :---: |
| ![Banner size, duration, sound and test controls](docs/notifications.png) | ![Folder and naming options with an example clip](docs/storage.png) |

Use **Test notification** to preview a banner before saving. To edit settings by hand, open [`app/config.lua`](src/app/config.lua) and keep the existing format.

| Option | Default | Effect |
| --- | --- | --- |
| `triggerNotification` | `true` | Show the click-through banner and countdown. |
| `triggerSfx` | `true` | Play the sound when OBS reports a save. |
| `createSubdirectories` | `true` | Sort clips into game folders. |
| `matchNvidiaFilenames` | `true` | Use game names and timestamps. |
| `replayRootPath` | `"OBS"` | Follow the OBS recording path. An absolute folder path also works; use forward slashes in Lua. |
| `wavPath` | Bundled WAV | Choose a different PCM WAV file. |

For sound and notifications only, set both `createSubdirectories` and `matchNvidiaFilenames` to `false` and leave `replayRootPath` as `"OBS"`.

The default banner is **100%** for **5 seconds**. Adjust duration from 1–15 seconds and size from 80–180%. Keep `app/config.lua` private if you enter personal file paths.

## Troubleshooting

| Symptom | Check |
| --- | --- |
| No clip | Confirm the buffer is running and the hotkey works in OBS. |
| Sound only | Look on the monitor with the active window. Try borderless mode if exclusive fullscreen hides the banner. |
| No sorting or banner | Check that the files stayed together and that Windows Script Host with VBScript, Windows PowerShell, and .NET Windows Forms are available. |
| Folder warning | Check the original recording folder, destination permissions, and `%LOCALAPPDATA%\OBS Replay Helper\replay-notify.log`. |

The Lua script launches `replay-toast.vbs`, which runs `replay-worker.ps1` in the background. The worker sorts the clip and loads the C# overlay. No OBS WebSocket connection, NVIDIA software, or network download is required.

To uninstall, remove the Lua script from **Tools → Scripts**. Previously saved clips stay where they are.

## Project

[Contributing](CONTRIBUTING.md) · [Security](SECURITY.md) · [MIT license for the code](LICENSE) · [ShareX sound credit and license](licenses/NOTICE.txt)

An independent community project. OBS Studio and NVIDIA are trademarks of their respective owners.
