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
            try
            {
                string cur = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CrosshairOverlay", "current.txt");
                if (File.Exists(cur)) T.Light = Settings.Parse(File.ReadAllText(cur, System.Text.Encoding.UTF8)).LightTheme;
            }
            catch { }
            T.Init(scale);
            bool uninstall = Array.IndexOf(args, "/uninstall") >= 0;
            bool auto = Array.IndexOf(args, "/auto") >= 0;
            Application.Run(new SetupForm(uninstall, auto));
        }
    }

    class BigLogo : DControl
    {
        public BigLogo() { SetRole(Surface.Side); }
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
        GroupCard optionsCard;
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
            ClientSize = new Size(D(580), D(uninstall ? 330 : 510));
            Text = uninstall ? "Uninstall " + AppInfo.Name : "Install " + AppInfo.Name;
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
                    if (s != null) Icon = new Icon(s, SystemInformation.IconSize);
            }
            catch { }

            // Clean elevated header banner
            var topBar = new SurfacePanel(Surface.Side) { Bounds = new Rectangle(0, 0, ClientSize.Width, D(104)) };
            Controls.Add(topBar);
            Controls.Add(new DividerLine(false) { Bounds = new Rectangle(0, D(104), ClientSize.Width, Math.Max(1, D(1))) });

            topBar.Controls.Add(new BigLogo { Bounds = new Rectangle(D(28), D(22), D(58), D(58)) });
            string existing = InstalledDir();
            installDir = uninstall ? (existing ?? Path.GetDirectoryName(Application.ExecutablePath)) : (existing ?? DefaultDir);
            string sub = uninstall ? "Version " + AppInfo.Version
                : existing != null ? "Already installed — ready to update to v" + AppInfo.Version
                : "Version " + AppInfo.Version + "  ·  Customizable desktop crosshair overlay";
            header = new PageHeader(uninstall ? "Uninstall " + AppInfo.Name : AppInfo.Name, sub)
            {
                Bounds = new Rectangle(D(102), D(23), D(452), D(58))
            };
            header.SetRole(Surface.Side);
            topBar.Controls.Add(header);

            int x = D(28), w = D(524), y = D(124);
            if (!uninstall)
            {
                var sec1 = new SectionLabel("INSTALL LOCATION") { Bounds = new Rectangle(x, y, w, D(20)) };
                y += D(26);
                pathField = new TextField("") { ShowClear = false, Bounds = new Rectangle(x, y, w - D(114), D(40)) };
                pathField.Box.Text = installDir;
                browse = new ButtonX("Browse...", null, false) { Bounds = new Rectangle(x + w - D(104), y, D(104), D(40)) };
                browse.Click += delegate { Browse(); };
                y += D(56);

                var sec2 = new SectionLabel("OPTIONS") { Bounds = new Rectangle(x, y, w, D(20)) };
                y += D(26);

                optionsCard = new GroupCard { Bounds = new Rectangle(x, y, w, D(144)) };
                var st = new Stacker(optionsCard, D(14), D(8), w - D(28), Surface.Card);
                bool desktop = existing == null || File.Exists(DesktopLink);
                optDesktop = st.Add(new ToggleRow("Create a desktop shortcut") { Checked = desktop }, D(38), D(2));
                optionsCard.Dividers.Add(st.Y + D(1));
                st.Gap(D(4));
                optStartup = st.Add(new ToggleRow("Start with Windows (in the tray)") { Checked = SafeStartupEnabled() }, D(38), D(2));
                optionsCard.Dividers.Add(st.Y + D(1));
                st.Gap(D(4));
                optLaunch = st.Add(new ToggleRow("Open the app when setup finishes") { Checked = true }, D(38), D(2));
                optionsCard.Height = st.Y + D(8);

                optionControls = new Control[] { sec1, pathField, browse, sec2, optionsCard };
            }
            else
            {
                optionsCard = new GroupCard { Bounds = new Rectangle(x, y, w, D(58)) };
                var st = new Stacker(optionsCard, D(14), D(8), w - D(28), Surface.Card);
                optRemoveData = st.Add(new ToggleRow("Also delete my settings, saved and liked crosshairs") { Checked = false }, D(38), D(2));
                optionsCard.Height = st.Y + D(8);
                optionControls = new Control[] { optionsCard };
            }
            Controls.AddRange(optionControls);

            // Clean elevated footer bar
            int footerH = D(68);
            int fy = ClientSize.Height - footerH;
            status = new TextLabel { Bounds = new Rectangle(x, fy - D(44), w, D(20)), Visible = false };
            progress = new ProgressLine { Bounds = new Rectangle(x, fy - D(20), w, D(12)), Visible = false };
            Controls.Add(status);
            Controls.Add(progress);

            Controls.Add(new DividerLine(false) { Bounds = new Rectangle(0, fy, ClientSize.Width, Math.Max(1, D(1))) });
            var botBar = new SurfacePanel(Surface.Side) { Bounds = new Rectangle(0, fy + Math.Max(1, D(1)), ClientSize.Width, footerH) };
            Controls.Add(botBar);

            secondary = new ButtonX("Cancel", null, false) { Bounds = new Rectangle(x + w - D(268), D(14), D(124), D(40)) };
            secondary.SetRole(Surface.Side);
            primary = new ButtonX(uninstall ? "Uninstall" : (existing != null ? "Update" : "Install"), null, true) { Bounds = new Rectangle(x + w - D(136), D(14), D(136), D(40)) };
            primary.SetRole(Surface.Side);
            secondary.Click += delegate { Close(); };
            primary.Click += delegate { if (done) Finish(); else if (uninstallMode) RunUninstall(); else RunInstall(); };
            botBar.Controls.Add(secondary);
            botBar.Controls.Add(primary);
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
                lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { "Customizable desktop crosshair overlay" });
                lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
            }
            finally { System.Runtime.InteropServices.Marshal.ReleaseComObject(shell); }
        }

        [System.Runtime.InteropServices.DllImport("shell32.dll")]
        static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);

        static void RefreshIcons()
        {
            try { SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); } catch { }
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
                foreach (Control c in optionControls) c.Visible = false;

                var doneCard = new GroupCard { Bounds = new Rectangle(D(28), D(132), D(524), D(56)) };
                optLaunch.Parent = doneCard;
                optLaunch.SetBounds(D(14), D(8), D(496), D(38));
                optLaunch.Enabled = true;
                optLaunch.Visible = true;
                Controls.Add(doneCard);

                primary.Text = "Finish";
                primary.Enabled = true;
                secondary.Visible = false;
                if (autoMode)
                {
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
                optionsCard.Visible = false;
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
