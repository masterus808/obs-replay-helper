using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Reflection;
using System.Runtime.InteropServices;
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
    string page;
    string loaded;
    readonly string config;
    readonly string[] pages = { "Profile", "Notify", "Clips", "Boot", "Connect" };
    bool dirty;
    const string Flags = "--startreplaybuffer --minimize-to-tray";
    readonly string themeFile = Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA"),
        "OBS Replay Helper", "appearance.txt");
    readonly string[] themes = { "Dark", "Light", "System" };
    string theme = "Dark";
    bool dark;
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    T Find<T>(string id) where T : FrameworkElement { return (T)View.FindName(id); }

    public ReplaySetup(string directory) {
        home = directory;
        config = Path.Combine(home, "app", "config.lua");
        using (var stream = File.OpenRead(Path.Combine(home, "app", "setup", "Setup.xaml")))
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
        Find<Button>("Sound").Click += delegate { Try(Play); };
        Find<Button>("Test").Click += delegate { Try(Preview); };
        Find<Button>("PickSound").Click += delegate {
            var file = new Microsoft.Win32.OpenFileDialog { Filter = "PCM WAV files|*.wav" };
            if (file.ShowDialog(View) == true) Find<TextBox>("Wave").Text = file.FileName;
        };
        Find<Button>("PickRoot").Click += delegate {
            var path = Pick("Choose a folder for saved clips");
            if (path != null) Find<TextBox>("Root").Text = path;
        };
        Find<Button>("Export").Click += delegate {
            if (page == "Notify" || page == "Clips") { Try(Save); return; }
            if (page == "Boot") { Navigate("Connect"); return; }
            if (page == "Connect") { View.Close(); return; }
            try {
                Validate();
                var path = Pick("Choose a parent folder for the new profile. Import this profile in OBS.");
                if (path != null) Finish(Export(path));
            } catch (Exception e) { Message(e.Message, true); }
        };
        Find<Button>("CopyProfile").Click += delegate { Copy(exported); };
        Find<Button>("CopyLua").Click += delegate { Copy(Path.Combine(home, "replay-notify.lua")); };
        Find<Button>("Startup").Click += delegate { Navigate("Boot"); };
        Find<Button>("CopyFlags").Click += delegate { Copy(Flags); };
        Find<Button>("Prepare").Click += delegate { Try(PrepareShortcut); };
        foreach (var id in pages) {
            string next = id;
            Find<Button>(id + "Tab").Click += delegate { Navigate(next); };
        }
        loaded = File.ReadAllText(config);
        LoadOptions();
        foreach (string id in new[] {"Wave","Root","Duration","Scale"})
            Find<TextBox>(id).TextChanged += delegate { Changed(); };
        foreach (string id in new[] {"Folders","Names","Banner","Chime"})
            Find<CheckBox>(id).Click += delegate { Changed(); };
        View.Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e) {
            if (!dirty) return;
            var answer = MessageBox.Show(View, "Save your notification and clip settings before closing?",
                View.Title, MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (answer == MessageBoxResult.Cancel) e.Cancel = true;
            if (answer == MessageBoxResult.Yes) {
                try { Save(); } catch (Exception ex) { e.Cancel = true; Message(ex.Message, true); }
            }
        };
        foreach (var item in themes) {
            string mode = item;
            Find<Button>(mode + "Mode").Click += delegate {
                theme = mode;
                ApplyTheme();
                Try(delegate {
                    Directory.CreateDirectory(Path.GetDirectoryName(themeFile));
                    File.WriteAllText(themeFile, mode);
                });
            };
        }
        try {
            if (File.Exists(themeFile)) {
                var saved = File.ReadAllText(themeFile).Trim();
                if (Array.IndexOf(themes, saved) >= 0) theme = saved;
            }
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
        View.SourceInitialized += delegate {
            var source = (System.Windows.Interop.HwndSource)PresentationSource.FromVisual(View);
            source.AddHook(WatchTheme);
            SetTitleBar();
        };
        ApplyTheme();
        Navigate("Profile");
    }

    IntPtr WatchTheme(IntPtr hwnd, int message, IntPtr wp, IntPtr lp, ref bool handled) {
        if (message == 0x001A && theme == "System")
            View.Dispatcher.BeginInvoke(new Action(ApplyTheme));
        return IntPtr.Zero;
    }

    static bool WindowsDark() {
        try {
            object light = Microsoft.Win32.Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1);
            return light is int && (int)light == 0;
        } catch (System.Security.SecurityException) { return true; }
        catch (UnauthorizedAccessException) { return true; }
    }

    void SetTitleBar() {
        var hwnd = new System.Windows.Interop.WindowInteropHelper(View).Handle;
        if (hwnd == IntPtr.Zero) return;
        int value = dark ? 1 : 0;
        if (DwmSetWindowAttribute(hwnd, 20, ref value, 4) != 0)
            DwmSetWindowAttribute(hwnd, 19, ref value, 4);
    }

    void Paint(string name, string night, string day) {
        View.Resources[name] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(dark ? night : day));
    }

    void ApplyTheme() {
        dark = theme == "Dark" || (theme == "System" && WindowsDark());
        Paint("Base", "#101113", "#FFFFFF");
        Paint("Sidebar", "#16171A", "#FAFAFB");
        Paint("Panel", "#18191D", "#FFFFFF");
        Paint("Field", "#202126", "#F8F8FA");
        Paint("Line", "#2B2C32", "#E4E4E7");
        Paint("Outline", "#393A42", "#DADAE0");
        Paint("Ink", "#F4F4F5", "#18181B");
        Paint("Muted", "#AFB0BA", "#64646E");
        Paint("Accent", "#AEF388", "#18181B");
        Paint("Selected", "#303137", "#E4E4E8");
        Paint("TrackOff", "#656570", "#C4C4CC");
        Paint("Problem", "#FFA18B", "#AB2020");
        View.Resources["Sample"] = new LinearGradientBrush(
            dark ? Color.FromRgb(37,54,51) : Color.FromRgb(222,230,251),
            dark ? Color.FromRgb(47,44,65) : Color.FromRgb(253,227,215), 18);
        foreach (string mode in themes) {
            Button tab = Find<Button>(mode + "Mode");
            tab.SetResourceReference(Control.BackgroundProperty, theme == mode ? "Selected" : "Field");
            tab.SetResourceReference(Control.ForegroundProperty, theme == mode ? "Ink" : "Muted");
            tab.SetResourceReference(Control.BorderBrushProperty, theme == mode ? "Outline" : "Field");
        }
        SetTitleBar();
    }

    void PrepareShortcut() {
        var picker = new Microsoft.Win32.OpenFileDialog {
            Title = "Choose the OBS Studio executable",
            Filter = "OBS Studio (obs64.exe)|obs64.exe",
            FileName = "obs64.exe"
        };
        if (picker.ShowDialog(View) != true) return;
        string exe = picker.FileName;
        if (!string.Equals(Path.GetFileName(exe), "obs64.exe", StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(exe) || new Uri(exe).IsUnc)
            throw new ArgumentException("Choose a local obs64.exe file.");
        if (MessageBox.Show(View, "Prepare a shortcut to this executable and copy it to the clipboard?\n\n" +
            exe + "\n" + Flags + "\n\nIt will start OBS at sign-in only if you paste it into Startup.",
            "Prepare OBS shortcut", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No)
            != MessageBoxResult.Yes) return;
        // Only stage a regular shortcut. The user controls placement through Explorer.
        string staging = Path.Combine(Path.GetTempPath(), "ReplayHelper-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        string file = Path.Combine(staging, "OBS Studio.lnk");
        object shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
        object link = null;
        try {
            link = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { file });
            Type type = link.GetType();
            type.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { exe });
            type.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { Path.GetDirectoryName(exe) });
            type.InvokeMember("Arguments", BindingFlags.SetProperty, null, link, new object[] { Flags });
            type.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
        } finally {
            if (link != null) Marshal.FinalReleaseComObject(link);
            Marshal.FinalReleaseComObject(shell);
        }
        Clipboard.SetFileDropList(new System.Collections.Specialized.StringCollection { file });
        Message("Shortcut copied. Paste it into shell:startup with Ctrl + V.", false);
    }

    void Try(Action action) {
        try { action(); } catch (Exception e) { Message(e.Message, true); }
    }

    void Navigate(string next) {
        page = next;
        foreach (string id in pages) {
            Find<StackPanel>(id + "Page").Visibility = page == id ? Visibility.Visible : Visibility.Collapsed;
            Find<Button>(id + "Tab").SetResourceReference(Control.BackgroundProperty, page == id ? "Selected" : "Sidebar");
        }
        Find<Button>("CopyProfile").IsEnabled = exported != null;
        Find<Button>("Export").Content = page == "Profile" ? "Export profile..." :
            page == "Connect" ? "Done" : page == "Boot" ? "Connect to OBS" : "Save changes";
        if (page == "Profile") Refresh();
        else if (page == "Boot") Message("Startup is optional. Your current settings stay unchanged.", false);
        else if (page == "Connect") Message(exported == null ? "Use OBS in normal mode." : "Profile exported. Import it in OBS.", false);
        else Describe();
    }

    void Changed() {
        dirty = true;
        Describe();
    }

    void Describe() {
        Find<TextBlock>("Example").Text = (On("Folders") ? "Fortnite / " : "") +
            (On("Names") ? "Fortnite 2026.01.05 - 20.14.32.00.DVR.mp4" : "Replay 2026-01-05 20-14-32.mp4");
        Message(dirty ? "Unsaved changes to notifications or clip storage." : "Saved settings apply on the next replay.", false);
    }

    string Read(string key) {
        var m = Regex.Match(loaded, @"(?m)^[ \t]*" + key + @"[ \t]*=[ \t]*(.*?),[ \t]*\r?$");
        if (!m.Success) throw new InvalidDataException("Missing config.lua setting: " + key);
        string value = m.Groups[1].Value;
        return value.StartsWith("[[") && value.EndsWith("]]") ? value.Substring(2,value.Length-4) : value;
    }

    void LoadOptions() {
        Find<CheckBox>("Banner").IsChecked = Read("triggerNotification") == "true";
        Find<CheckBox>("Chime").IsChecked = Read("triggerSfx") == "true";
        Find<CheckBox>("Folders").IsChecked = Read("createSubdirectories") == "true";
        Find<CheckBox>("Names").IsChecked = Read("matchNvidiaFilenames") == "true";
        Find<TextBox>("Root").Text = Read("replayRootPath");
        Find<TextBox>("Wave").Text = Read("wavPath");
        Find<TextBox>("Duration").Text = (int.Parse(Read("durationMs")) / 1000).ToString();
        Find<TextBox>("Scale").Text = Read("sizePercent");
    }

    bool On(string id) { return Find<CheckBox>(id).IsChecked == true; }
    string Flag(string id) { return On(id) ? "true" : "false"; }
    int Duration() { return Number(Find<TextBox>("Duration"),1,15,"seconds for the banner") * 1000; }
    int Scale() { return Number(Find<TextBox>("Scale"),80,180,"percent for the banner size"); }

    string OptionPath(string id) {
        string path = Find<TextBox>(id).Text.Trim();
        bool wave = id == "Wave";
        string fallback = wave ? "TaskCompletedSound.wav" : "OBS";
        if (path.Length == 0 || path == fallback) return fallback;
        if (!Path.IsPathRooted(path) || path.Contains("]]") || path.IndexOfAny(new[] {'\r','\n','"'}) >= 0 ||
            (wave ? !File.Exists(path) || !path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) : !Directory.Exists(path)))
            throw new ArgumentException(wave ? "Choose an existing WAV file in Notifications." : "Choose an existing folder in Clip storage.");
        return Path.GetFullPath(path).Replace('\\','/');
    }

    void Play() {
        string wave = OptionPath("Wave");
        if (wave == "TaskCompletedSound.wav") wave = Path.Combine(home, "app", "assets", wave);
        new System.Media.SoundPlayer(wave).Play();
    }

    void Preview() {
        int duration = Duration(), scale = Scale();
        if (On("Chime")) Play();
        if (!On("Banner")) { Message("The banner is turned off.", false); return; }
        var thread = new System.Threading.Thread(delegate() {
            try { ReplayOverlay.Preview(duration, scale); }
            catch (Exception) { View.Dispatcher.Invoke(new Action(delegate { Message("Could not display the test banner.", true); })); }
        });
        thread.SetApartmentState(System.Threading.ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
    }

    public void Save() {
        string text = "return {\r\n" +
            "    triggerNotification = " + Flag("Banner") + ",\r\n" +
            "    triggerSfx = " + Flag("Chime") + ",\r\n" +
            "    createSubdirectories = " + Flag("Folders") + ",\r\n" +
            "    matchNvidiaFilenames = " + Flag("Names") + ",\r\n" +
            "    replayRootPath = [[" + OptionPath("Root") + "]],\r\n" +
            "    wavPath = [[" + OptionPath("Wave") + "]],\r\n" +
            "    durationMs = " + Duration() + ",\r\n" +
            "    sizePercent = " + Scale() + ",\r\n}\r\n";
        if (File.ReadAllText(config) != loaded) throw new IOException("Settings changed on disk. Reopen setup to load them.");
        string tmp = config + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(tmp, text, new UTF8Encoding(false));
        File.Replace(tmp, config, null);
        loaded = text;
        dirty = false;
        Describe();
    }

    void Copy(string value) {
        try { Clipboard.SetText(value); Message("Copied to the clipboard.", false); }
        catch (Exception) { Message("Clipboard busy. Try again.", true); }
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
        hint.SetResourceReference(TextBlock.ForegroundProperty, error ? "Problem" : "Muted");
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
            Find<TextBlock>("Preview").Text = "Up to " + span.ToString(@"hh\:mm\:ss") + " per clip. High bitrates can fill memory sooner.";
            Message("Export a new folder, then import it in OBS.", false);
        } catch (ArgumentException e) {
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
        Find<TextBlock>("Instructions").Text = "In Profile > Import, select the exported folder. Then select " + name.Text.Trim() + " under Profile.";
        Find<TextBlock>("Verify").Text = "Check your sources and audio. Click Start Replay Buffer and press " + caption + " after a few seconds.";
        Navigate("Connect");
    }

    public static void Launch(string directory) {
        new ReplaySetup(directory).View.ShowDialog();
    }
}
