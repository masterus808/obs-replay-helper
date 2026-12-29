using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

public sealed class ReplaySetup : Form
{
    static readonly Color Ink = Color.FromArgb(17, 20, 25);
    static readonly Color Tile = Color.FromArgb(35, 40, 48);
    static readonly Color Lime = Color.FromArgb(163, 235, 113);
    static readonly Color Muted = Color.FromArgb(177, 188, 202);
    readonly string home;
    readonly Panel canvas = new Panel();
    readonly int[] times = { 30, 60, 120, 300 };
    readonly string[] keys = { "Ctrl + F12", "Alt + F10", "Ctrl + Shift + F9" };
    int step, duration = 1, hotkey;
    string exported;

    public ReplaySetup(string directory) {
        home = directory;
        Text = "OBS Replay Helper";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(740, 466);
        canvas.Dock = DockStyle.Fill;
        canvas.BackColor = Ink;
        Controls.Add(canvas);
        Page(0);
    }

    void LabelAt(string text, int x, int y, int width, int height, int size, Color color, bool bold = false) {
        var label = new Label {
            Text = text, ForeColor = color, UseMnemonic = false,
            Bounds = new Rectangle(x,y,width,height),
            Font = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", size, GraphicsUnit.Pixel)
        };
        canvas.Controls.Add(label);
    }

    Button ActionAt(string title, int x, int y, int width, int height, bool active, Action click) {
        var button = new Button {
            Text = title, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
            Bounds = new Rectangle(x,y,width,height), BackColor = active ? Lime : Tile,
            ForeColor = active ? Ink : Color.White, Font = new Font("Segoe UI Semibold", 15, GraphicsUnit.Pixel)
        };
        button.FlatAppearance.BorderSize = 0;
        button.Click += delegate {
            try { click(); }
            catch (Exception e) { MessageBox.Show(this, e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        };
        canvas.Controls.Add(button);
        return button;
    }

    void Page(int index) {
        step = index;
        canvas.SuspendLayout();
        while (canvas.Controls.Count != 0) canvas.Controls[0].Dispose();
        LabelAt("OBS  /  REPLAY HELPER", 34, 24, 290, 24, 14, Lime, true);
        string[] labels = { "01   Duration", "02   Shortcut", "03   Export", "04   Connect" };
        for (int i = 0; i < labels.Length; i++) {
            int x = 36 + i * 169;
            LabelAt(labels[i], x, 66, 160, 25, 14, i == step ? Lime : Muted, true);
            canvas.Controls.Add(new Panel { Bounds = new Rectangle(x,96,161,3), BackColor = i <= step ? Lime : Tile });
        }
        string[] titles = { "How far back should a clip go?", "Choose your save shortcut",
                            "Review your replay profile", "Finish in OBS Studio" };
        LabelAt(titles[step], 32, 122, 670, 45, 28, Color.White, true);
        if (step < 2) {
            bool time = step == 0;
            LabelAt(time ? "OBS keeps recent footage in memory. Start with one minute for short highlights."
                         : "Press this combination after a highlight. Choose keys your game leaves free.",
                    34, 176, 670, 46, 16, Muted);
            string[] options = time ? new[] { "30 seconds", "1 minute", "2 minutes", "5 minutes" } : keys;
            for (int i = 0; i < options.Length; i++) {
                int choice = i, width = 676 / options.Length;
                var button = ActionAt(options[i], 36 + i * width, 233, width - 8, 63,
                    i == (time ? duration : hotkey), delegate {
                        if (time) duration = choice; else hotkey = choice;
                        Page(index);
                    });
                if (i == (time ? duration : hotkey)) button.Select();
            }
            LabelAt(time ? "Memory limit: " + MemoryMb + " MB. High bitrates can shorten the saved clip."
                         : "Check other overlays for conflicts. You can change this later in Settings > Hotkeys.",
                    34, 320, 675, 52, 15, Muted);
        } else if (step == 2) {
            LabelAt(times[duration] + " seconds     /     " + MemoryMb + " MB     /     " + keys[hotkey],
                    34, 184, 665, 34, 20, Lime, true);
            LabelAt("Choose a destination for a new profile folder. OBS will use its default recording location. Check it after importing.",
                    34, 240, 654, 62, 16, Color.White);
            LabelAt("Current profiles, scenes and recordings stay untouched.", 34, 321, 660, 45, 15, Muted);
        } else {
            LabelAt("1    Profile > Import: select the exported folder, then select that profile.", 34, 174, 680, 32, 15, Color.White);
            LabelAt("2    Tools > Scripts: click + and select replay-notify.lua.", 34, 210, 680, 32, 15, Color.White);
            LabelAt("3    Check the preview and audio. Start Replay Buffer, then press " + keys[hotkey] + ".",
                    34, 246, 680, 50, 15, Color.White);
            ActionAt("Copy profile path", 36, 308, 189, 43, false, delegate { Clipboard.SetText(exported); });
            ActionAt("Copy script path", 235, 308, 185, 43, false, delegate {
                Clipboard.SetText(Path.Combine(home, "replay-notify.lua"));
            });
            ActionAt("Test sound", 430, 308, 140, 43, false, delegate {
                using (var player = new System.Media.SoundPlayer(Path.Combine(home, "TaskCompletedSound.wav"))) player.PlaySync();
            });
        }
        if (index < 3)
            ActionAt(index == 0 ? "Cancel" : "Back", 36, 392, 110, 44, false,
                     delegate { if (index == 0) Close(); else Page(index - 1); });
        AcceptButton = ActionAt(index == 2 ? "Export profile..." : index == 3 ? "Done" : "Continue",
                523, 392, 181, 44, true, delegate {
            if (index == 3) { Close(); return; }
            if (index == 2) {
                using (var picker = new FolderBrowserDialog { Description = "Choose a parent folder for a new OBS profile" }) {
                    if (picker.ShowDialog(this) != DialogResult.OK) return;
                    exported = Export(picker.SelectedPath);
                }
            }
            Page(index + 1);
        });
        canvas.ResumeLayout(true);
    }

    int MemoryMb { get { return new[] { 256, 512, 1024, 2048 }[duration]; } }

    public string Export(string parent) {
        string name = "Replay " + times[duration] + "s";
        string folder = Path.Combine(parent, name);
        if (Directory.Exists(folder) || File.Exists(folder))
            throw new IOException("That profile folder already exists. Choose another destination.");
        string[] bindings = {
            "\"control\":true,\"key\":\"OBS_KEY_F12\"",
            "\"alt\":true,\"key\":\"OBS_KEY_F10\"",
            "\"control\":true,\"shift\":true,\"key\":\"OBS_KEY_F9\""
        };
        string settings = "[General]\r\nName=" + name + "\r\n\r\n[Output]\r\nMode=Simple\r\n" +
            "\r\n[SimpleOutput]\r\nRecQuality=Small\r\nRecRB=true\r\nRecRBTime=" + times[duration] +
            "\r\nRecRBSize=" + MemoryMb + "\r\n\r\n[Hotkeys]\r\nOBSBasic.SaveReplayBuffer={\"bindings\":[{" +
            bindings[hotkey] + "}]}\r\n";
        Directory.CreateDirectory(folder);
        using (var file = new FileStream(Path.Combine(folder, "basic.ini"), FileMode.CreateNew))
        using (var writer = new StreamWriter(file, new UTF8Encoding(false))) writer.Write(settings);
        return folder;
    }

    public static void Launch(string directory) {
        Application.EnableVisualStyles();
        using (var wizard = new ReplaySetup(directory)) Application.Run(wizard);
    }
}
