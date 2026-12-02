// Main window: sidebar navigation (Library, Saved, Editor, Settings), live preview, tray and hotkeys.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace CrosshairOverlay
{
    public class MainForm : Form
    {
        static readonly string DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CrosshairOverlay");
        static readonly string CurrentFile = Path.Combine(DataDir, "current.txt");
        static readonly string FavFile = Path.Combine(DataDir, "favorites.txt");
        static readonly string MyFile = Path.Combine(DataDir, "my_crosshairs.txt");
        static readonly Keys[] HotkeyChoices = {
            Keys.F1, Keys.F2, Keys.F3, Keys.F4, Keys.F5, Keys.F6, Keys.F7, Keys.F8, Keys.F9, Keys.F10, Keys.F11, Keys.F12,
            Keys.Insert, Keys.Home, Keys.End, Keys.PageUp, Keys.PageDown, Keys.Pause, Keys.Scroll };
        static readonly int[] MainSwatches = { 0xFFFFFF, 0x00FF00, 0x7FFF00, 0xDFFF00, 0xFFFF00, 0x00FFFF, 0xFF00FF, 0xFF0000, 0xFF8000, 0x3B82F6 };
        static readonly int[] OutlineSwatches = { 0x000000, 0x1F2937, 0x4B5563, 0xFFFFFF, 0x7F1D1D, 0x1E3A8A };
        const int ContentW = 474;
        const string MyPrefix = "My Crosshair ";

        // page indexes
        const int PageLibrary = 0, PageSaved = 1, PageEditor = 2, PageSettings = 3;

        Settings cfg;
        OverlayForm overlay;
        NotifyIcon tray;
        ToolStripMenuItem trayToggle;
        NavItem[] navs;
        Panel[] pages;
        PreviewBox preview;
        PowerToggle power;
        InfoBox hint;

        // Library
        List<Preset> builtIn, community, allPresets;
        readonly HashSet<string> favs = new HashSet<string>();
        PresetGrid libGrid;
        ChipBar libChips;
        TextField libSearch;
        TextLabel libCount;
        // Saved
        readonly List<Preset> mine = new List<Preset>();
        PresetGrid savedGrid;
        ChipBar savedChips;
        TextLabel savedCount;
        TextField codeField;

        // updates
        ButtonX updateBtn;
        TextLabel updateStatus;
        UpdateInfo pendingUpdate;
        Timer updateTimer;
        bool updateChecking, updateDownloading, updateNotified;

        string selectedKey;
        bool applying;
        ThumbCard[] elemCards;
        Panel[] elemPanels;
        Timer fastTimer, slowTimer;
        readonly List<Action> refreshers = new List<Action>();
        bool dirty, exiting, balloonShown, hotkeyFail, cleaned, saveErrorShown, hiddenNoticeShown;
        double hue;
        int slowTicks;
        uint lastPid = uint.MaxValue;
        bool lastIsGame;

        static int D(int v) { return T.D(v); }

        public MainForm()
        {
            AutoScaleMode = AutoScaleMode.None;
            Text = AppInfo.Name;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = T.Main;
            Font = T.Body;
            ClientSize = new Size(D(1080), D(700));
            cfg = LoadCurrent();
            Icon = MakeIcon();

            var content = new Panel { Dock = DockStyle.Fill, BackColor = T.Main };
            var right = new Panel { Dock = DockStyle.Right, Width = D(330), BackColor = T.Side };
            var side = new Panel { Dock = DockStyle.Left, Width = D(220), BackColor = T.Side };
            // thin divider lines between the sidebar, the page and the preview panel
            var lineR = new Panel { Dock = DockStyle.Right, Width = Math.Max(1, D(1)), BackColor = T.Border };
            var lineL = new Panel { Dock = DockStyle.Left, Width = Math.Max(1, D(1)), BackColor = T.Border };
            Controls.Add(content);
            Controls.Add(lineR);
            Controls.Add(right);
            Controls.Add(lineL);
            Controls.Add(side);

            LoadData();
            BuildSide(side);
            BuildRight(right);
            BuildPages(content);
            SelectPage(PageLibrary);
            ApplyViewBg();

            overlay = new OverlayForm();

            var menu = new ContextMenuStrip();
            trayToggle = new ToolStripMenuItem("Show crosshair", null, delegate { ToggleVisible(); });
            menu.Items.Add(trayToggle);
            menu.Items.Add("Open " + AppInfo.Name, null, delegate { ShowSettings(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit", null, delegate { ExitApp(); });
            tray = new NotifyIcon { Icon = new Icon(Icon, SystemInformation.SmallIconSize), Text = AppInfo.Name, Visible = true, ContextMenuStrip = menu };
            tray.DoubleClick += delegate { ShowSettings(); };

            fastTimer = new Timer { Interval = 33 };
            fastTimer.Tick += delegate
            {
                hue = (hue + cfg.RainbowSpeed * 0.6) % 360.0;
                UpdateOverlay(true);
                if (Visible)
                {
                    preview.Invalidate();
                    foreach (ThumbCard c in elemCards) c.Invalidate();
                }
            };
            fastTimer.Enabled = cfg.Rainbow;

            slowTimer = new Timer { Interval = 250 };
            slowTimer.Tick += SlowTick;
            slowTimer.Start();

            // look for a new version a few seconds after start, then every 6 hours
            updateTimer = new Timer { Interval = 5000 };
            updateTimer.Tick += delegate { updateTimer.Interval = 6 * 60 * 60 * 1000; CheckForUpdate(false); };
            if (Updater.Enabled) updateTimer.Start();

            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
            UpdateOverlay(true);
            UpdateUi();
        }

        // ================= updates =================

        // manual = from the "Check now" button (also reports "up to date" / errors)
        void CheckForUpdate(bool manual)
        {
            if (!Updater.Enabled || updateChecking || updateDownloading) return;
            updateChecking = true;
            if (manual) SetUpdateStatus("Checking...");
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                UpdateInfo info = null;
                string error = null;
                try { info = Updater.Check(); }
                catch (Exception ex) { error = ex.Message; }
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        updateChecking = false;
                        if (info != null) ShowUpdate(info);
                        else if (manual) SetUpdateStatus(error != null ? "Couldn't check: " + error : "You're up to date (version " + AppInfo.Version + ").");
                    }));
                }
                catch { }
            });
        }

        void SetUpdateStatus(string text)
        {
            if (updateStatus == null) return;
            updateStatus.Text = text;
            updateStatus.Invalidate();
        }

        void ShowUpdate(UpdateInfo info)
        {
            pendingUpdate = info;
            updateBtn.Text = "Update to " + info.Version;
            updateBtn.Visible = true;
            updateBtn.Enabled = true;
            updateBtn.BringToFront();
            SetUpdateStatus("Version " + info.Version + " is available. Press \"Update to " + info.Version + "\" at the top right.");
            if (!updateNotified && tray != null)
            {
                updateNotified = true;
                tray.ShowBalloonTip(5000, AppInfo.Name, "Version " + info.Version + " is available. Open the app and press Update.", ToolTipIcon.Info);
            }
        }

        // download the new installer, run it in update mode, and close this copy so it can be replaced
        void StartUpdate()
        {
            if (pendingUpdate == null || updateDownloading) return;
            updateDownloading = true;
            updateBtn.Enabled = false;
            updateBtn.Text = "Downloading...";
            string file = Updater.DownloadPath(pendingUpdate);
            var wc = new System.Net.WebClient();
            wc.Headers.Add("User-Agent", "CrosshairOverlay-Updater");
            wc.DownloadProgressChanged += (o, e) => { updateBtn.Text = "Downloading " + e.ProgressPercentage + "%"; };
            wc.DownloadFileCompleted += (o, e) =>
            {
                wc.Dispose();
                updateDownloading = false;
                if (e.Error != null || e.Cancelled || !File.Exists(file))
                {
                    updateBtn.Text = "Update failed, retry";
                    updateBtn.Enabled = true;
                    SetUpdateStatus("Download failed: " + (e.Error != null ? e.Error.Message : "cancelled"));
                    return;
                }
                try
                {
                    SaveCurrent();
                    Process.Start(new ProcessStartInfo(file, "/auto") { UseShellExecute = true });
                    ExitApp();
                }
                catch (Exception ex)
                {
                    updateBtn.Text = "Update failed, retry";
                    updateBtn.Enabled = true;
                    SetUpdateStatus("Couldn't start the installer: " + ex.Message);
                }
            };
            System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072;
            wc.DownloadFileAsync(new Uri(pendingUpdate.DownloadUrl), file);
        }

        // ================= layout =================

        void BuildSide(Panel side)
        {
            side.Controls.Add(new LogoBox { BackColor = T.Side, Bounds = new Rectangle(D(20), D(22), D(190), D(44)) });
            side.Controls.Add(new SectionLabel("MENU") { BackColor = T.Side, Bounds = new Rectangle(D(20), D(88), D(180), D(20)) });
            string[,] items = {
                { "", "Library" },
                { "", "Saved" },
                { "", "Editor" },
                { "", "Settings" } };
            navs = new NavItem[items.GetLength(0)];
            for (int i = 0; i < navs.Length; i++)
            {
                var n = new NavItem(items[i, 0], items[i, 1]) { Bounds = new Rectangle(D(12), D(116) + i * D(46), D(196), D(42)) };
                int idx = i;
                n.Click += delegate { SelectPage(idx); };
                navs[i] = n;
                side.Controls.Add(n);
            }
            power = new PowerToggle { Bounds = new Rectangle(D(12), D(700 - 104), D(196), D(88)) };
            power.IsOn = () => cfg.Visible;
            power.KeyHint = () => KeyName(cfg.ToggleKey);
            power.Click += delegate { ToggleVisible(); };
            side.Controls.Add(power);
        }

        void BuildRight(Panel right)
        {
            right.Controls.Add(new SectionLabel("PREVIEW") { BackColor = T.Side, Bounds = new Rectangle(D(16), D(24), D(298), D(20)) });
            // only shown when a newer version exists on GitHub
            updateBtn = new ButtonX("Update", "", true) { BackColor = T.Side, Visible = false, Bounds = new Rectangle(D(16) + D(298) - D(170), D(16), D(170), D(32)) };
            updateBtn.Click += delegate { StartUpdate(); };
            right.Controls.Add(updateBtn);
            updateBtn.BringToFront();
            preview = new PreviewBox { BackColor = T.Side, Bounds = new Rectangle(D(16), D(54), D(298), D(298)) };
            preview.Cfg = () => cfg;
            preview.Rgb = CurrentRgb;
            right.Controls.Add(preview);

            // background behind every crosshair preview (this panel, Library/Saved cards, Editor cards)
            var seg = new Segment(new[] { "Dark", "Light", "Wall" }) { BackColor = T.Side, Bounds = new Rectangle(D(16), D(364), D(298), D(36)) };
            seg.Index = Math.Max(0, Math.Min(2, cfg.ViewBg));
            preview.Bg = seg.Index;
            seg.Changed = i => { cfg.ViewBg = i; dirty = true; ApplyViewBg(); };
            right.Controls.Add(seg);

            var zoom = new SliderRow("Zoom", 1, 10) { BackColor = T.Side, LabelW = D(52), Unit = "x", Bounds = new Rectangle(D(16), D(408), D(298), D(36)) };
            zoom.Value = preview.Zoom;
            zoom.Changed = v => { preview.Zoom = v; preview.Invalidate(); };
            preview.ZoomChanged = () => zoom.Value = preview.Zoom;
            right.Controls.Add(zoom);

            hint = new InfoBox { BackColor = T.Side, Bounds = new Rectangle(D(16), D(458), D(298), D(160)) };
            right.Controls.Add(hint);

            var hide = new ButtonX("Minimize to tray", "", false) { BackColor = T.Side, Bounds = new Rectangle(D(16), D(632), D(298), D(40)) };
            hide.Click += delegate { HideToTray(); };
            right.Controls.Add(hide);
        }

        Stacker NewPage(Panel content, string title, string sub, out Panel page)
        {
            var pg = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = T.Main, Visible = false };
            pg.HandleCreated += delegate { T.SetWindowTheme(pg.Handle, T.ScrollTheme, null); };
            content.Controls.Add(pg);
            page = pg;
            var st = new Stacker(pg, D(26), D(24), D(ContentW));
            st.Add(new PageHeader(title, sub), D(62), D(14));
            return st;
        }

        static void EndPage(Stacker st) { st.Add(new Control { BackColor = T.Main }, D(24), 0); }

        void Section(Stacker st, string text) { st.Gap(D(6)); st.Add(new SectionLabel(text), D(22), D(6)); }

        void BuildPages(Panel content)
        {
            pages = new Panel[4];
            BuildLibraryPage(content);
            BuildSavedPage(content);
            BuildEditorPage(content);
            BuildSettingsPage(content);
        }

        // ---------- Library ----------

        static readonly string[] LibCategories = { "Popular", "Pro", "Competitive", "Streamer", "Fun", "Basic" };
        const int CatBasic = 5;

        PresetGrid MakeGrid(Panel page, Stacker st)
        {
            var g = new PresetGrid();
            g.SetBounds(st.X, st.Y, D(ContentW) + D(14), D(700) - st.Y - D(10));
            page.Controls.Add(g);
            g.Picked = PickPreset;
            return g;
        }

        void BuildLibraryPage(Panel content)
        {
            Panel page;
            Stacker st = NewPage(content, "Library", "Click a card to use it right away. Tap the heart to keep it in Saved.", out page);
            page.AutoScroll = false;
            pages[PageLibrary] = page;

            libChips = st.Add(new ChipBar(LibCategories), D(34), D(10));
            libChips.Changed = i => FilterLibrary(false);
            libSearch = st.Add(new TextField("Search by name, e.g. TenZ, aspas, Demon1"), D(36), D(6));
            libSearch.Box.TextChanged += delegate { FilterLibrary(false); };
            libCount = st.Add(new TextLabel(), D(20), D(6));
            libGrid = MakeGrid(page, st);
            libGrid.IsFav = p => favs.Contains(p.Key);
            libGrid.FavToggled = p =>
            {
                if (!favs.Remove(p.Key)) favs.Add(p.Key);
                SaveFavs();
                UpdateCounts();
                FilterSaved(true);
            };
            libGrid.EmptyText = "No crosshair matches your search.";
            FilterLibrary(false);
        }

        void FilterLibrary(bool keepScroll)
        {
            int cat = libChips.Index;
            string q = libSearch.Box.Text.Trim();
            var list = new List<Preset>();
            int rank = 0;
            foreach (Preset p in cat == CatBasic ? builtIn : community)
            {
                if (cat == 1 && !p.HasTag("pro")) continue;
                if (cat == 2 && !p.HasTag("competitive")) continue;
                if (cat == 3 && !p.HasTag("streamer")) continue;
                if (cat == 4 && !p.HasTag("funny")) continue;
                // rank inside the chosen category, counted before the search filter
                rank++;
                p.ShownRank = rank;
                if (q.Length > 0 && p.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                list.Add(p);
            }
            libGrid.ShowRank = cat != CatBasic;
            libGrid.SetItems(list, keepScroll);
            UpdateCounts();
        }

        // ---------- Saved ----------

        static readonly string[] SavedCategories = { "All", "My designs", "Liked" };

        void BuildSavedPage(Panel content)
        {
            Panel page;
            Stacker st = NewPage(content, "Saved", "Your own designs and the crosshairs you liked, all in one place.", out page);
            page.AutoScroll = false;
            pages[PageSaved] = page;

            codeField = st.Place(new TextField("Paste a code: Valorant (0;P;...) or this app (CH1:...)"), 0, D(ContentW - 112), D(38));
            var import = st.Place(new ButtonX("Import", "", true), D(ContentW - 100), D(100), D(38));
            import.Click += delegate { ImportCode(import); };
            codeField.Box.KeyDown += (o, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; ImportCode(import); } };
            st.Gap(D(50));

            savedChips = st.Add(new ChipBar(SavedCategories) { HeartIndex = 2 }, D(34), D(10));
            savedChips.Changed = i => FilterSaved(false);
            savedCount = st.Add(new TextLabel(), D(20), D(6));
            savedGrid = MakeGrid(page, st);
            savedGrid.IsFav = p => p.Key.StartsWith("my:") || favs.Contains(p.Key);
            savedGrid.FavToggled = p =>
            {
                if (p.Key.StartsWith("my:"))
                {
                    if (MessageBox.Show(this, "Delete \"" + p.Name + "\"? This can't be undone.", AppInfo.Name,
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                    mine.Remove(p);
                    SaveMine();
                }
                else
                {
                    favs.Remove(p.Key);
                    SaveFavs();
                    libGrid.Invalidate();
                }
                FilterSaved(true);
            };
            FilterSaved(false);
        }

        void FilterSaved(bool keepScroll)
        {
            if (savedGrid == null) return;
            int cat = savedChips.Index;
            var list = new List<Preset>();
            if (cat != 2)
            {
                var m = new List<Preset>(mine);
                m.Reverse(); // newest first
                list.AddRange(m);
            }
            if (cat != 1)
                foreach (Preset p in allPresets) if (favs.Contains(p.Key)) list.Add(p);
            savedGrid.ShowRank = false;
            savedGrid.EmptyText = cat == 1
                ? "No designs yet.\nMake one in Editor and press Save."
                : cat == 2
                    ? "No liked crosshairs yet.\nTap the heart on any card in Library."
                    : "Nothing saved yet.\nTap the heart on a card in Library, or press Save in Editor.";
            savedGrid.SetItems(list, keepScroll);
            UpdateCounts();
        }

        void UpdateCounts()
        {
            if (libCount != null)
            {
                string what = libChips.Index == CatBasic ? "basic crosshairs" : "crosshairs, most popular first";
                libCount.Text = libGrid.Items.Count + " " + what;
            }
            if (savedCount != null)
            {
                int liked = 0;
                foreach (Preset p in allPresets) if (favs.Contains(p.Key)) liked++;
                savedCount.Text = mine.Count + " my designs  ·  " + liked + " liked";
            }
        }

        void PickPreset(Preset p)
        {
            applying = true;
            ApplyProfile(p.S.Clone());
            applying = false;
            selectedKey = p.Key;
            libGrid.SelectedKey = savedGrid.SelectedKey = p.Key;
            libGrid.Invalidate();
            savedGrid.Invalidate();
        }

        // Import a Valorant or app code: use it now and keep it under Saved > My designs.
        void ImportCode(ButtonX btn)
        {
            Settings s;
            try { s = Settings.FromShareCode(codeField.Box.Text); }
            catch
            {
                Flash(btn, "Invalid code", "Import");
                return;
            }
            Preset p = AddDesign(s, "Imported ");
            codeField.Box.Text = "";
            PickPreset(p);
            savedChips.Index = 0;
            savedChips.Invalidate();
            FilterSaved(false);
            Flash(btn, "Added", "Import");
        }

        static void Flash(ButtonX btn, string text, string normal)
        {
            btn.Text = text;
            var t = new Timer { Interval = 1600 };
            t.Tick += delegate { btn.Text = normal; t.Dispose(); };
            t.Start();
        }

        // the crosshair shape only, without per-computer options (position, monitor, hotkeys...)
        static string ShapeText(Settings s)
        {
            Settings c = s.Clone(), d = new Settings();
            c.Visible = d.Visible; c.OnlyValorant = d.OnlyValorant; c.Monitor = d.Monitor;
            c.OffsetX = d.OffsetX; c.OffsetY = d.OffsetY; c.ToggleKey = d.ToggleKey; c.MenuKey = d.MenuKey;
            c.EvenLock = d.EvenLock; c.LightTheme = d.LightTheme; c.ViewBg = d.ViewBg;
            return c.Serialize(';');
        }

        // Adds a design to "My designs" (or returns the existing one with the same shape).
        Preset AddDesign(Settings s, string prefix)
        {
            string shape = ShapeText(s);
            foreach (Preset p in mine) if (ShapeText(p.S) == shape) return p;
            int n = 1;
            foreach (Preset p in mine)
            {
                int k;
                if (p.Name.StartsWith(prefix) && int.TryParse(p.Name.Substring(prefix.Length), out k)) n = Math.Max(n, k + 1);
            }
            var np = new Preset(prefix + n, "Your design", Settings.Parse(shape));
            np.Key = "my:" + np.Name;
            mine.Add(np);
            SaveMine();
            return np;
        }

        void SaveDesign(ButtonX btn)
        {
            int before = mine.Count;
            Preset p = AddDesign(cfg, MyPrefix);
            selectedKey = p.Key;
            libGrid.SelectedKey = savedGrid.SelectedKey = p.Key;
            FilterSaved(true);
            Flash(btn, mine.Count > before ? "Saved as " + p.Name : "Already saved", "Save");
        }

        void CopyCode(ButtonX btn)
        {
            try { Clipboard.SetText(cfg.ToShareCode()); Flash(btn, "Copied!", "Copy code"); }
            catch { Flash(btn, "Copy failed", "Copy code"); }
        }

        // ---------- data loading / migration ----------

        void LoadData()
        {
            builtIn = Presets();
            community = LoadCommunityPresets();
            allPresets = new List<Preset>(community);
            allPresets.AddRange(builtIn);
            LoadFavs();
            LoadMine();
        }

        static string TagText(string[] tags)
        {
            var parts = new List<string>();
            foreach (string t in tags)
            {
                if (t == "pro") parts.Add("Pro");
                else if (t == "competitive") parts.Add("Competitive");
                else if (t == "streamer") parts.Add("Streamer");
                else if (t == "funny") parts.Add("Fun");
                else parts.Add(t);
            }
            return parts.Count > 0 ? string.Join(" · ", parts.ToArray()) : "Community";
        }

        static List<Preset> LoadCommunityPresets()
        {
            var list = new List<Preset>();
            try
            {
                using (Stream s = typeof(MainForm).Assembly.GetManifestResourceStream("presets.tsv"))
                using (var r = new StreamReader(s, Encoding.UTF8))
                {
                    string line;
                    int rank = 0;
                    while ((line = r.ReadLine()) != null)
                    {
                        string[] f = line.Split('\t');
                        if (f.Length < 3 || f[2].Length == 0) continue;
                        Settings st;
                        try { st = ValorantCode.Parse(f[2]); } catch { continue; }
                        rank++;
                        string[] tags = f[1].Length > 0 ? f[1].Split(',') : new string[0];
                        string nm = f[0].Trim();
                        var p = new Preset(nm, TagText(tags), st) { Tags = tags, Rank = rank, Code = f[2] };
                        // the crosshair's id never changes, so a heart survives list updates
                        p.Key = f.Length > 3 && f[3].Trim().Length > 0 ? "sg:" + f[3].Trim() : "sg:" + nm + "|" + f[2];
                        p.LegacyKey = "sg:" + nm + "|" + f[2];
                        list.Add(p);
                    }
                }
            }
            catch { }
            return list;
        }

        void LoadFavs()
        {
            try
            {
                string path = File.Exists(FavFile) ? FavFile : (File.Exists(FavFile + ".tmp") ? FavFile + ".tmp" : null);
                if (path != null)
                    foreach (string l in File.ReadAllLines(path, Encoding.UTF8))
                        if (l.Trim().Length > 0) favs.Add(l.Trim());
            }
            catch (Exception ex) { SaveError("Loading liked crosshairs", ex); }

            // Older versions stored likes differently; convert them to the current keys.
            bool changed = false;
            foreach (string k in new List<string>(favs))
            {
                Preset hit = null;
                if (k.StartsWith("my:"))
                {
                    // your designs now always appear in Saved, they no longer need a like
                    favs.Remove(k);
                    changed = true;
                    continue;
                }
                if (k.StartsWith("sg:") && k.IndexOf('|') >= 0)
                {
                    string code = k.Substring(k.IndexOf('|') + 1);
                    string name = k.Substring(3, k.IndexOf('|') - 3).Trim();
                    foreach (Preset p in community) if (p.LegacyKey == "sg:" + name + "|" + code) { hit = p; break; }
                    if (hit == null) foreach (Preset p in community) if (p.Code == code) { hit = p; break; }
                }
                else if (k.StartsWith("app:"))
                    foreach (Preset p in builtIn) if (p.Key != k && p.LegacyKey == k) { hit = p; break; }
                if (hit == null || hit.Key == k) continue;
                favs.Remove(k);
                favs.Add(hit.Key);
                changed = true;
            }
            if (changed) SaveFavs();
        }

        void SaveFavs() { WriteLinesSafe(FavFile, new List<string>(favs).ToArray(), "liked crosshairs"); }

        void LoadMine()
        {
            bool changed = false;
            try
            {
                if (!File.Exists(MyFile)) return;
                foreach (string line in File.ReadAllLines(MyFile, Encoding.UTF8))
                {
                    string[] f = line.Split('\t');
                    if (f.Length < 2 || f[0].Trim().Length == 0) continue;
                    string name = f[0].Trim();
                    const string oldPrefix = "เป้าของฉัน "; // "เป้าของฉัน " from the Thai version
                    if (name.StartsWith(oldPrefix)) { name = MyPrefix + name.Substring(oldPrefix.Length); changed = true; }
                    var p = new Preset(name, "Your design", Settings.Parse(f[1]));
                    p.Key = "my:" + p.Name;
                    mine.Add(p);
                }
            }
            catch { }
            if (changed) SaveMine();
        }

        void SaveMine()
        {
            var lines = new List<string>();
            foreach (Preset p in mine) lines.Add(p.Name + "\t" + ShapeText(p.S));
            WriteLinesSafe(MyFile, lines.ToArray(), "your designs");
        }

        // Write to a temp file first, then swap it in, so a crash or kill mid-write can never
        // leave an empty or half-written file. Tells the user if saving fails.
        bool WriteLinesSafe(string path, string[] lines, string what)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string tmp = path + ".tmp";
                File.WriteAllLines(tmp, lines, Encoding.UTF8);
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
                return true;
            }
            catch (Exception ex) { SaveError("Saving " + what, ex); return false; }
        }

        void SaveError(string what, Exception ex)
        {
            if (tray == null || saveErrorShown) return;
            saveErrorShown = true; // show once per run, so a repeated failure does not spam
            try { tray.ShowBalloonTip(5000, AppInfo.Name, what + " failed: " + ex.Message, ToolTipIcon.Warning); }
            catch { }
        }

        // ---------- Editor ----------

        Settings ElemShape(int k)
        {
            Settings c = cfg.Clone();
            if (k < 4)
            {
                c.Inner = k == 0; c.Outer = k == 1; c.Dot = k == 2; c.Circle = k == 3;
            }
            else if (!(c.Inner || c.Outer || c.Dot || c.Circle)) c.Inner = true;
            if (k == 4) c.Outline = true;
            return c;
        }

        void BuildEditorPage(Panel content)
        {
            Panel page;
            Stacker st = NewPage(content, "Editor", "Pick a part to adjust.", out page);
            pages[PageEditor] = page;

            var save = new ButtonX("Save", "", true);
            save.SetBounds(st.X + D(ContentW) - D(150), D(30), D(150), D(38));
            save.Click += delegate { SaveDesign(save); };
            var copy = new ButtonX("Copy code", "", false);
            copy.SetBounds(st.X + D(ContentW) - D(150) - D(10) - D(130), D(30), D(130), D(38));
            copy.Click += delegate { CopyCode(copy); };
            page.Controls.Add(save);
            page.Controls.Add(copy);
            save.BringToFront();
            copy.BringToFront();

            string[] names = { "Inner", "Outer", "Dot", "Circle", "Outline", "Color" };
            int n = names.Length, gap = D(10), cols = 3;
            int cw = (D(ContentW) - gap * (cols - 1)) / cols, ch = D(64);
            elemCards = new ThumbCard[n];
            elemPanels = new Panel[n];
            for (int i = 0; i < n; i++)
            {
                int k = i;
                var c = new ThumbCard(names[i]) { Horizontal = true, ShowStatus = k < 5 };
                c.Shape = () => ElemShape(k);
                c.Rgb = CurrentRgb;
                c.Click += delegate { SelectElem(k); };
                c.SetBounds(st.X + (i % cols) * (cw + gap), st.Y + (i / cols) * (ch + gap), cw, ch);
                page.Controls.Add(c);
                elemCards[i] = c;
            }
            st.Gap(2 * ch + gap + D(18));
            int top = st.Y;

            Stacker s = ElemPanel(page, 0, top, "INNER LINES");
            Toggle(s, "Show inner lines", () => cfg.Inner, v => cfg.Inner = v);
            Slider(s, "Length", 0, 50, () => cfg.InnerLength, v => cfg.InnerLength = v, "");
            Slider(s, "Thickness", 1, 20, () => cfg.InnerThickness, v => cfg.InnerThickness = v, "").Step = EvenStep;
            EvenToggle(s);
            Slider(s, "Gap from center", 0, 50, () => cfg.InnerGap, v => cfg.InnerGap = v, "");
            Slider(s, "Opacity", 0, 100, () => cfg.InnerOpacity, v => cfg.InnerOpacity = v, "%");
            Toggle(s, "Separate vertical length", () => cfg.InnerSplit, v => cfg.InnerSplit = v);
            Slider(s, "Vertical length", 0, 50, () => cfg.InnerLengthV, v => cfg.InnerLengthV = v, "");
            Toggle(s, "T-Style (no top line)", () => cfg.TStyle, v => cfg.TStyle = v);
            FinishElem(0, s);

            s = ElemPanel(page, 1, top, "OUTER LINES");
            Toggle(s, "Show outer lines", () => cfg.Outer, v => cfg.Outer = v);
            Slider(s, "Length", 0, 50, () => cfg.OuterLength, v => cfg.OuterLength = v, "");
            Slider(s, "Thickness", 1, 20, () => cfg.OuterThickness, v => cfg.OuterThickness = v, "").Step = EvenStep;
            EvenToggle(s);
            Slider(s, "Gap from center", 0, 80, () => cfg.OuterGap, v => cfg.OuterGap = v, "");
            Slider(s, "Opacity", 0, 100, () => cfg.OuterOpacity, v => cfg.OuterOpacity = v, "%");
            Toggle(s, "Separate vertical length", () => cfg.OuterSplit, v => cfg.OuterSplit = v);
            Slider(s, "Vertical length", 0, 50, () => cfg.OuterLengthV, v => cfg.OuterLengthV = v, "");
            FinishElem(1, s);

            s = ElemPanel(page, 2, top, "CENTER DOT");
            Toggle(s, "Show center dot", () => cfg.Dot, v => cfg.Dot = v);
            Slider(s, "Size", 1, 20, () => cfg.DotSize, v => cfg.DotSize = v, "").Step = EvenStep;
            EvenToggle(s);
            Slider(s, "Opacity", 0, 100, () => cfg.DotOpacity, v => cfg.DotOpacity = v, "%");
            Toggle(s, "Round dot", () => cfg.DotRound, v => cfg.DotRound = v);
            FinishElem(2, s);

            s = ElemPanel(page, 3, top, "CIRCLE");
            Toggle(s, "Show circle", () => cfg.Circle, v => cfg.Circle = v);
            Slider(s, "Radius", 2, 100, () => cfg.CircleRadius, v => cfg.CircleRadius = v, "");
            Slider(s, "Line thickness", 1, 10, () => cfg.CircleThickness, v => cfg.CircleThickness = v, "");
            Slider(s, "Opacity", 0, 100, () => cfg.CircleOpacity, v => cfg.CircleOpacity = v, "%");
            FinishElem(3, s);

            s = ElemPanel(page, 4, top, "OUTLINE");
            Toggle(s, "Show outline", () => cfg.Outline, v => cfg.Outline = v);
            Slider(s, "Thickness", 1, 6, () => cfg.OutlineThickness, v => cfg.OutlineThickness = v, "");
            Slider(s, "Opacity", 0, 100, () => cfg.OutlineOpacity, v => cfg.OutlineOpacity = v, "%");
            ColorPick(s, "Outline color", OutlineSwatches, () => cfg.OutlineColor, v => cfg.OutlineColor = v);
            FinishElem(4, s);

            s = ElemPanel(page, 5, top, "COLOR & EFFECTS");
            ColorPick(s, "Main color", MainSwatches, () => cfg.MainColor, v => cfg.MainColor = v);
            Toggle(s, "Rainbow mode (RGB)", () => cfg.Rainbow, v => cfg.Rainbow = v);
            Slider(s, "Rainbow speed", 1, 20, () => cfg.RainbowSpeed, v => cfg.RainbowSpeed = v, "");
            Slider(s, "Rotation", 0, 90, () => cfg.Rotation, v => cfg.Rotation = v, "°");
            FinishElem(5, s);

            SelectElem(0);
        }

        Stacker ElemPanel(Panel page, int k, int top, string title)
        {
            var p = new Panel { BackColor = T.Main, Visible = false };
            p.SetBounds(D(26), top, D(ContentW), D(100));
            page.Controls.Add(p);
            elemPanels[k] = p;
            var s = new Stacker(p, 0, 0, D(ContentW));
            s.Add(new SectionLabel(title), D(22), D(8));
            return s;
        }

        void FinishElem(int k, Stacker s) { elemPanels[k].Height = s.Y + D(24); }

        void SelectElem(int k)
        {
            for (int i = 0; i < elemPanels.Length; i++)
            {
                elemPanels[i].Visible = i == k;
                elemCards[i].Selected = i == k;
                elemCards[i].Invalidate();
            }
        }

        // ---------- Settings ----------

        void BuildSettingsPage(Panel content)
        {
            Panel page;
            Stacker st = NewPage(content, "Settings", "Everything is saved automatically.", out page);
            pages[PageSettings] = page;

            string[] monitors = new string[Screen.AllScreens.Length];
            for (int i = 0; i < monitors.Length; i++)
            {
                Screen s = Screen.AllScreens[i];
                monitors[i] = "Monitor " + (i + 1) + "  (" + s.Bounds.Width + "x" + s.Bounds.Height + ")" + (s.Primary ? "  Primary" : "");
            }
            string[] keyNames = new string[HotkeyChoices.Length];
            for (int i = 0; i < keyNames.Length; i++) keyNames[i] = HotkeyChoices[i].ToString();

            Section(st, "APPEARANCE");
            Choice(st, "Theme", new[] { "Light  (white + orange)", "Dark  (black + teal)" }, () => cfg.LightTheme ? 0 : 1,
                v => { cfg.LightTheme = v == 0; ApplyThemeNow(); });

            Section(st, "DISPLAY");
            Toggle(st, "Show crosshair", () => cfg.Visible, v => cfg.Visible = v);
            Choice(st, "Monitor", monitors, () => cfg.Monitor, v => cfg.Monitor = v);

            Section(st, "POSITION");
            Slider(st, "Move left / right (X)", -300, 300, () => cfg.OffsetX, v => cfg.OffsetX = v, "");
            Slider(st, "Move up / down (Y)", -300, 300, () => cfg.OffsetY, v => cfg.OffsetY = v, "");
            st.Gap(D(4));
            var center = st.Place(new ButtonX("Re-center", "", false), 0, D(160), D(38));
            center.Click += delegate { cfg.OffsetX = 0; cfg.OffsetY = 0; RefreshControls(); Changed(); };
            st.Gap(D(50));

            Section(st, "HOTKEYS");
            Choice(st, "Show / hide crosshair", keyNames, () => Array.IndexOf(HotkeyChoices, (Keys)cfg.ToggleKey),
                v => { cfg.ToggleKey = (int)HotkeyChoices[v]; RegisterHotkeys(); });
            Choice(st, "Open / hide this window", keyNames, () => Array.IndexOf(HotkeyChoices, (Keys)cfg.MenuKey),
                v => { cfg.MenuKey = (int)HotkeyChoices[v]; RegisterHotkeys(); });

            Section(st, "STARTUP");
            Toggle(st, "Start with Windows (in the tray)", AppInfo.StartupEnabled, v =>
            {
                try { AppInfo.SetStartup(v, Application.ExecutablePath); }
                catch (Exception ex) { SaveError("Changing startup", ex); }
            });

            Section(st, "RESET & DATA");
            var reset = st.Place(new ButtonX("Reset crosshair", "", false), 0, D(ContentW / 2 - 4), D(38));
            reset.Click += delegate
            {
                if (MessageBox.Show(this, "Reset the crosshair to the default look?", AppInfo.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    ApplyProfile(new Settings());
            };
            var folder = st.Place(new ButtonX("Open data folder", "", false), D(ContentW / 2 + 4), D(ContentW / 2 - 4), D(38));
            folder.Click += delegate { Directory.CreateDirectory(DataDir); Process.Start("explorer.exe", "\"" + DataDir + "\""); };
            st.Gap(D(50));

            Section(st, "UPDATES");
            var check = st.Place(new ButtonX("Check for updates", "", false), 0, D(200), D(38));
            check.Click += delegate { CheckForUpdate(true); };
            st.Gap(D(44));
            updateStatus = st.Add(new TextLabel { Text = Updater.Enabled ? "Checks automatically when the app starts." : "Update source not set up yet." }, D(22), D(8));

            Section(st, "HOW TO USE WITH VALORANT");
            st.Add(new InfoBox
            {
                Text = "1.  In Valorant, open Settings > Video > Display Mode and choose Windowed Fullscreen. In Fullscreen the game covers the crosshair.\n" +
                       "2.  Turn off the in-game crosshair, or set its opacity to 0.\n" +
                       "3.  Pick a crosshair in Library, or make your own in Editor.\n" +
                       "4.  Close this window any time. The app keeps running in the tray."
            }, D(150), D(8));

            Section(st, "ABOUT");
            st.Add(new InfoBox
            {
                Text = AppInfo.Name + "  version " + AppInfo.Version + "\n" +
                       "Settings are stored in %APPDATA%\\CrosshairOverlay.\n" +
                       "The app only draws on top of your screen. It never touches game files or memory."
            }, D(96), D(8));
            EndPage(st);
        }

        // ================= bound rows =================

        void Toggle(Stacker st, string label, Func<bool> get, Action<bool> set)
        {
            var r = new ToggleRow(label) { Checked = get() };
            r.Changed = v => { set(v); Changed(); };
            refreshers.Add(() => r.Checked = get());
            st.Add(r, D(40));
        }

        int EvenStep() { return cfg.EvenLock ? 2 : 1; }

        // One switch shown under each thickness/size slider; all copies stay in sync through RefreshControls.
        void EvenToggle(Stacker s)
        {
            Toggle(s, "Even sizes only (always centered)", () => cfg.EvenLock, v =>
            {
                cfg.EvenLock = v;
                if (v) MakeEven();
                RefreshControls();
            });
        }

        // turn odd sizes into the next even number (3 -> 4), so the crosshair is centred right away
        void MakeEven()
        {
            if (cfg.InnerThickness % 2 == 1) cfg.InnerThickness = Math.Min(20, cfg.InnerThickness + 1);
            if (cfg.OuterThickness % 2 == 1) cfg.OuterThickness = Math.Min(20, cfg.OuterThickness + 1);
            if (cfg.DotSize % 2 == 1) cfg.DotSize = Math.Min(20, cfg.DotSize + 1);
        }

        SliderRow Slider(Stacker st, string label, int min, int max, Func<int> get, Action<int> set, string unit)
        {
            var r = new SliderRow(label, min, max) { Unit = unit };
            r.Value = get();
            r.Changed = v => { set(v); Changed(); };
            refreshers.Add(() => r.Value = get());
            st.Add(r, D(42));
            return r;
        }

        void Choice(Stacker st, string label, string[] items, Func<int> get, Action<int> set)
        {
            var r = new ChoiceRow(label, items);
            r.Index = get();
            r.Changed = v => { set(v); Changed(); };
            refreshers.Add(() => r.Index = get());
            st.Add(r, D(44));
        }

        void ColorPick(Stacker st, string label, int[] swatches, Func<int> get, Action<int> set)
        {
            var r = new ColorRow(label, swatches) { Value = get() };
            r.Changed = v => { set(v); Changed(); };
            refreshers.Add(() => r.Value = get());
            st.Add(r, D(80));
        }

        void RefreshControls() { foreach (Action a in refreshers) a(); }

        void ApplyViewBg()
        {
            int bg = Math.Max(0, Math.Min(2, cfg.ViewBg));
            preview.Bg = bg;
            preview.Invalidate();
            if (libGrid != null) { libGrid.Bg = bg; libGrid.Invalidate(); }
            if (savedGrid != null) { savedGrid.Bg = bg; savedGrid.Invalidate(); }
            if (elemCards != null) foreach (ThumbCard c in elemCards) { c.Bg = bg; c.Invalidate(); }
        }

        // switch the whole window to the chosen theme right away
        void ApplyThemeNow()
        {
            if (T.Light == cfg.LightTheme) return;
            SuspendLayout();
            T.SetTheme(cfg.LightTheme, this);
            T.StyleTitleBar(Handle);
            foreach (Panel pg in pages)
                if (pg.IsHandleCreated) T.SetWindowTheme(pg.Handle, T.ScrollTheme, null);
            ResumeLayout(true);
            Invalidate(true);
        }

        // theme saved last time, read before any window is created
        public static bool PeekLightTheme()
        {
            try { if (File.Exists(CurrentFile)) return Settings.Parse(File.ReadAllText(CurrentFile, Encoding.UTF8)).LightTheme; }
            catch { }
            return true;
        }

        void SelectPage(int i)
        {
            for (int k = 0; k < pages.Length; k++)
            {
                pages[k].Visible = k == i;
                navs[k].Selected = k == i;
                navs[k].Invalidate();
            }
        }

        // ================= runtime =================

        void Changed()
        {
            dirty = true;
            if (fastTimer != null) fastTimer.Enabled = cfg.Rainbow;
            if (!applying && selectedKey != null)
            {
                selectedKey = null;
                libGrid.SelectedKey = savedGrid.SelectedKey = null;
                libGrid.Invalidate();
                savedGrid.Invalidate();
            }
            UpdateOverlay(true);
            UpdateUi();
        }

        void UpdateUi()
        {
            preview.Invalidate();
            power.Invalidate();
            bool[] on = { cfg.Inner, cfg.Outer, cfg.Dot, cfg.Circle, cfg.Outline, true };
            for (int i = 0; i < elemCards.Length; i++)
            {
                elemCards[i].StatusOn = on[i];
                elemCards[i].Sub = i < 5 ? (on[i] ? "On" : "Off") : (cfg.Rainbow ? "Rainbow" : "#" + cfg.MainColor.ToString("X6"));
                elemCards[i].Invalidate();
            }
            string msg = KeyName(cfg.ToggleKey) + "  =  Show / hide crosshair\n" + KeyName(cfg.MenuKey) + "  =  Open / hide this window\n\n" +
                         "Valorant: set Display Mode to Windowed Fullscreen.";
            string parity = ParityWarning();
            if (parity != null) msg = parity + "\n\n" + msg;
            if (!cfg.Visible) msg = "Crosshair is hidden. Press " + KeyName(cfg.ToggleKey) + " to show it.\n\n" + msg;
            if (hotkeyFail) msg += "\n\nNote: another app is using a hotkey. Pick a different key in Settings.";
            hint.Text = msg;
            if (trayToggle != null) trayToggle.Checked = cfg.Visible;
        }

        // Even sizes are centred on the line between pixels, odd sizes on a pixel, so mixing them
        // puts parts half a pixel apart (the game does the same). Tell the user which values to change.
        string ParityWarning()
        {
            var parts = new List<string>();
            bool hasOdd = false, hasEven = false;
            Action<string, int> add = (name, v) =>
            {
                if (v <= 0) return;
                parts.Add(name + " " + v);
                if (v % 2 == 1) hasOdd = true; else hasEven = true;
            };
            if (cfg.Inner) add("inner", cfg.InnerThickness);
            if (cfg.Outer) add("outer", cfg.OuterThickness);
            if (cfg.Dot) add("dot", cfg.DotSize);
            if (!(hasOdd && hasEven)) return null;
            return "Off-center by half a pixel: sizes mix odd and even (" + string.Join(", ", parts.ToArray()) +
                   "). Use all even (exact center) or all odd.";
        }

        void OnDisplayChanged(object sender, EventArgs e) { UpdateOverlay(true); }

        void SlowTick(object sender, EventArgs e)
        {
            slowTicks++;
            UpdateOverlay(false);
            // entering the game with the crosshair switched off: say so once per run
            if (!cfg.Visible && !hiddenNoticeShown && slowTicks % 4 == 0 && IsGameForeground() && tray != null)
            {
                hiddenNoticeShown = true;
                tray.ShowBalloonTip(4000, AppInfo.Name, "The crosshair is hidden. Press " + KeyName(cfg.ToggleKey) + " to show it.", ToolTipIcon.Info);
            }
            if (overlay.Visible && slowTicks % 4 == 0) overlay.BringToTop();
            if (dirty && slowTicks % 8 == 0) SaveCurrent();
        }

        int CurrentRgb() { return cfg.Rainbow ? HsvToRgb(hue) : cfg.MainColor; }

        static int HsvToRgb(double h)
        {
            double x = 1 - Math.Abs((h / 60.0) % 2 - 1);
            double r = 0, g = 0, b = 0;
            if (h < 60) { r = 1; g = x; } else if (h < 120) { r = x; g = 1; } else if (h < 180) { g = 1; b = x; }
            else if (h < 240) { g = x; b = 1; } else if (h < 300) { r = x; b = 1; } else { r = 1; b = x; }
            return ((int)(r * 255) << 16) | ((int)(g * 255) << 8) | (int)(b * 255);
        }

        bool IsGameForeground()
        {
            IntPtr h = Native.GetForegroundWindow();
            uint pid;
            Native.GetWindowThreadProcessId(h, out pid);
            // 1) the game's window: Unreal Engine window class with "VALORANT" in the title.
            //    This only reads the window itself, so the anti-cheat can't block it. Cheap, so checked every time.
            var cls = new StringBuilder(64);
            var title = new StringBuilder(128);
            Native.GetClassName(h, cls, cls.Capacity);
            Native.GetWindowText(h, title, title.Capacity);
            if (cls.ToString() == "UnrealWindow" && title.ToString().IndexOf("VALORANT", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            // 2) fallback: the process name, read from the system process list (cached per process)
            if (pid == lastPid) return lastIsGame;
            lastPid = pid;
            lastIsGame = false;
            try
            {
                foreach (Process p in Process.GetProcessesByName("VALORANT-Win64-Shipping"))
                {
                    if (p.Id == pid) lastIsGame = true;
                    p.Dispose();
                }
                if (!lastIsGame)
                    using (Process p = Process.GetProcessById((int)pid))
                        lastIsGame = p.ProcessName.StartsWith("VALORANT", StringComparison.OrdinalIgnoreCase);
            }
            catch { }
            return lastIsGame;
        }

        void UpdateOverlay(bool force)
        {
            if (overlay == null) return;
            // shown whenever it is switched on, on top of any game or window
            bool show = cfg.Visible;
            if (!show)
            {
                if (overlay.Visible) overlay.Hide();
                return;
            }
            if (!overlay.Visible) { overlay.Show(); force = true; }
            if (force) overlay.Render(cfg, CurrentRgb());
        }

        void ToggleVisible()
        {
            cfg.Visible = !cfg.Visible;
            RefreshControls();
            Changed();
        }

        void ShowSettings()
        {
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        void HideToTray()
        {
            Hide();
            if (!balloonShown)
            {
                balloonShown = true;
                tray.ShowBalloonTip(3000, AppInfo.Name,
                    "Still running in the tray. Press " + KeyName(cfg.MenuKey) + " or double-click the icon to open it.", ToolTipIcon.Info);
            }
        }

        static string KeyName(int k) { return ((Keys)k).ToString(); }

        void RegisterHotkeys()
        {
            if (!IsHandleCreated) return;
            Native.UnregisterHotKey(Handle, 1);
            Native.UnregisterHotKey(Handle, 2);
            const uint MOD_NOREPEAT = 0x4000;
            bool ok1 = Native.RegisterHotKey(Handle, 1, MOD_NOREPEAT, (uint)cfg.ToggleKey);
            bool ok2 = cfg.MenuKey == cfg.ToggleKey || Native.RegisterHotKey(Handle, 2, MOD_NOREPEAT, (uint)cfg.MenuKey);
            hotkeyFail = !(ok1 && ok2);
            if (hint != null) UpdateUi();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            T.StyleTitleBar(Handle);
            RegisterHotkeys();
        }

        static readonly int ShowMsg = (int)Native.RegisterWindowMessage(AppInfo.ShowMessageName);

        // Started with --tray (at Windows startup): create the window (needed for hotkeys) but keep it hidden.
        public bool StartHidden;
        protected override void SetVisibleCore(bool value)
        {
            if (StartHidden)
            {
                StartHidden = false;
                if (!IsHandleCreated) CreateHandle();
                value = false;
            }
            base.SetVisibleCore(value);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == ShowMsg && ShowMsg != 0) { ShowSettings(); return; }
            if (m.Msg == 0x0312)
            {
                int id = m.WParam.ToInt32();
                if (id == 1) ToggleVisible();
                else if (id == 2)
                {
                    if (Visible && WindowState != FormWindowState.Minimized) Hide(); else ShowSettings();
                }
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Cleanup();
            base.OnFormClosed(e);
        }

        void ExitApp()
        {
            exiting = true;
            Cleanup();
            Application.Exit();
        }

        void Cleanup()
        {
            if (cleaned) return;
            cleaned = true;
            SaveCurrent();
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
            slowTimer.Stop();
            fastTimer.Stop();
            updateTimer.Stop();
            if (IsHandleCreated)
            {
                Native.UnregisterHotKey(Handle, 1);
                Native.UnregisterHotKey(Handle, 2);
            }
            tray.Visible = false;
            tray.Dispose();
            overlay.Close();
        }

        // ================= storage =================

        static Settings LoadCurrent()
        {
            Settings s = new Settings();
            try { if (File.Exists(CurrentFile)) s = Settings.Parse(File.ReadAllText(CurrentFile, Encoding.UTF8)); }
            catch { }
            s.OnlyValorant = false; // option removed in 1.2.1; older settings may still have it on
            return s;
        }

        void SaveCurrent()
        {
            dirty = false;
            if (!WriteLinesSafe(CurrentFile, cfg.Serialize('\n').TrimEnd('\n').Split('\n'), "crosshair settings")) dirty = true;
        }

        void ApplyProfile(Settings p)
        {
            p.Visible = cfg.Visible;
            p.OnlyValorant = cfg.OnlyValorant;
            p.Monitor = cfg.Monitor;
            p.OffsetX = cfg.OffsetX;
            p.OffsetY = cfg.OffsetY;
            p.ToggleKey = cfg.ToggleKey;
            p.MenuKey = cfg.MenuKey;
            p.EvenLock = cfg.EvenLock;
            p.LightTheme = cfg.LightTheme;
            p.ViewBg = cfg.ViewBg;
            cfg = p;
            RefreshControls();
            Changed();
        }

        // name, description, Thai name from the earlier version (so old likes still match), settings
        static Preset P(string name, string desc, string oldThaiName, Settings s)
        {
            var p = new Preset(name, desc, s);
            p.LegacyKey = "app:" + oldThaiName;
            return p;
        }

        static List<Preset> Presets()
        {
            var l = new List<Preset>();
            l.Add(P("Default", "Classic Valorant style", "ค่าเริ่มต้น", new Settings()));

            var a = new Settings(); a.Inner = false; a.Outer = false; a.Dot = true; a.DotSize = 2; a.MainColor = 0xFFFFFF; a.OutlineOpacity = 100;
            l.Add(P("Small Dot", "Small white dot, black outline", "จุดเล็ก", a));

            a = new Settings(); a.Inner = false; a.Outer = false; a.Dot = true; a.DotRound = true; a.DotSize = 6; a.MainColor = 0x00FFFF; a.OutlineOpacity = 80;
            l.Add(P("Round Dot", "Big cyan round dot", "จุดกลม", a));

            a = new Settings(); a.Outer = false; a.InnerLength = 4; a.InnerGap = 2; a.InnerOpacity = 100; a.OutlineOpacity = 100;
            l.Add(P("Small Cross", "Small and sharp", "กากบาทเล็ก", a));

            a = new Settings(); a.Outer = false; a.InnerLength = 4; a.InnerGap = 0; a.InnerOpacity = 100; a.MainColor = 0x00FFFF;
            l.Add(P("Tight Plus", "No gap in the middle", "บวกชิด", a));

            a = new Settings(); a.Outer = false; a.TStyle = true; a.InnerLength = 5; a.InnerOpacity = 100; a.Dot = true; a.DotSize = 2;
            l.Add(P("T-Style", "No top line", "T-Style", a));

            a = new Settings(); a.Inner = false; a.Outer = false; a.Circle = true; a.CircleRadius = 10; a.Dot = true; a.DotSize = 2; a.MainColor = 0xFFFF00;
            l.Add(P("Circle + Dot", "Good for shotguns", "วงกลม + จุด", a));

            a = new Settings(); a.Outer = false; a.Rotation = 45; a.InnerLength = 6; a.InnerGap = 4; a.InnerOpacity = 100; a.MainColor = 0xFF00FF;
            l.Add(P("X Cross", "Rotated 45°", "กากบาท X", a));

            a = new Settings(); a.Outer = false; a.InnerLength = 12; a.InnerThickness = 1; a.InnerGap = 5; a.InnerOpacity = 100; a.Dot = true; a.DotSize = 1;
            l.Add(P("Long Thin", "Thin lines, wide gap", "เส้นยาวบาง", a));

            a = new Settings(); a.Outer = false; a.InnerLength = 2; a.InnerGap = 1; a.InnerOpacity = 100; a.MainColor = 0xDFFF00; a.OutlineOpacity = 100;
            l.Add(P("Precise", "Tiny, for head taps", "แม่นยำ", a));

            a = new Settings(); a.Outer = false; a.InnerLength = 20; a.InnerThickness = 1; a.InnerGap = 8; a.InnerOpacity = 100; a.Dot = true; a.DotSize = 2; a.MainColor = 0xFF0000; a.OutlineOpacity = 80;
            l.Add(P("Sniper", "Long lines + center dot", "สไนเปอร์", a));

            a = new Settings(); a.Outer = false; a.Circle = true; a.CircleRadius = 24; a.CircleOpacity = 70; a.InnerLength = 3; a.InnerThickness = 1; a.InnerGap = 2; a.InnerOpacity = 100; a.MainColor = 0x00FFFF;
            l.Add(P("Wide Circle", "Big circle + small cross", "วงกว้าง", a));

            a = new Settings(); a.Outer = false; a.InnerLength = 3; a.InnerThickness = 4; a.InnerGap = 3; a.InnerOpacity = 100; a.MainColor = 0xFF8000;
            l.Add(P("Thick Block", "Short, thick, easy to see", "บล็อกหนา", a));

            a = new Settings(); a.InnerLength = 4; a.InnerOpacity = 100; a.OuterLength = 4; a.OuterGap = 12; a.OuterOpacity = 100; a.MainColor = 0x7FFF00;
            l.Add(P("Double", "Inner + outer lines", "สองชั้น", a));

            a = new Settings(); a.Outer = false; a.Rainbow = true; a.InnerLength = 5; a.InnerOpacity = 100; a.Dot = true; a.DotSize = 2; a.MainColor = 0xFF00FF;
            l.Add(P("Rainbow", "Cycles through colors", "สีรุ้ง", a));

            a = new Settings(); a.Outer = false; a.InnerLength = 5; a.InnerOpacity = 100; a.MainColor = 0xFFFFFF; a.OutlineThickness = 2; a.OutlineOpacity = 100;
            l.Add(P("Heavy Outline", "White with a thick outline", "ขอบหนา", a));

            a = new Settings(); a.Outer = false; a.Circle = true; a.CircleRadius = 12; a.Rotation = 45; a.InnerLength = 5; a.InnerGap = 4; a.InnerOpacity = 100;
            l.Add(P("Circle X", "Circle + tilted cross", "วง X", a));

            a = new Settings(); a.Outer = false; a.Outline = false; a.InnerLength = 3; a.InnerThickness = 1; a.InnerGap = 3; a.InnerOpacity = 100; a.MainColor = 0xFFFFFF;
            l.Add(P("Minimal", "Thin lines, no outline", "มินิมอล", a));
            return l;
        }

        static Icon MakeIcon()
        {
            // the multi-size app icon (built from Logo.cs by build.ps1) is embedded as "app.ico"
            try
            {
                using (Stream s = typeof(MainForm).Assembly.GetManifestResourceStream("app.ico"))
                    if (s != null) return new Icon(s, SystemInformation.IconSize);
            }
            catch { }
            using (Bitmap bmp = Logo.Render(32, true)) return Icon.FromHandle(bmp.GetHicon());
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool tray = Array.IndexOf(args, "--tray") >= 0;
            bool created;
            using (var mutex = new System.Threading.Mutex(true, "CrosshairOverlay_SingleInstance", out created))
            {
                if (!created)
                {
                    // already running (maybe hidden in the tray): ask that copy to show its window
                    if (!tray) Native.PostMessage(new IntPtr(0xFFFF), Native.RegisterWindowMessage(AppInfo.ShowMessageName), IntPtr.Zero, IntPtr.Zero);
                    return;
                }
                try { Native.SetProcessDPIAware(); } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                float scale = 1f;
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
                T.Light = MainForm.PeekLightTheme();
                T.Init(scale);
                Application.Run(new MainForm { StartHidden = tray });
            }
        }
    }
}
