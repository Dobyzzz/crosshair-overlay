// Installer / uninstaller for Crosshair Overlay.
//   CrosshairOverlay-Setup.exe             -> install or update (per-user, no admin needed)
//   uninstall.exe /uninstall               -> remove (this is the same program, copied into the install folder)
// The app itself is embedded in this exe as the resource "payload.exe".
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CrosshairOverlay
{
    static class SetupProgram
    {
        [STAThread]
        static void Main(string[] args)
        {
            try { Native.SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            float scale = 1f;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
            // use the same theme the user picked in the app (white + orange if nothing saved yet)
            try
            {
                string cur = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CrosshairOverlay", "current.txt");
                if (File.Exists(cur)) T.Light = Settings.Parse(File.ReadAllText(cur, System.Text.Encoding.UTF8)).LightTheme;
            }
            catch { }
            T.Init(scale);
            bool uninstall = Array.IndexOf(args, "/uninstall") >= 0;
            // "/auto" = started by the app's Update button: install straight away and reopen the app
            bool auto = Array.IndexOf(args, "/auto") >= 0;
            Application.Run(new SetupForm(uninstall, auto));
        }
    }

    class BigLogo : DControl
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            Logo.Draw(g, new RectangleF(0, 0, Height, Height), true);
        }
    }

    class ProgressLine : DControl
    {
        public float Value;
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prep(e);
            var r = new RectangleF(0, Height / 2f - T.D(3), Width - 1, T.D(6));
            T.Fill(g, r, T.D(3), T.Border);
            if (Value > 0) T.Fill(g, new RectangleF(r.X, r.Y, Math.Max(r.Height, r.Width * Math.Min(1f, Value)), r.Height), T.D(3), T.Accent);
        }
    }

    class SetupForm : Form
    {
        static int D(int v) { return T.D(v); }

        readonly bool uninstallMode;
        string installDir;
        PageHeader header;
        TextField pathField;
        ButtonX browse, primary, secondary;
        ToggleRow optDesktop, optStartup, optLaunch, optRemoveData;
        TextLabel status;
        ProgressLine progress;
        Control[] optionControls;
        bool done;

        static string DefaultDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", AppInfo.Name); }
        }

        static string InstalledDir()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(AppInfo.UninstallKey))
            {
                string p = k != null ? k.GetValue("InstallLocation") as string : null;
                return string.IsNullOrEmpty(p) ? null : p;
            }
        }

        static string StartMenuLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppInfo.Name + ".lnk"); } }
        static string DesktopLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppInfo.Name + ".lnk"); } }

        readonly bool autoMode;

        public SetupForm(bool uninstall, bool auto)
        {
            uninstallMode = uninstall;
            autoMode = auto && !uninstall;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = T.Main;
            Font = T.Body;
            ClientSize = new Size(D(560), D(uninstall ? 300 : 470));
            Text = uninstall ? "Uninstall " + AppInfo.Name : "Install " + AppInfo.Name;
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
                    if (s != null) Icon = new Icon(s, SystemInformation.IconSize);
            }
            catch { }

            Controls.Add(new BigLogo { Bounds = new Rectangle(D(28), D(28), D(64), D(64)) });
            string existing = InstalledDir();
            installDir = uninstall ? (existing ?? Path.GetDirectoryName(Application.ExecutablePath)) : (existing ?? DefaultDir);
            string sub = uninstall ? "Version " + AppInfo.Version
                : existing != null ? "Already installed. This will update it to version " + AppInfo.Version
                : "Version " + AppInfo.Version + "  ·  Crosshair overlay for Valorant";
            header = new PageHeader(uninstall ? "Uninstall " + AppInfo.Name : AppInfo.Name, sub) { Bounds = new Rectangle(D(108), D(30), D(430), D(62)) };
            Controls.Add(header);

            int x = D(28), w = D(504), y = D(116);
            if (!uninstall)
            {
                var sec1 = new SectionLabel("INSTALL LOCATION") { Bounds = new Rectangle(x, y, w, D(22)) };
                y += D(30);
                pathField = new TextField("") { Bounds = new Rectangle(x, y, w - D(112), D(38)) };
                pathField.Box.Text = installDir;
                browse = new ButtonX("Browse...", null, false) { Bounds = new Rectangle(x + w - D(100), y, D(100), D(38)) };
                browse.Click += delegate { Browse(); };
                y += D(54);
                var sec2 = new SectionLabel("OPTIONS") { Bounds = new Rectangle(x, y, w, D(22)) };
                y += D(28);
                // on an update keep the desktop shortcut choice made last time
                bool desktop = existing == null || File.Exists(DesktopLink);
                optDesktop = new ToggleRow("Create a desktop shortcut") { Checked = desktop, Bounds = new Rectangle(x, y, w, D(38)) };
                y += D(40);
                optStartup = new ToggleRow("Start with Windows (in the tray)") { Checked = SafeStartupEnabled(), Bounds = new Rectangle(x, y, w, D(38)) };
                y += D(40);
                optLaunch = new ToggleRow("Open the app when setup finishes") { Checked = true, Bounds = new Rectangle(x, y, w, D(38)) };
                optionControls = new Control[] { sec1, pathField, browse, sec2, optDesktop, optStartup, optLaunch };
            }
            else
            {
                optRemoveData = new ToggleRow("Also delete my settings, saved and liked crosshairs") { Checked = false, Bounds = new Rectangle(x, y, w, D(38)) };
                optionControls = new Control[] { optRemoveData };
            }
            Controls.AddRange(optionControls);

            int by = ClientSize.Height - D(64);
            status = new TextLabel { Bounds = new Rectangle(x, by - D(46), w, D(20)), Visible = false };
            progress = new ProgressLine { Bounds = new Rectangle(x, by - D(22), w, D(12)), Visible = false };
            secondary = new ButtonX("Cancel", null, false) { Bounds = new Rectangle(x + w - D(268), by, D(124), D(40)) };
            primary = new ButtonX(uninstall ? "Uninstall" : (existing != null ? "Update" : "Install"), null, true) { Bounds = new Rectangle(x + w - D(136), by, D(136), D(40)) };
            secondary.Click += delegate { Close(); };
            primary.Click += delegate { if (done) Finish(); else if (uninstallMode) RunUninstall(); else RunInstall(); };
            Controls.AddRange(new Control[] { status, progress, secondary, primary });
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (autoMode) BeginInvoke(new Action(RunInstall));
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            T.StyleTitleBar(Handle);
        }

        static bool SafeStartupEnabled() { try { return AppInfo.StartupEnabled(); } catch { return false; } }

        void Browse()
        {
            using (var d = new FolderBrowserDialog { Description = "Choose where to install", SelectedPath = Path.GetDirectoryName(pathField.Box.Text.TrimEnd('\\')) })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                string p = d.SelectedPath;
                if (!p.TrimEnd('\\').EndsWith(AppInfo.Name, StringComparison.OrdinalIgnoreCase)) p = Path.Combine(p, AppInfo.Name);
                pathField.Box.Text = p;
            }
        }

        void Step(string text, float value)
        {
            status.Text = text;
            status.Visible = progress.Visible = true;
            progress.Value = value;
            status.Refresh();
            progress.Refresh();
            Application.DoEvents();
            Thread.Sleep(120);
        }

        static void CloseRunningApp()
        {
            foreach (Process p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(AppInfo.ExeName)))
            {
                try { p.Kill(); p.WaitForExit(5000); } catch { }
                finally { p.Dispose(); }
            }
        }

        static void MakeShortcut(string link, string target, string workDir)
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(t);
            try
            {
                object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { link });
                Type lt = lnk.GetType();
                lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { target });
                lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { workDir });
                lt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { target + ",0" });
                lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { "Crosshair overlay for Valorant" });
                lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
            }
            finally { System.Runtime.InteropServices.Marshal.ReleaseComObject(shell); }
        }

        [System.Runtime.InteropServices.DllImport("shell32.dll")]
        static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);

        // ask Windows to drop cached icons, so an updated logo shows on shortcuts and the taskbar
        static void RefreshIcons()
        {
            try { SHChangeNotify(0x08000000 /* SHCNE_ASSOCCHANGED */, 0, IntPtr.Zero, IntPtr.Zero); } catch { }
            try
            {
                string ie4 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "ie4uinit.exe");
                if (File.Exists(ie4)) Process.Start(new ProcessStartInfo(ie4, "-show") { CreateNoWindow = true, UseShellExecute = false });
            }
            catch { }
        }

        void SetBusy(bool busy)
        {
            primary.Enabled = secondary.Enabled = !busy;
            foreach (Control c in optionControls) c.Enabled = !busy;
        }

        void RunInstall()
        {
            string dir = pathField.Box.Text.Trim().TrimEnd('\\');
            if (dir.Length == 0) return;
            installDir = dir;
            string exe = Path.Combine(dir, AppInfo.ExeName);
            SetBusy(true);
            try
            {
                Step("Closing the running app...", 0.1f);
                CloseRunningApp();

                Step("Copying files...", 0.3f);
                Directory.CreateDirectory(dir);
                using (Stream src = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.exe"))
                using (var dst = new FileStream(exe, FileMode.Create, FileAccess.Write))
                    src.CopyTo(dst);
                string self = Application.ExecutablePath;
                string uninst = Path.Combine(dir, "uninstall.exe");
                if (!string.Equals(Path.GetFullPath(self), Path.GetFullPath(uninst), StringComparison.OrdinalIgnoreCase))
                    File.Copy(self, uninst, true);

                Step("Creating shortcuts...", 0.55f);
                MakeShortcut(StartMenuLink, exe, dir);
                if (optDesktop.Checked) MakeShortcut(DesktopLink, exe, dir);
                else if (File.Exists(DesktopLink)) File.Delete(DesktopLink);

                Step("Registering with Windows...", 0.75f);
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(AppInfo.UninstallKey))
                {
                    k.SetValue("DisplayName", AppInfo.Name);
                    k.SetValue("DisplayVersion", AppInfo.Version);
                    k.SetValue("Publisher", AppInfo.Name);
                    k.SetValue("DisplayIcon", exe + ",0");
                    k.SetValue("InstallLocation", dir);
                    k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                    k.SetValue("UninstallString", "\"" + uninst + "\" /uninstall");
                    k.SetValue("EstimatedSize", (int)Math.Max(1, (new FileInfo(exe).Length + new FileInfo(uninst).Length) / 1024), RegistryValueKind.DWord);
                    k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                }
                AppInfo.SetStartup(optStartup.Checked, exe);
                RefreshIcons();

                Step("Done", 1f);
                done = true;
                header.Text = "All set!";
                header.Sub = "Open it from the Start menu" + (optDesktop.Checked ? " or the desktop shortcut." : ".");
                header.Invalidate();
                foreach (Control c in optionControls) if (c != optLaunch) c.Visible = false;
                optLaunch.Top = D(130);
                optLaunch.Enabled = true;
                primary.Text = "Finish";
                primary.Enabled = true;
                secondary.Visible = false;
                if (autoMode)
                {
                    // update done: reopen the app and close by itself
                    header.Text = "Updated to version " + AppInfo.Version;
                    header.Sub = "Reopening the app...";
                    var t = new System.Windows.Forms.Timer { Interval = 900 };
                    t.Tick += delegate { t.Stop(); t.Dispose(); Finish(); };
                    t.Start();
                }
            }
            catch (UnauthorizedAccessException)
            {
                Fail("No permission to write here. Choose another folder or use the default.");
            }
            catch (Exception ex)
            {
                Fail("Setup failed: " + ex.Message);
            }
        }

        void Fail(string msg)
        {
            status.Text = msg;
            status.ForeColor = T.Danger;
            status.Visible = true;
            progress.Visible = false;
            status.Invalidate();
            SetBusy(false);
        }

        void Finish()
        {
            if (!uninstallMode && optLaunch != null && optLaunch.Checked)
            {
                string exe = Path.Combine(installDir, AppInfo.ExeName);
                try { Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = installDir, UseShellExecute = true }); } catch { }
            }
            Close();
        }

        bool removeFolderOnExit;

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            if (!removeFolderOnExit) return;
            // retry for up to ~30 s until this exe has exited and the folder can be deleted
            string q = "\"" + installDir + "\"";
            string cmd = "/c for /l %i in (1,1,30) do (ping -n 2 127.0.0.1 >nul & rmdir /s /q " + q + " 2>nul & if not exist " + q + " exit)";
            try
            {
                Process.Start(new ProcessStartInfo("cmd.exe", cmd)
                { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
            }
            catch { }
        }

        void RunUninstall()
        {
            SetBusy(true);
            try
            {
                Step("Closing the app...", 0.15f);
                CloseRunningApp();

                Step("Removing shortcuts and Windows entries...", 0.45f);
                if (File.Exists(StartMenuLink)) File.Delete(StartMenuLink);
                if (File.Exists(DesktopLink)) File.Delete(DesktopLink);
                try { AppInfo.SetStartup(false, ""); } catch { }
                Registry.CurrentUser.DeleteSubKeyTree(AppInfo.UninstallKey, false);

                if (optRemoveData.Checked)
                {
                    Step("Deleting settings...", 0.65f);
                    string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CrosshairOverlay");
                    if (Directory.Exists(data)) Directory.Delete(data, true);
                }

                Step("Removing files...", 0.85f);
                string app = Path.Combine(installDir, AppInfo.ExeName);
                if (File.Exists(app)) File.Delete(app);
                // this uninstaller is running from the install folder: the folder is removed after
                // this window closes (see OnFormClosed)
                string self = Application.ExecutablePath;
                if (string.Equals(Path.GetDirectoryName(Path.GetFullPath(self)), Path.GetFullPath(installDir), StringComparison.OrdinalIgnoreCase))
                    removeFolderOnExit = true;
                else if (Directory.Exists(installDir) && Directory.GetFileSystemEntries(installDir).Length <= 1)
                {
                    string u = Path.Combine(installDir, "uninstall.exe");
                    if (File.Exists(u)) File.Delete(u);
                    Directory.Delete(installDir, false);
                }

                Step("Done", 1f);
                done = true;
                header.Text = "Uninstalled";
                header.Sub = optRemoveData.Checked ? "The app and all settings were removed." : "The app was removed. Your settings are kept for next time.";
                header.Invalidate();
                optRemoveData.Visible = false;
                primary.Text = "Close";
                primary.Enabled = true;
                secondary.Visible = false;
            }
            catch (Exception ex)
            {
                Fail("Uninstall failed: " + ex.Message);
            }
        }
    }
}
