using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using Forms = System.Windows.Forms;

public sealed class ReplaySetup
{
    public readonly Window View;
    readonly string home;
    readonly TextBox name, seconds, memory, folder;
    readonly Button shortcut;
    readonly TextBlock hint;
    string binding = "\"control\":true,\"key\":\"OBS_KEY_F12\"";
    string caption = "Ctrl + F12";
    bool listening;
    string exported;

    T Find<T>(string id) where T : FrameworkElement { return (T)View.FindName(id); }

    public ReplaySetup(string directory) {
        home = directory;
        using (var stream = File.OpenRead(Path.Combine(home, "Setup.xaml")))
            View = (Window)XamlReader.Load(stream);
        View.MaxWidth = SystemParameters.WorkArea.Width;
        View.MaxHeight = SystemParameters.WorkArea.Height;
        name = Find<TextBox>("Profile");
        seconds = Find<TextBox>("Seconds");
        memory = Find<TextBox>("Memory");
        folder = Find<TextBox>("Folder");
        shortcut = Find<Button>("Shortcut");
        hint = Find<TextBlock>("Hint");
        foreach (var field in new[] { name, seconds, memory, folder })
            field.TextChanged += delegate { Refresh(); };
        shortcut.Click += delegate {
            listening = true;
            shortcut.Content = "Press a shortcut now...";
            Message("Use a letter, digit or F1-F24. Esc cancels.", false);
        };
        shortcut.LostKeyboardFocus += delegate { CancelCapture(); };
        shortcut.PreviewKeyDown += CaptureKey;
        Find<Button>("Browse").Click += delegate {
            var path = Pick("Choose an existing folder for OBS recordings");
            if (path != null) folder.Text = path;
        };
        Find<Button>("Sound").Click += delegate {
            try { new System.Media.SoundPlayer(Path.Combine(home, "TaskCompletedSound.wav")).Play(); }
            catch (Exception e) { Message(e.Message, true); }
        };
        Find<Button>("Export").Click += delegate {
            if (exported != null) { View.Close(); return; }
            try {
                Validate();
                var path = Pick("Choose a parent folder for the new profile. Import this profile in OBS.");
                if (path != null) Finish(Export(path));
            } catch (Exception e) { Message(e.Message, true); }
        };
        Find<Button>("CopyProfile").Click += delegate { Copy(exported); };
        Find<Button>("CopyLua").Click += delegate { Copy(Path.Combine(home, "replay-notify.lua")); };
        Find<Button>("Startup").Click += delegate { ShowStartup(true); };
        Find<Button>("Return").Click += delegate { ShowStartup(false); };
        Find<Button>("CopyFlags").Click += delegate { Copy("--startreplaybuffer --minimize-to-tray"); };
        Refresh();
    }

    void ShowStartup(bool show) {
        Find<StackPanel>("Finish").Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        Find<StackPanel>("StartupGuide").Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        Message(show ? "Optional. You decide whether to create the shortcut." : "Export complete. Follow the steps on the right.", false);
        Find<TextBlock>("Detail").Text = show ? "The wizard leaves Windows startup settings unchanged." :
            "After starting the buffer, press " + caption + " to save a clip.";
    }

    void Copy(string value) {
        try { Clipboard.SetText(value); Find<TextBlock>("Detail").Text = "Copied to the clipboard."; }
        catch (Exception) { Find<TextBlock>("Detail").Text = "Clipboard busy. Try again."; }
    }

    string Pick(string title) {
        using (var picker = new Forms.FolderBrowserDialog { Description = title }) {
            var owner = new Forms.NativeWindow();
            owner.AssignHandle(new System.Windows.Interop.WindowInteropHelper(View).Handle);
            try { return picker.ShowDialog(owner) == Forms.DialogResult.OK ? picker.SelectedPath : null; }
            finally { owner.ReleaseHandle(); }
        }
    }

    void Message(string text, bool error) {
        hint.Text = text;
        hint.Foreground = error ? Brushes.LightSalmon : Brushes.LightSteelBlue;
    }

    void CancelCapture() {
        if (!listening) return;
        listening = false;
        shortcut.Content = caption;
        Refresh();
    }

