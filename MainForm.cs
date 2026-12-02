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
        static readonly int[] MainSwatches = { 0xFFFFFF, 0x00FF00, 0x7FFF00, 0xDFFF00, 0xFFFF00, 0x00FFFF, 0xFF00FF, 0xFF0000, 0xFF8000, 0x3B82F6 };
        static readonly int[] OutlineSwatches = { 0x000000, 0x1F2937, 0x4B5563, 0xFFFFFF, 0x7F1D1D, 0x1E3A8A };
        const int WinW = 1140, WinH = 736;
        const int SideW = 228, RightW = 344;
        const int ContentW = 510;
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
        ThemeSwitch themeSwitch;
        ShortcutCard shortcuts;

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

        string selectedKey, selectedName, selectedCode;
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
            ClientSize = new Size(D(WinW), D(WinH));
            cfg = LoadCurrent();
            Icon = MakeIcon();

            var content = new SurfacePanel(Surface.Main) { Dock = DockStyle.Fill };
            var right = new SurfacePanel(Surface.Side) { Dock = DockStyle.Right, Width = D(RightW) };
            var side = new SurfacePanel(Surface.Side) { Dock = DockStyle.Left, Width = D(SideW) };
            var lineR = new DividerLine(false) { Dock = DockStyle.Right, Width = Math.Max(1, D(1)) };
            var lineL = new DividerLine(false) { Dock = DockStyle.Left, Width = Math.Max(1, D(1)) };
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
            if (manual) SetUpdateStatus("Checking for updates...");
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
                        else if (manual) SetUpdateStatus(error != null ? "Couldn't check: " + error : "You're up to date (v" + AppInfo.Version + ").");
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
            SetUpdateStatus("Version " + info.Version + " is available — press \"Update to " + info.Version + "\" at the top right.");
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
            side.Controls.Add(new LogoBox { Bounds = new Rectangle(D(18), D(20), D(SideW - 32), D(42)) });
            side.Controls.Add(new DividerLine(true) { Bounds = new Rectangle(D(18), D(74), D(SideW - 36), Math.Max(1, D(1))) });
            var navLabel = new SectionLabel("WORKSPACE") { Bounds = new Rectangle(D(20), D(88), D(SideW - 40), D(18)) };
            navLabel.SetRole(Surface.Side);
            side.Controls.Add(navLabel);

            IconKind[] navIcons = { IconKind.Library, IconKind.Saved, IconKind.Editor, IconKind.Settings };
            string[] navLabels = { "Library", "Saved", "Editor", "Settings" };
            navs = new NavItem[navLabels.Length];
            for (int i = 0; i < navs.Length; i++)
            {
                var n = new NavItem(navIcons[i], navLabels[i]) { Bounds = new Rectangle(D(12), D(114) + i * D(46), D(SideW - 24), D(42)) };
                int idx = i;
                n.Click += delegate { SelectPage(idx); };
                navs[i] = n;
                side.Controls.Add(n);
            }

            side.Controls.Add(new DividerLine(true) { Bounds = new Rectangle(D(18), D(WinH - 160), D(SideW - 36), Math.Max(1, D(1))) });

            themeSwitch = new ThemeSwitch { Bounds = new Rectangle(D(14), D(WinH - 148), D(SideW - 28), D(36)) };
            themeSwitch.Changed = light =>
            {
                cfg.LightTheme = light;
                ApplyThemeNow();
                RefreshControls();
                dirty = true;
            };
            side.Controls.Add(themeSwitch);

            power = new PowerToggle { Bounds = new Rectangle(D(14), D(WinH - 102), D(SideW - 28), D(88)) };
            power.IsOn = () => cfg.Visible;
            power.KeyHint = () => KeyName(cfg.ToggleKey);
            power.Click += delegate { ToggleVisible(); };
            side.Controls.Add(power);
        }

        void BuildRight(Panel right)
        {
            int x = D(18), w = D(RightW - 36);
            var hdr = new SectionLabel("LIVE PREVIEW") { Bounds = new Rectangle(x, D(22), D(130), D(20)) };
            hdr.SetRole(Surface.Side);
            right.Controls.Add(hdr);

            // only shown when a newer version exists on GitHub
            updateBtn = new ButtonX("Update", IconKind.Update, true) { Visible = false, Bounds = new Rectangle(x + w - D(172), D(15), D(172), D(34)) };
            updateBtn.SetRole(Surface.Side);
            updateBtn.Click += delegate { StartUpdate(); };
            right.Controls.Add(updateBtn);
            updateBtn.BringToFront();

            preview = new PreviewBox { Bounds = new Rectangle(x, D(52), w, w) };
            preview.Cfg = () => cfg;
            preview.Rgb = CurrentRgb;
            preview.Label = () => !string.IsNullOrEmpty(selectedName) ? selectedName : "Custom";
            right.Controls.Add(preview);

            // background behind every crosshair preview (this panel, Library/Saved cards, Editor cards)
            var seg = new Segment(new[] { "Dark", "Light", "Wall" })
            {
                Dots = new[] { T.Rgb(0x1f2530), T.Rgb(0xdce2ec), T.Rgb(0xc4b49c) },
                Bounds = new Rectangle(x, D(52) + w + D(10), w, D(36))
            };
            seg.SetRole(Surface.Side);
            seg.Index = Math.Max(0, Math.Min(2, cfg.ViewBg));
            preview.Bg = seg.Index;
            seg.Changed = i => { cfg.ViewBg = i; dirty = true; ApplyViewBg(); };
            right.Controls.Add(seg);

            var zoom = new SliderRow("Zoom", 1, 10)
            {
                LabelW = D(48),
                Unit = "×",
                Bounds = new Rectangle(x, D(52) + w + D(54), w, D(34))
            };
            zoom.SetRole(Surface.Side);
            zoom.Value = preview.Zoom;
            zoom.Changed = v => { preview.Zoom = v; preview.Invalidate(); };
            preview.ZoomChanged = () => zoom.Value = preview.Zoom;
            right.Controls.Add(zoom);

            var copyVal = new ButtonX("Copy Valorant code", IconKind.Copy, false) { Bounds = new Rectangle(x, D(52) + w + D(96), w, D(38)) };
            copyVal.SetRole(Surface.Side);
            copyVal.Click += delegate { CopyCode(copyVal, "Copy Valorant code"); };
            right.Controls.Add(copyVal);

            int scY = D(52) + w + D(144);
            int hideY = D(WinH - 56);
            shortcuts = new ShortcutCard { Bounds = new Rectangle(x, scY, w, hideY - scY - D(10)) };
            right.Controls.Add(shortcuts);

            var hide = new ButtonX("Minimize to tray", IconKind.Tray, false) { Bounds = new Rectangle(x, hideY, w, D(40)) };
            hide.SetRole(Surface.Side);
            hide.Click += delegate { HideToTray(); };
            right.Controls.Add(hide);
        }

        Stacker NewPage(Panel content, string title, string sub, out Panel page, int headerW)
        {
            var pg = new SurfacePanel(Surface.Main) { Dock = DockStyle.Fill, AutoScroll = true, Visible = false };
            pg.HandleCreated += delegate { T.SetWindowTheme(pg.Handle, T.ScrollTheme, null); };
            content.Controls.Add(pg);
            page = pg;
            var st = new Stacker(pg, D(26), D(22), D(ContentW));
            var hdr = new PageHeader(title, sub);
            hdr.SetBounds(st.X, st.Y, D(headerW), D(58));
            pg.Controls.Add(hdr);
            st.Gap(D(58) + D(14));
            return st;
        }

        Stacker NewPage(Panel content, string title, string sub, out Panel page)
        {
            return NewPage(content, title, sub, out page, ContentW);
        }

        static void EndPage(Stacker st) { st.Add(new SurfacePanel(Surface.Main), D(22), 0); }

        void Section(Stacker st, string text) { st.Gap(D(8)); st.Add(new SectionLabel(text), D(20), D(6)); }

        // Builds an elevated GroupCard on a Stacker and invokes `build` with an inner card-role Stacker.
        GroupCard AddCard(Stacker st, Action<Stacker, GroupCard> build, int bottomGap)
        {
            var card = new GroupCard { Width = D(ContentW) };
            var inner = new Stacker(card, D(14), D(8), D(ContentW - 28), Surface.Card);
            build(inner, card);
            card.Height = inner.Y + D(10);
            st.Add(card, card.Height, bottomGap);
            return card;
        }

        static void CardDivider(Stacker inner, GroupCard card)
        {
            card.Dividers.Add(inner.Y + T.D(2));
            inner.Gap(T.D(6));
        }

        void BuildPages(Panel content)
        {
            pages = new Panel[4];
            BuildLibraryPage(content);
            BuildSavedPage(content);
            BuildEditorPage(content);
            BuildSettingsPage(content);
        }

        // ---------- Library ----------

        static readonly string[] LibCategories = { "Featured", "Pro Roster", "Originals", "Aim Styles", "Fun & Meme" };

        PresetGrid MakeGrid(Panel page, Stacker st)
        {
            var g = new PresetGrid();
            g.SetBounds(st.X, st.Y, D(ContentW) + D(14), D(WinH) - st.Y - D(14));
            page.Controls.Add(g);
            g.Picked = PickPreset;
            g.Copied = CopyPresetCode;
            return g;
        }

        void BuildLibraryPage(Panel content)
        {
            Panel page;
            Stacker st = NewPage(content, "Library", "Curated pro presets, Studio Originals & fun crosshairs. Click copy for Valorant code.", out page);
            page.AutoScroll = false;
            pages[PageLibrary] = page;

            libChips = st.Add(new ChipBar(LibCategories), D(34), D(10));
            libChips.Changed = i => FilterLibrary(false);
            libSearch = st.Add(new TextField("Search pro players or styles, e.g. TenZ, Primmie, Shuriken") { LeadingIcon = IconKind.Search }, D(40), D(8));
            libSearch.Box.TextChanged += delegate { FilterLibrary(false); };
            libCount = st.Add(new TextLabel(), D(20), D(8));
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
            foreach (Preset p in allPresets)
            {
                if (cat == 1 && !p.HasTag("pro")) continue;
                if (cat == 2 && !p.HasTag("original")) continue;
                if (cat == 3 && !p.HasTag("style")) continue;
                if (cat == 4 && !p.HasTag("fun")) continue;
                if (q.Length > 0 && p.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 && p.Desc.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                list.Add(p);
            }
            libGrid.ShowRank = cat == 0;
            libGrid.SetItems(list, keepScroll);
            UpdateCounts();
        }

        // ---------- Saved ----------

        static readonly string[] SavedCategories = { "All", "My designs", "Liked" };

        void BuildSavedPage(Panel content)
        {
            Panel page;
            Stacker st = NewPage(content, "Saved", "Your own designs and favorite crosshairs, all in one place.", out page);
            page.AutoScroll = false;
            pages[PageSaved] = page;

            codeField = st.Place(new TextField("Paste a code: Valorant (0;P;...) or this app (CH1:...)") { LeadingIcon = IconKind.Paste }, 0, D(ContentW - 116), D(40));
            var import = st.Place(new ButtonX("Import", IconKind.Import, true), D(ContentW - 106), D(106), D(40));
            import.Click += delegate { ImportCode(import); };
            codeField.Box.KeyDown += (o, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; ImportCode(import); } };
            st.Gap(D(52));

            savedChips = st.Add(new ChipBar(SavedCategories) { HeartIndex = 2 }, D(34), D(10));
            savedChips.Changed = i => FilterSaved(false);
            savedCount = st.Add(new TextLabel(), D(20), D(8));
            savedGrid = MakeGrid(page, st);
            savedGrid.EmptyIcon = IconKind.Saved;
            savedGrid.IsOwned = p => p.Key.StartsWith("my:");
            savedGrid.IsFav = p => favs.Contains(p.Key);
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
                ? "No custom designs yet.\nCraft one in Editor and press Save."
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
                string[] labels = { "curated crosshairs", "pro player crosshairs", "Studio Original designs", "aim-style presets", "fun & meme crosshairs" };
                string what = libChips.Index >= 0 && libChips.Index < labels.Length ? labels[libChips.Index] : "crosshairs";
                libCount.Text = libGrid.Items.Count + " " + what;
            }
            int liked = 0;
            foreach (Preset p in allPresets) if (favs.Contains(p.Key)) liked++;
            if (savedCount != null)
            {
                savedCount.Text = mine.Count + " my designs  ·  " + liked + " liked";
            }
            if (navs != null)
            {
                navs[PageLibrary].Badge = allPresets != null ? allPresets.Count.ToString() : "";
                int totalSaved = mine.Count + liked;
                navs[PageSaved].Badge = totalSaved > 0 ? totalSaved.ToString() : "";
                navs[PageLibrary].Invalidate();
                navs[PageSaved].Invalidate();
            }
        }

        void PickPreset(Preset p)
        {
            applying = true;
            ApplyProfile(p.S.Clone());
            applying = false;
            selectedKey = p.Key;
            selectedName = p.Name;
            selectedCode = !string.IsNullOrEmpty(p.Code) ? p.Code : ValorantCode.Format(p.S);
            libGrid.SelectedKey = savedGrid.SelectedKey = p.Key;
            libGrid.Invalidate();
            savedGrid.Invalidate();
            preview.Invalidate();
        }

        void CopyPresetCode(Preset p)
        {
            string code = !string.IsNullOrEmpty(p.Code) ? p.Code : ValorantCode.Format(p.S);
            try { Clipboard.SetText(code); } catch { }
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
            Flash(btn, "Added!", "Import");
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
            selectedName = p.Name;
            libGrid.SelectedKey = savedGrid.SelectedKey = p.Key;
            FilterSaved(true);
            preview.Invalidate();
            Flash(btn, mine.Count > before ? "Saved!" : "Already saved", "Save");
        }

        void CopyCode(ButtonX btn, string normalLabel)
        {
            string code = !string.IsNullOrEmpty(selectedCode) ? selectedCode : ValorantCode.Format(cfg);
            string okText = normalLabel.Length > 12 ? "Copied Valorant code!" : "Copied!";
            try { Clipboard.SetText(code); Flash(btn, okText, normalLabel); }
            catch { Flash(btn, "Copy failed", normalLabel); }
        }

        void CopyCode(ButtonX btn) { CopyCode(btn, "Copy code"); }

        // ---------- data loading / migration ----------

        void LoadData()
        {
            builtIn = Presets();
            community = LoadCommunityPresets();
            // Featured order: a balanced showcase of top Originals, Pro Legends, Aim Styles, and Fun & Meme
            allPresets = new List<Preset>();
            int origLead = 6;
            for (int i = 0; i < builtIn.Count && i < origLead; i++) allPresets.Add(builtIn[i]);
            allPresets.AddRange(community);
            for (int i = origLead; i < builtIn.Count; i++) allPresets.Add(builtIn[i]);
            LoadFavs();
            LoadMine();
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
                        string[] tags = f[1].Length > 0 ? f[1].Split(',') : new string[] { "pro" };
                        string nm = f[0].Trim();
                        string desc = f.Length > 4 && f[4].Trim().Length > 0 ? f[4].Trim() : "Pro Player";
                        var p = new Preset(nm, desc, st)
                        {
                            Tags = tags,
                            Rank = rank,
                            Code = f[2],
                            Badge = "PRO",
                            BadgeRgb = 0xf59e0b
                        };
                        p.Key = f.Length > 3 && f[3].Trim().Length > 0 ? f[3].Trim() : "pro:" + nm.ToLowerInvariant();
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

            bool changed = false;
            foreach (string k in new List<string>(favs))
            {
                Preset hit = null;
                if (k.StartsWith("my:"))
                {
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
                    const string oldPrefix = "เป้าของฉัน ";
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
            saveErrorShown = true;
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
            Stacker st = NewPage(content, "Editor", "Select a layer to fine-tune every pixel.", out page, ContentW - 266);
            pages[PageEditor] = page;

            var save = new ButtonX("Save", IconKind.Save, true);
            save.SetBounds(st.X + D(ContentW) - D(128), D(28), D(128), D(38));
            save.Click += delegate { SaveDesign(save); };
            var copy = new ButtonX("Copy code", IconKind.Copy, false);
            copy.SetBounds(st.X + D(ContentW) - D(128) - D(10) - D(118), D(28), D(118), D(38));
            copy.Click += delegate { CopyCode(copy); };
            page.Controls.Add(save);
            page.Controls.Add(copy);

            string[] names = { "Inner", "Outer", "Dot", "Circle", "Outline", "Color" };
            int n = names.Length, gap = D(10), cols = 3;
            int cw = (D(ContentW) - gap * (cols - 1)) / cols, ch = D(68);
            elemCards = new ThumbCard[n];
            elemPanels = new Panel[n];
            for (int i = 0; i < n; i++)
            {
                int k = i;
                var c = new ThumbCard(names[i]) { Horizontal = true, ShowStatus = k < 5, ShowSwatch = k == 5 };
                c.Shape = () => ElemShape(k);
                c.Rgb = CurrentRgb;
                c.Click += delegate { SelectElem(k); };
                c.SetBounds(st.X + (i % cols) * (cw + gap), st.Y + (i / cols) * (ch + gap), cw, ch);
                page.Controls.Add(c);
                elemCards[i] = c;
            }
            st.Gap(2 * ch + gap + D(18));
            int top = st.Y;

            BuildElemCard(page, 0, top, "INNER LINES", (s, card) =>
            {
                Toggle(s, "Show inner lines", () => cfg.Inner, v => cfg.Inner = v);
                CardDivider(s, card);
                Slider(s, "Length", 0, 50, () => cfg.InnerLength, v => cfg.InnerLength = v, "");
                Slider(s, "Thickness", 1, 20, () => cfg.InnerThickness, v => cfg.InnerThickness = v, "").Step = EvenStep;
                EvenToggle(s);
                Slider(s, "Gap from center", 0, 50, () => cfg.InnerGap, v => cfg.InnerGap = v, "");
                Slider(s, "Opacity", 0, 100, () => cfg.InnerOpacity, v => cfg.InnerOpacity = v, "%");
                CardDivider(s, card);
                Toggle(s, "Separate vertical length", () => cfg.InnerSplit, v => cfg.InnerSplit = v);
                Slider(s, "Vertical length", 0, 50, () => cfg.InnerLengthV, v => cfg.InnerLengthV = v, "");
                CardDivider(s, card);
                Toggle(s, "T-Style (no top line)", () => cfg.TStyle, v => cfg.TStyle = v);
            });

            BuildElemCard(page, 1, top, "OUTER LINES", (s, card) =>
            {
                Toggle(s, "Show outer lines", () => cfg.Outer, v => cfg.Outer = v);
                CardDivider(s, card);
                Slider(s, "Length", 0, 50, () => cfg.OuterLength, v => cfg.OuterLength = v, "");
                Slider(s, "Thickness", 1, 20, () => cfg.OuterThickness, v => cfg.OuterThickness = v, "").Step = EvenStep;
                EvenToggle(s);
                Slider(s, "Gap from center", 0, 80, () => cfg.OuterGap, v => cfg.OuterGap = v, "");
                Slider(s, "Opacity", 0, 100, () => cfg.OuterOpacity, v => cfg.OuterOpacity = v, "%");
                CardDivider(s, card);
                Toggle(s, "Separate vertical length", () => cfg.OuterSplit, v => cfg.OuterSplit = v);
                Slider(s, "Vertical length", 0, 50, () => cfg.OuterLengthV, v => cfg.OuterLengthV = v, "");
            });

            BuildElemCard(page, 2, top, "CENTER DOT", (s, card) =>
            {
                Toggle(s, "Show center dot", () => cfg.Dot, v => cfg.Dot = v);
                CardDivider(s, card);
                Slider(s, "Size", 1, 20, () => cfg.DotSize, v => cfg.DotSize = v, "").Step = EvenStep;
                EvenToggle(s);
                Slider(s, "Opacity", 0, 100, () => cfg.DotOpacity, v => cfg.DotOpacity = v, "%");
                CardDivider(s, card);
                Toggle(s, "Round dot", () => cfg.DotRound, v => cfg.DotRound = v);
            });

            BuildElemCard(page, 3, top, "CIRCLE", (s, card) =>
            {
                Toggle(s, "Show circle", () => cfg.Circle, v => cfg.Circle = v);
                CardDivider(s, card);
                Slider(s, "Radius", 2, 100, () => cfg.CircleRadius, v => cfg.CircleRadius = v, "");
                Slider(s, "Line thickness", 1, 10, () => cfg.CircleThickness, v => cfg.CircleThickness = v, "");
                Slider(s, "Opacity", 0, 100, () => cfg.CircleOpacity, v => cfg.CircleOpacity = v, "%");
            });

            BuildElemCard(page, 4, top, "OUTLINE", (s, card) =>
            {
                Toggle(s, "Show outline", () => cfg.Outline, v => cfg.Outline = v);
                CardDivider(s, card);
                Slider(s, "Thickness", 1, 6, () => cfg.OutlineThickness, v => cfg.OutlineThickness = v, "");
                Slider(s, "Opacity", 0, 100, () => cfg.OutlineOpacity, v => cfg.OutlineOpacity = v, "%");
                CardDivider(s, card);
                ColorPick(s, "Outline color", OutlineSwatches, () => cfg.OutlineColor, v => cfg.OutlineColor = v);
            });

            BuildElemCard(page, 5, top, "COLOR & EFFECTS", (s, card) =>
            {
                ColorPick(s, "Main color", MainSwatches, () => cfg.MainColor, v => cfg.MainColor = v);
                CardDivider(s, card);
                Toggle(s, "Rainbow mode (RGB)", () => cfg.Rainbow, v => cfg.Rainbow = v);
                Slider(s, "Rainbow speed", 1, 20, () => cfg.RainbowSpeed, v => cfg.RainbowSpeed = v, "");
                CardDivider(s, card);
                Slider(s, "Rotation", 0, 90, () => cfg.Rotation, v => cfg.Rotation = v, "°");
            });

            SelectElem(0);
        }

        void BuildElemCard(Panel page, int k, int top, string title, Action<Stacker, GroupCard> build)
        {
            var host = new SurfacePanel(Surface.Main) { Visible = false };
            host.SetBounds(D(26), top, D(ContentW), D(100));
            page.Controls.Add(host);
            elemPanels[k] = host;

            var outer = new Stacker(host, 0, 0, D(ContentW));
            outer.Add(new SectionLabel(title), D(20), D(8));
            AddCard(outer, build, D(20));
            host.Height = outer.Y;
        }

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
            Stacker st = NewPage(content, "Settings", "Everything updates live and saves automatically.", out page);
            pages[PageSettings] = page;

            string[] monitors = new string[Screen.AllScreens.Length];
            for (int i = 0; i < monitors.Length; i++)
            {
                Screen s = Screen.AllScreens[i];
                monitors[i] = "Monitor " + (i + 1) + "  (" + s.Bounds.Width + "×" + s.Bounds.Height + ")" + (s.Primary ? " · Primary" : "");
            }

            Section(st, "APPEARANCE");
            AddCard(st, (c, card) =>
            {
                Choice(c, "Theme", new[] { "Light · White & Orange", "Dark · Carbon & Teal" }, () => cfg.LightTheme ? 0 : 1,
                    v => { cfg.LightTheme = v == 0; ApplyThemeNow(); });
            }, D(12));

            Section(st, "DISPLAY & POSITION");
            AddCard(st, (c, card) =>
            {
                Toggle(c, "Show crosshair overlay", () => cfg.Visible, v => cfg.Visible = v);
                CardDivider(c, card);
                Choice(c, "Target monitor", monitors, () => cfg.Monitor, v => cfg.Monitor = v);
                CardDivider(c, card);
                Slider(c, "Horizontal offset (X)", -300, 300, () => cfg.OffsetX, v => cfg.OffsetX = v, "");
                Slider(c, "Vertical offset (Y)", -300, 300, () => cfg.OffsetY, v => cfg.OffsetY = v, "");
                c.Gap(D(6));
                var center = c.Place(new ButtonX("Re-center (0, 0)", IconKind.Recenter, false), D(4), D(168), D(36));
                center.Click += delegate { cfg.OffsetX = 0; cfg.OffsetY = 0; RefreshControls(); Changed(); };
                c.Gap(D(42));
            }, D(12));

            Section(st, "HOTKEYS & STARTUP");
            AddCard(st, (c, card) =>
            {
                Hotkey(c, "Show / hide crosshair", () => cfg.ToggleKey, vk =>
                {
                    if (vk == cfg.MenuKey) cfg.MenuKey = cfg.ToggleKey;
                    cfg.ToggleKey = vk;
                    RefreshControls();
                    RegisterHotkeys();
                });
                Hotkey(c, "Open / hide window", () => cfg.MenuKey, vk =>
                {
                    if (vk == cfg.ToggleKey) cfg.ToggleKey = cfg.MenuKey;
                    cfg.MenuKey = vk;
                    RefreshControls();
                    RegisterHotkeys();
                });
                CardDivider(c, card);
                Toggle(c, "Start with Windows (minimized to tray)", AppInfo.StartupEnabled, v =>
                {
                    try { AppInfo.SetStartup(v, Application.ExecutablePath); }
                    catch (Exception ex) { SaveError("Changing startup", ex); }
                });
            }, D(12));

            Section(st, "DATA & UPDATES");
            AddCard(st, (c, card) =>
            {
                int half = (c.W - D(10)) / 2;
                c.Gap(D(4));
                var reset = c.Place(new ButtonX("Reset crosshair", IconKind.Reset, false) { Danger = true }, 0, half, D(38));
                reset.Click += delegate
                {
                    if (MessageBox.Show(this, "Reset the crosshair to the default look?", AppInfo.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    {
                        selectedKey = null;
                        selectedName = "Default";
                        ApplyProfile(new Settings());
                    }
                };
                var folder = c.Place(new ButtonX("Open data folder", IconKind.Folder, false), half + D(10), half, D(38));
                folder.Click += delegate { Directory.CreateDirectory(DataDir); Process.Start("explorer.exe", "\"" + DataDir + "\""); };
                c.Gap(D(46));

                CardDivider(c, card);
                c.Gap(D(4));
                var check = c.Place(new ButtonX("Check for updates", IconKind.Update, false), 0, D(184), D(36));
                check.Click += delegate { CheckForUpdate(true); };
                updateStatus = c.Place(new TextLabel
                {
                    Text = Updater.Enabled ? "Auto-checks on startup (v" + AppInfo.Version + ")." : "Update source not configured."
                }, D(196), c.W - D(196), D(36));
                c.Gap(D(42));
            }, D(12));

            Section(st, "HOW TO USE WITH VALORANT");
            st.Add(new StepGuideCard(new[]
            {
                "In Valorant, open Settings → Video → Display Mode and select Windowed Fullscreen.",
                "Turn off the in-game crosshair, or lower its opacity to 0.",
                "Pick any pro preset in Library, or craft your own pixel-exact crosshair in Editor.",
                "Close this window anytime — the overlay keeps running quietly in the system tray."
            }), D(194), D(12));

            Section(st, "ABOUT");
            st.Add(new AboutCard(), D(112), D(8));
            EndPage(st);
        }

        // ================= bound rows =================

        void Toggle(Stacker st, string label, Func<bool> get, Action<bool> set)
        {
            var r = new ToggleRow(label) { Checked = get() };
            r.Changed = v => { set(v); Changed(); };
            refreshers.Add(() => r.Checked = get());
            st.Add(r, D(38));
        }

        int EvenStep() { return cfg.EvenLock ? 2 : 1; }

        void EvenToggle(Stacker s)
        {
            Toggle(s, "Even sizes only (exact center)", () => cfg.EvenLock, v =>
            {
                cfg.EvenLock = v;
                if (v) MakeEven();
                RefreshControls();
            });
        }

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
            st.Add(r, D(40));
            return r;
        }

        void Choice(Stacker st, string label, string[] items, Func<int> get, Action<int> set)
        {
            var r = new ChoiceRow(label, items);
            r.Index = get();
            r.Changed = v => { set(v); Changed(); };
            refreshers.Add(() => r.Index = get());
            st.Add(r, D(42));
        }

        void Hotkey(Stacker st, string label, Func<int> get, Action<int> set)
        {
            var r = new HotkeyRow(label) { KeyCode = get() };
            r.ListeningChanged = capturing => SetHotkeyCapture(capturing);
            r.Changed = vk => { set(vk); Changed(); };
            refreshers.Add(() => r.KeyCode = get());
            st.Add(r, D(44));
        }

        void SetHotkeyCapture(bool capturing)
        {
            if (!IsHandleCreated) return;
            if (capturing)
            {
                Native.UnregisterHotKey(Handle, 1);
                Native.UnregisterHotKey(Handle, 2);
            }
            else
            {
                RegisterHotkeys();
            }
        }

        void ColorPick(Stacker st, string label, int[] swatches, Func<int> get, Action<int> set)
        {
            var r = new ColorRow(label, swatches) { Value = get() };
            r.Changed = v => { set(v); Changed(); };
            refreshers.Add(() => r.Value = get());
            st.Add(r, D(82));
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
            HotkeyRow.CancelActive();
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
                selectedName = "Custom";
                selectedCode = null;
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
            if (themeSwitch != null) themeSwitch.Invalidate();
            bool[] on = { cfg.Inner, cfg.Outer, cfg.Dot, cfg.Circle, cfg.Outline, true };
            for (int i = 0; i < elemCards.Length; i++)
            {
                elemCards[i].StatusOn = on[i];
                elemCards[i].Sub = i < 5 ? (on[i] ? "On" : "Off") : (cfg.Rainbow ? "Rainbow" : "#" + cfg.MainColor.ToString("X6"));
                elemCards[i].Invalidate();
            }
            if (shortcuts != null)
            {
                shortcuts.ToggleKey = KeyName(cfg.ToggleKey);
                shortcuts.MenuKey = KeyName(cfg.MenuKey);
                string warn = ParityWarning();
                if (hotkeyFail) warn = "Hotkey conflict — pick another key in Settings.";
                else if (warn == null && !cfg.Visible) warn = "Overlay hidden. Press " + KeyName(cfg.ToggleKey) + " to show it.";
                shortcuts.WarningText = warn;
                shortcuts.Invalidate();
            }
            if (trayToggle != null) trayToggle.Checked = cfg.Visible;
        }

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
            return "Mixed odd & even (" + string.Join(", ", parts.ToArray()) + ") — use all even for exact center.";
        }

        void OnDisplayChanged(object sender, EventArgs e) { UpdateOverlay(true); }

        void SlowTick(object sender, EventArgs e)
        {
            slowTicks++;
            UpdateOverlay(false);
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
            var cls = new StringBuilder(64);
            var title = new StringBuilder(128);
            Native.GetClassName(h, cls, cls.Capacity);
            Native.GetWindowText(h, title, title.Capacity);
            if (cls.ToString() == "UnrealWindow" && title.ToString().IndexOf("VALORANT", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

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

        static string KeyName(int k) { return T.KeyLabel(k); }

        void RegisterHotkeys()
        {
            if (!IsHandleCreated) return;
            Native.UnregisterHotKey(Handle, 1);
            Native.UnregisterHotKey(Handle, 2);
            const uint MOD_NOREPEAT = 0x4000;
            bool ok1 = Native.RegisterHotKey(Handle, 1, MOD_NOREPEAT, (uint)cfg.ToggleKey);
            bool ok2 = cfg.MenuKey == cfg.ToggleKey || Native.RegisterHotKey(Handle, 2, MOD_NOREPEAT, (uint)cfg.MenuKey);
            hotkeyFail = !(ok1 && ok2);
            if (shortcuts != null) UpdateUi();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            T.StyleTitleBar(Handle);
            RegisterHotkeys();
        }

        static readonly int ShowMsg = (int)Native.RegisterWindowMessage(AppInfo.ShowMessageName);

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

        static Preset MakePreset(string name, string desc, string tag, string badge, int badgeRgb, Settings s)
        {
            var p = new Preset(name, desc, s)
            {
                Key = tag + ":" + name.ToLowerInvariant().Replace(' ', '-'),
                Tags = new[] { tag },
                Badge = badge,
                BadgeRgb = badgeRgb
            };
            return p;
        }

        static List<Preset> Presets()
        {
            var l = new List<Preset>();
            Settings a;

            // ---- Studio Originals (16 handcrafted Crosshair Overlay exclusives) ----
            a = new Settings(); a.Outer = false; a.InnerLength = 4; a.InnerThickness = 2; a.InnerGap = 2; a.InnerOpacity = 100; a.Dot = true; a.DotSize = 2; a.MainColor = 0x00FFFF; a.OutlineOpacity = 85;
            l.Add(MakePreset("Neon Pulse", "Crisp cyan cross + dot", "original", "ORIGINAL", 0xea580c, a));

            a = new Settings(); a.Outer = false; a.InnerLength = 5; a.InnerThickness = 2; a.InnerGap = 3; a.InnerOpacity = 100; a.MainColor = 0xFF6B00; a.OutlineThickness = 1; a.OutlineOpacity = 95;
            l.Add(MakePreset("Ember Core", "Signature studio orange", "original", "ORIGINAL", 0xea580c, a));

            a = new Settings(); a.Inner = false; a.Outer = false; a.Dot = true; a.DotSize = 2; a.MainColor = 0xFFFFFF; a.OutlineThickness = 1; a.OutlineOpacity = 100;
            l.Add(MakePreset("Arctic Dot", "Razor white 2px dot", "original", "ORIGINAL", 0xea580c, a));

            a = new Settings(); a.Outer = false; a.InnerLength = 6; a.InnerThickness = 2; a.InnerGap = 4; a.InnerOpacity = 95; a.MainColor = 0x2DD4BF; a.OutlineOpacity = 70;
            l.Add(MakePreset("Mint Whisper", "Clean studio teal cross", "original", "ORIGINAL", 0xea580c, a));

            a = new Settings(); a.Inner = false; a.Outer = false; a.Circle = true; a.CircleRadius = 9; a.CircleThickness = 1; a.Dot = true; a.DotSize = 2; a.MainColor = 0x00FFFF; a.OutlineOpacity = 75;
            l.Add(MakePreset("Cyber Halo", "Precision ring + dot", "original", "ORIGINAL", 0xea580c, a));

            a = new Settings(); a.Outer = false; a.TStyle = true; a.InnerLength = 5; a.InnerThickness = 2; a.InnerGap = 2; a.InnerOpacity = 100; a.Dot = true; a.DotSize = 2; a.MainColor = 0xFFFFFF; a.OutlineOpacity = 90;
            l.Add(MakePreset("Valkyrie T", "Open-top T-Style + dot", "original", "ORIGINAL", 0xea580c, a));

            a = new Settings(); a.Outer = false; a.InnerLength = 3; a.InnerThickness = 2; a.InnerGap = 2; a.InnerOpacity = 100; a.MainColor = 0xFF2E4C; a.OutlineOpacity = 100;
            l.Add(MakePreset("Crimson Tap", "Vivid red headshot micro", "original", "ORIGINAL", 0xea580c, a));

            a = new Settings(); a.Outer = false; a.Rainbow = true; a.RainbowSpeed = 6; a.InnerLength = 5; a.InnerThickness = 2; a.InnerGap = 3; a.InnerOpacity = 100; a.Dot = true; a.DotSize = 2; a.MainColor = 0xFF00FF; a.OutlineOpacity = 90;
            l.Add(MakePreset("Prism RGB", "Live rainbow color flow", "original", "ORIGINAL", 0xea580c, a));

            a = new Settings(); a.InnerLength = 4; a.InnerThickness = 2; a.InnerGap = 2; a.InnerOpacity = 100; a.OuterLength = 3; a.OuterThickness = 2; a.OuterGap = 11; a.OuterOpacity = 65; a.MainColor = 0x7FFF00; a.OutlineOpacity = 70;
            l.Add(MakePreset("Double Vision", "Dual-tier recoil guide", "original", "ORIGINAL", 0xea580c, a));

            a = new Settings(); a.Outer = false; a.InnerLength = 2; a.InnerThickness = 4; a.InnerGap = 2; a.InnerOpacity = 95; a.MainColor = 0xFFFFFF; a.OutlineThickness = 1; a.OutlineOpacity = 100;
            l.Add(MakePreset("Ghost Frame", "Hollow aim box", "original", "ORIGINAL", 0xea580c, a));

            a = new Settings(); a.Outer = false; a.InnerLength = 5; a.InnerThickness = 2; a.InnerGap = 2; a.InnerOpacity = 100; a.MainColor = 0xFACC15; a.OutlineOpacity = 95;
            l.Add(MakePreset("Solar Flare", "High-visibility gold", "original", "ORIGINAL", 0xea580c, a));

            a = new Settings(); a.Outer = false; a.Rotation = 45; a.InnerLength = 5; a.InnerThickness = 2; a.InnerGap = 3; a.InnerOpacity = 100; a.MainColor = 0xE879F9; a.OutlineOpacity = 90;
            l.Add(MakePreset("Shadow Blade", "Sleek 45° magenta X", "original", "ORIGINAL", 0xea580c, a));

            a = new Settings(); a.Outer = false; a.InnerLength = 16; a.InnerThickness = 1; a.InnerGap = 6; a.InnerOpacity = 95; a.Dot = true; a.DotSize = 2; a.MainColor = 0xFF3B30; a.OutlineOpacity = 80;
            l.Add(MakePreset("Sniper Horizon", "Long-range thin guide", "original", "ORIGINAL", 0xea580c, a));

            a = new Settings(); a.Outer = false; a.Circle = true; a.CircleRadius = 20; a.CircleThickness = 1; a.CircleOpacity = 75; a.InnerLength = 3; a.InnerThickness = 1; a.InnerGap = 2; a.InnerOpacity = 100; a.MainColor = 0x38BDF8;
            l.Add(MakePreset("Orbital Ring", "Wide cyan halo + cross", "original", "ORIGINAL", 0xea580c, a));

            a = new Settings(); a.Outer = false; a.InnerLength = 3; a.InnerThickness = 4; a.InnerGap = 3; a.InnerOpacity = 100; a.MainColor = 0x3B82F6; a.OutlineOpacity = 90;
            l.Add(MakePreset("Cobalt Block", "Bold electric-blue sight", "original", "ORIGINAL", 0xea580c, a));

            a = new Settings(); a.Outer = false; a.Outline = false; a.InnerLength = 3; a.InnerThickness = 1; a.InnerGap = 2; a.InnerOpacity = 100; a.MainColor = 0xFFFFFF;
            l.Add(MakePreset("Pure Minimal", "1px featherweight cross", "original", "ORIGINAL", 0xea580c, a));

            // ---- Aim Styles (12 practical playstyle archetypes) ----
            a = new Settings(); a.Outer = false; a.InnerLength = 2; a.InnerThickness = 2; a.InnerGap = 1; a.InnerOpacity = 100; a.MainColor = 0xDFFF00; a.OutlineOpacity = 100;
            l.Add(MakePreset("Headtap Micro", "Ultra-tiny 1-tap sight", "style", "STYLE", 0x0284c7, a));

            a = new Settings(); a.Outer = false; a.InnerLength = 4; a.InnerThickness = 2; a.InnerGap = 2; a.InnerOpacity = 100; a.MainColor = 0x00FF00; a.OutlineOpacity = 80;
            l.Add(MakePreset("Classic 1-4-2-2", "Balanced all-rounder", "style", "STYLE", 0x0284c7, a));

            a = new Settings(); a.Outer = false; a.InnerLength = 4; a.InnerThickness = 2; a.InnerGap = 0; a.InnerOpacity = 100; a.MainColor = 0x00FFFF; a.OutlineOpacity = 80;
            l.Add(MakePreset("Tight Plus", "Zero center gap", "style", "STYLE", 0x0284c7, a));

            a = new Settings(); a.Outer = false; a.InnerLength = 5; a.InnerThickness = 2; a.InnerGap = 2; a.InnerOpacity = 100; a.MainColor = 0xFFFFFF; a.OutlineThickness = 2; a.OutlineOpacity = 100;
            l.Add(MakePreset("Heavy Outline", "High-contrast 2px border", "style", "STYLE", 0x0284c7, a));

            a = new Settings(); a.Inner = false; a.Outer = false; a.Dot = true; a.DotRound = true; a.DotSize = 6; a.MainColor = 0x00FFFF; a.OutlineOpacity = 85;
            l.Add(MakePreset("Soft Round Dot", "Smooth tracking orb", "style", "STYLE", 0x0284c7, a));

            a = new Settings(); a.Outer = false; a.InnerLength = 5; a.InnerThickness = 2; a.InnerGap = 6; a.InnerOpacity = 100; a.MainColor = 0x00FF00; a.OutlineOpacity = 85;
            l.Add(MakePreset("Wide Gap Cross", "Unobstructed center", "style", "STYLE", 0x0284c7, a));

            a = new Settings(); a.Outer = false; a.InnerLength = 1; a.InnerThickness = 6; a.InnerGap = 3; a.InnerOpacity = 100; a.MainColor = 0xFFFFFF; a.OutlineOpacity = 100;
            l.Add(MakePreset("Hollow Square", "Frame the enemy head", "style", "STYLE", 0x0284c7, a));

            a = new Settings(); a.Outer = false; a.InnerLength = 10; a.InnerThickness = 1; a.InnerGap = 4; a.InnerOpacity = 100; a.Dot = true; a.DotSize = 1; a.MainColor = 0xFFFFFF; a.OutlineOpacity = 65;
            l.Add(MakePreset("Thin Precision", "1px lines + pinpoint", "style", "STYLE", 0x0284c7, a));

            a = new Settings(); a.Outer = false; a.InnerLength = 4; a.InnerThickness = 3; a.InnerGap = 2; a.InnerOpacity = 100; a.MainColor = 0x7FFF00; a.OutlineOpacity = 100;
            l.Add(MakePreset("High-Vis Lime", "Bright electric green", "style", "STYLE", 0x0284c7, a));

            a = new Settings(); a.Outer = false; a.InnerSplit = true; a.InnerLength = 6; a.InnerLengthV = 2; a.InnerThickness = 2; a.InnerGap = 2; a.InnerOpacity = 100; a.MainColor = 0x00FFFF; a.OutlineOpacity = 90;
            l.Add(MakePreset("Head-Level Bar", "Wide horizontal align", "style", "STYLE", 0x0284c7, a));

            a = new Settings(); a.Inner = false; a.Outer = false; a.Circle = true; a.CircleRadius = 12; a.CircleThickness = 2; a.Dot = true; a.DotSize = 2; a.MainColor = 0xFFFF00; a.OutlineOpacity = 70;
            l.Add(MakePreset("Shotgun Circle", "Spread guide ring", "style", "STYLE", 0x0284c7, a));

            a = new Settings(); a.Outer = false; a.Outline = false; a.InnerLength = 5; a.InnerThickness = 2; a.InnerGap = 2; a.InnerOpacity = 55; a.MainColor = 0xFFFFFF;
            l.Add(MakePreset("Low-Opacity Ghost", "Subtle 55% fade", "style", "STYLE", 0x0284c7, a));

            // ---- Fun & Meme (14 original creative & troll crosshairs) ----
            a = new Settings(); a.Rotation = 45; a.InnerLength = 7; a.InnerThickness = 2; a.InnerGap = 2; a.InnerOpacity = 100; a.OuterLength = 2; a.OuterThickness = 6; a.OuterGap = 3; a.OuterOpacity = 100; a.Dot = true; a.DotSize = 2; a.MainColor = 0xA855F7; a.OutlineOpacity = 100;
            l.Add(MakePreset("Ninja Shuriken", "45° throwing star", "fun", "FUN", 0xec4899, a));

            a = new Settings(); a.Outer = false; a.InnerLength = 22; a.InnerThickness = 6; a.InnerGap = 0; a.InnerOpacity = 95; a.MainColor = 0x00FF00; a.OutlineThickness = 2; a.OutlineOpacity = 100;
            l.Add(MakePreset("Giant Plus", "Massive neon plus", "fun", "FUN", 0xec4899, a));

            a = new Settings(); a.Inner = false; a.Outer = false; a.Circle = true; a.CircleRadius = 11; a.CircleThickness = 5; a.CircleOpacity = 100; a.MainColor = 0xFF3EA5; a.OutlineThickness = 2; a.OutlineOpacity = 95;
            l.Add(MakePreset("Neon Donut", "Glazed hot-pink ring", "fun", "FUN", 0xec4899, a));

            a = new Settings(); a.Outer = false; a.Circle = true; a.CircleRadius = 22; a.CircleThickness = 2; a.CircleOpacity = 90; a.InnerLength = 26; a.InnerThickness = 1; a.InnerGap = 2; a.InnerOpacity = 95; a.Dot = true; a.DotSize = 2; a.MainColor = 0xFF0000; a.OutlineOpacity = 70;
            l.Add(MakePreset("Laser Scope", "Full tactical scope", "fun", "FUN", 0xec4899, a));

            a = new Settings(); a.InnerLength = 4; a.InnerThickness = 4; a.InnerGap = 3; a.InnerOpacity = 100; a.OuterLength = 2; a.OuterThickness = 6; a.OuterGap = 5; a.OuterOpacity = 85; a.Dot = true; a.DotSize = 4; a.DotRound = true; a.MainColor = 0xF9A8D4; a.OutlineOpacity = 75;
            l.Add(MakePreset("Sakura Bloom", "Pastel flower petals", "fun", "FUN", 0xec4899, a));

            a = new Settings(); a.Outer = false; a.Rainbow = true; a.RainbowSpeed = 12; a.Circle = true; a.CircleRadius = 14; a.CircleThickness = 2; a.Rotation = 45; a.InnerLength = 6; a.InnerThickness = 2; a.InnerGap = 3; a.InnerOpacity = 100; a.MainColor = 0xFF00FF; a.OutlineOpacity = 85;
            l.Add(MakePreset("RGB Party", "Fast rainbow disco ring", "fun", "FUN", 0xec4899, a));

            a = new Settings(); a.Outer = false; a.InnerLength = 4; a.InnerThickness = 6; a.InnerGap = 2; a.InnerOpacity = 100; a.Dot = true; a.DotSize = 4; a.MainColor = 0xFACC15; a.OutlineThickness = 3; a.OutlineOpacity = 100;
            l.Add(MakePreset("Bumblebee", "Chunky yellow-black", "fun", "FUN", 0xec4899, a));

            a = new Settings(); a.Inner = false; a.Outer = false; a.Circle = true; a.CircleRadius = 28; a.CircleThickness = 2; a.CircleOpacity = 85; a.Dot = true; a.DotSize = 4; a.DotRound = true; a.MainColor = 0x22D3EE; a.OutlineOpacity = 80;
            l.Add(MakePreset("Radar Dish", "Giant cyan radar sweep", "fun", "FUN", 0xec4899, a));

            a = new Settings(); a.Outer = false; a.Rotation = 45; a.InnerLength = 2; a.InnerThickness = 6; a.InnerGap = 3; a.InnerOpacity = 100; a.Dot = true; a.DotSize = 4; a.MainColor = 0x38BDF8; a.OutlineOpacity = 95;
            l.Add(MakePreset("Pixel Diamond", "Sparkling cyan gem", "fun", "FUN", 0xec4899, a));

            a = new Settings(); a.Outer = false; a.InnerSplit = true; a.InnerLength = 12; a.InnerLengthV = 0; a.InnerThickness = 2; a.InnerGap = 5; a.InnerOpacity = 100; a.Dot = true; a.DotSize = 4; a.DotRound = true; a.MainColor = 0xFB7185; a.OutlineOpacity = 90;
            l.Add(MakePreset("Cat Whiskers", "Pink whiskers + nose", "fun", "FUN", 0xec4899, a));

            a = new Settings(); a.Outer = false; a.Circle = true; a.CircleRadius = 15; a.CircleThickness = 2; a.InnerLength = 5; a.InnerThickness = 2; a.InnerGap = 4; a.InnerOpacity = 100; a.Dot = true; a.DotSize = 4; a.DotRound = true; a.MainColor = 0xF97316; a.OutlineOpacity = 95;
            l.Add(MakePreset("Boss Target", "Triple-layer bullseye", "fun", "FUN", 0xec4899, a));

            a = new Settings(); a.Inner = false; a.Outer = false; a.Dot = true; a.DotSize = 10; a.MainColor = 0xFB923C; a.OutlineThickness = 2; a.OutlineOpacity = 100;
            l.Add(MakePreset("Chonky Cube", "Giant 10px orange block", "fun", "FUN", 0xec4899, a));

            a = new Settings(); a.Outer = false; a.Rotation = 45; a.InnerLength = 18; a.InnerThickness = 4; a.InnerGap = 3; a.InnerOpacity = 95; a.MainColor = 0x84CC16; a.OutlineThickness = 2; a.OutlineOpacity = 90;
            l.Add(MakePreset("X-Factor", "Huge tilted neon X", "fun", "FUN", 0xec4899, a));

            a = new Settings(); a.InnerSplit = true; a.InnerLength = 16; a.InnerLengthV = 2; a.InnerThickness = 2; a.InnerGap = 4; a.InnerOpacity = 100; a.OuterSplit = true; a.OuterLength = 6; a.OuterLengthV = 0; a.OuterThickness = 4; a.OuterGap = 14; a.OuterOpacity = 85; a.Dot = true; a.DotSize = 4; a.DotRound = true; a.MainColor = 0x34D399; a.OutlineOpacity = 90;
            l.Add(MakePreset("UFO Saucer", "Wide alien beam sight", "fun", "FUN", 0xec4899, a));

            return l;
        }

        static Icon MakeIcon()
        {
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