    void CaptureKey(object sender, KeyEventArgs e) {
        if (!listening || e.Key == Key.Tab) return;
        e.Handled = true;
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Escape) { CancelCapture(); return; }
        if (key >= Key.LeftShift && key <= Key.RightAlt) return;
        var mods = Keyboard.Modifiers;
        string value;
        if ((key >= Key.A && key <= Key.Z) || (key >= Key.F1 && key <= Key.F24)) value = key.ToString();
        else if (key >= Key.D0 && key <= Key.D9) value = key.ToString().Substring(1);
        else { Message("Choose a letter, digit or F1-F24. Esc cancels.", true); return; }
        if ((mods & ModifierKeys.Windows) != 0 || (key == Key.F4 && mods.HasFlag(ModifierKeys.Alt))) {
            Message("Choose a shortcut Windows does not reserve.", true);
            return;
        }
        var json = new StringBuilder();
        var label = new StringBuilder();
        if (mods.HasFlag(ModifierKeys.Control)) { json.Append("\"control\":true,"); label.Append("Ctrl + "); }
        if (mods.HasFlag(ModifierKeys.Shift)) { json.Append("\"shift\":true,"); label.Append("Shift + "); }
        if (mods.HasFlag(ModifierKeys.Alt)) { json.Append("\"alt\":true,"); label.Append("Alt + "); }
        binding = json.Append("\"key\":\"OBS_KEY_").Append(value).Append("\"").ToString();
        caption = label.Append(value).ToString();
        CancelCapture();
    }

    static int Number(TextBox field, int min, int max, string unit) {
        int n;
        if (!int.TryParse(field.Text, out n) || n < min || n > max)
            throw new ArgumentException("Enter " + min + " to " + max + " " + unit + ".");
        return n;
    }

    void Validate() {
        var title = name.Text.Trim();
        if (title.Length == 0 || title.EndsWith(".") || title.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            Regex.IsMatch(title, @"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)", RegexOptions.IgnoreCase))
            throw new ArgumentException("Choose a valid Windows folder name for the profile.");
        Number(seconds, 5, 21600, "seconds");
        Number(memory, 32, 32768, "MB");
        var path = folder.Text.Trim();
        if (path.Length > 0 && (!Path.IsPathRooted(path) || !Directory.Exists(path) ||
            path.IndexOfAny(new[] {'\r','\n'}) >= 0))
            throw new ArgumentException("Select an existing recording folder or leave it blank.");
    }

    void Refresh() {
        Find<TextBlock>("Placeholder").Visibility = folder.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        try {
            Validate();
            var span = TimeSpan.FromSeconds(int.Parse(seconds.Text));
            Find<TextBlock>("Time").Text = span.ToString(@"hh\:mm\:ss");
            Find<TextBlock>("Preview").Text = caption + " saves up to " + span.TotalSeconds + " seconds.\n" +
                "Memory limit: " + memory.Text + " MB. Clip length varies.";
            Message("Click the shortcut to record a new key combination.", false);
        } catch (ArgumentException e) {
            Find<TextBlock>("Time").Text = "--:--:--";
            Find<TextBlock>("Preview").Text = "Check your profile settings.";
            Message(e.Message, true);
        }
    }

    public string Export(string parent) {
        Validate();
        string title = name.Text.Trim();
        string target = Path.Combine(parent, title);
        if (Directory.Exists(target) || File.Exists(target))
            throw new IOException("Folder already exists. Choose another profile name.");
        var ini = new StringBuilder();
        ini.AppendLine("[General]").AppendLine("Name=" + title);
        ini.AppendLine("[Output]").AppendLine("Mode=Simple");
        ini.AppendLine("[SimpleOutput]").AppendLine("RecQuality=Small").AppendLine("RecRB=true");
        ini.AppendLine("RecRBTime=" + int.Parse(seconds.Text)).AppendLine("RecRBSize=" + int.Parse(memory.Text));
        if (folder.Text.Trim().Length > 0)
            ini.AppendLine("FilePath=" + Path.GetFullPath(folder.Text.Trim()).Replace('\\', '/'));
        ini.AppendLine("[Hotkeys]").AppendLine("OBSBasic.SaveReplayBuffer={\"bindings\":[{" + binding + "}]}");
        Directory.CreateDirectory(target);
        using (var file = new FileStream(Path.Combine(target, "basic.ini"), FileMode.CreateNew))
        using (var writer = new StreamWriter(file, new UTF8Encoding(false))) writer.Write(ini.ToString());
        return target;
    }

    void Finish(string path) {
        exported = path;
        Find<StackPanel>("Fields").IsEnabled = false;
        Find<StackPanel>("Fields").Opacity = .65;
        Find<StackPanel>("Summary").Visibility = Visibility.Collapsed;
        Find<StackPanel>("Finish").Visibility = Visibility.Visible;
        Find<TextBlock>("Instructions").Text = "1. In Profile > Import, select the exported folder. Then select the new profile under Profile.";
        Find<TextBlock>("Status").Text = "Ready to import into OBS";
        Find<TextBlock>("Detail").Text = "After starting the buffer, press " + caption + " to save a clip.";
        Find<Button>("Export").Content = "Done";
        Message("Export complete. Follow the steps on the right.", false);
    }

    public static void Launch(string directory) {
        new ReplaySetup(directory).View.ShowDialog();
    }
}
