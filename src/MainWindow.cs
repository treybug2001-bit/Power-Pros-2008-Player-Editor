using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace PlayerEditor
{
    class SaveChoice { public string Name, Path; public override string ToString() { return Name; } }

    public partial class MainWindow : Window
    {
        readonly Form form = new Form(); readonly ListBox list = new ListBox(); readonly ComboBox saves = new ComboBox { MinWidth = 230 };
        readonly List<Player> inSave = new List<Player>(), loose = new List<Player>(); readonly HashSet<int> removed = new HashSet<int>();
        SaveFile save; Player current; bool filling;
        readonly TextBlock name = Form.Text("", 24, true), summary = Form.Text("", 14, false, "Soft"), status = Form.Text("", 13, false, "Soft"), length = Form.Text("", 13), saveInfo = Form.Text("", 12, false, "Soft"), problem = Form.Text("", 13, true, "Red");
        readonly TextBox password = new TextBox { IsReadOnly = true, TextWrapping = TextWrapping.NoWrap, FontFamily = new FontFamily("Consolas, Segoe UI Symbol"), FontSize = 12, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Height = 142, VerticalContentAlignment = VerticalAlignment.Top };
        readonly Button writeButton, copyButton, exportButton, addButton, deleteButton, revertButton; readonly Grid editor; readonly FrameworkElement empty; readonly TabItem successTab; readonly TabControl tabs = new TabControl();
        readonly Border passwordPanel; readonly DataGridLike advanced;
        static readonly string SettingsPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "editor-settings.txt");

        public MainWindow()
        {
            Title = "Power Pros 2008 Player Editor"; Width = 1240; Height = 860; MinWidth = 980; MinHeight = 640; Background = Form.Brush("Back"); FontFamily = new FontFamily("Segoe UI"); FontSize = 13; Foreground = Form.Brush("Ink"); UseLayoutRounding = true; Icon = Ball();
            if (SystemParameters.WorkArea.Height < Height + 20) Height = Math.Max(MinHeight, SystemParameters.WorkArea.Height - 20);
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            writeButton = Make("Save to game", WriteSave, true); copyButton = Make("Copy password", CopyPassword, true); exportButton = Make("Export .txt", Export, false); addButton = Make("Add to save", AddToSave, false); deleteButton = Make("Delete", Delete, false); revertButton = Make("Undo changes", Revert, false);

            var title = Form.Text("Power Pros 2008 Player Editor", 17, true); title.Foreground = Brushes.White; title.Margin = new Thickness(0, 0, 24, 0);
            var top = new DockPanel { LastChildFill = false }; Dock(top, title, System.Windows.Controls.Dock.Left); Dock(top, saves, System.Windows.Controls.Dock.Left);
            foreach (var b in new[] { Make("Open save\u2026", Browse, false), Make("Reload", Reload, false) }) { b.Margin = new Thickness(8, 0, 0, 0); Dock(top, b, System.Windows.Controls.Dock.Left); }
            Dock(top, writeButton, System.Windows.Controls.Dock.Right); System.Windows.Automation.AutomationProperties.SetName(saves, "Save file");
            var header = new Border { Background = (Brush)new BrushConverter().ConvertFromString("#14284B"), Padding = new Thickness(18, 12, 18, 12), Child = top };

            var left = new DockPanel { Margin = new Thickness(14, 14, 0, 12), Width = 290 };
            var adds = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 10) };
            foreach (var b in new[] { Make("Paste", Paste, false), Make("Import .txt", Import, false), Make("New player", NewPlayer, false) }) { b.Padding = new Thickness(4, 7, 4, 7); b.Margin = new Thickness(0, 0, 5, 0); adds.Children.Add(b); }
            ((Button)adds.Children[0]).ToolTip = "Reads a player password from the clipboard (Ctrl+V)";
            minePanel = adds; Dock(left, ModeSwitch(), System.Windows.Controls.Dock.Top); Dock(left, adds, System.Windows.Controls.Dock.Top); Dock(left, RosterPanel(), System.Windows.Controls.Dock.Top); Dock(left, saveInfo, System.Windows.Controls.Dock.Bottom); saveInfo.Margin = new Thickness(4, 8, 8, 0); Dock(left, RosterFoot(), System.Windows.Controls.Dock.Bottom);
            list.BorderThickness = new Thickness(0); list.Background = Brushes.Transparent; list.HorizontalContentAlignment = HorizontalAlignment.Stretch; ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
            list.SelectionChanged += (s, e) => { if (!filling) { var i = list.SelectedItem as ListBoxItem; if (i != null) Show((Player)i.Tag); } };
            left.Children.Add(new Border { Background = Form.Brush("Card"), BorderBrush = Form.Brush("Line"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(6), Child = list });

            editor = new Grid { Margin = new Thickness(14, 14, 4, 0) }; foreach (var h in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) editor.RowDefinitions.Add(new RowDefinition { Height = h });
            var act = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) }; foreach (var b in new[] { addButton, revertButton, deleteButton }) { b.Margin = new Thickness(6, 0, 0, 0); act.Children.Add(b); }
            var head = new DockPanel(); DockPanel.SetDock(act, System.Windows.Controls.Dock.Right); head.Children.Add(act); photo = new Image { Width = 72, Height = 72, Stretch = Stretch.UniformToFill }; photoFrame = new Border { Child = photo, BorderBrush = Form.Brush("Line"), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Top, ToolTip = "The portrait the looks were matched to (ESPN)" }; DockPanel.SetDock(photoFrame, System.Windows.Controls.Dock.Left); head.Children.Add(photoFrame); facts = Form.Text("", 13, false, "Soft"); problem.Margin = new Thickness(0, 4, 0, 0); head.Children.Add(Form.Stack(name, summary, facts, problem)); editor.Children.Add(head);
            advanced = new DataGridLike(form); successTab = Tab("Success game", SuccessPage()); lifeTab = Tab("MLB Life", LifePage());
            foreach (var t in new[] { Tab("Profile", ProfilePage()), Tab("Batting and fielding", BattingPage()), Tab("Pitching", PitchingPage()), Tab("Abilities", AbilitiesPage()), Tab("Looks", LooksPage()), successTab, lifeTab, Tab("Advanced", advanced.View) }) tabs.Items.Add(t);
            tabs.Margin = new Thickness(0, 10, 0, 0); Grid.SetRow(tabs, 1); editor.Children.Add(tabs);
            copyButton.Margin = new Thickness(0, 0, 0, 6); length.Margin = new Thickness(0, 8, 0, 0); password.Margin = new Thickness(0, 0, 14, 0);
            System.Windows.Automation.AutomationProperties.SetName(password, "Password");
            passwordPanel = Form.Card(null, Form.Columns(new double[] { -1, 210 }, password, Form.Stack(copyButton, exportButton, length))); Grid.SetRow(passwordPanel, 2); passwordPanel.Margin = new Thickness(0, 4, 12, 12); editor.Children.Add(passwordPanel);

            var hint = Form.Text("Pick a player on the left, or paste a password.", 16, false, "Soft"); hint.HorizontalAlignment = HorizontalAlignment.Center; empty = hint;
            var center = new Grid(); center.Children.Add(empty); center.Children.Add(editor); center.Children.Add(EyesPage()); PreviewKeyDown += EyeKeysPressed;
            var bar = new Border { Background = Form.Brush("Card"), BorderBrush = Form.Brush("Line"), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(18, 7, 18, 7), Child = status };
            var root = new DockPanel(); Dock(root, header, System.Windows.Controls.Dock.Top); Dock(root, bar, System.Windows.Controls.Dock.Bottom); Dock(root, left, System.Windows.Controls.Dock.Left); root.Children.Add(center); Content = root;

            form.Changed = Edited; saves.SelectionChanged += (s, e) => { var c = saves.SelectedItem as SaveChoice; if (!filling && c != null) SwitchTo(c); };
            PreviewKeyDown += Keys; Closing += (s, e) => { if (rosterTouched && !Ask("Close without saving the roster?", "You have changed players in the roster and have not saved it as a mod.", "Close without saving")) { e.Cancel = true; return; } if (Unsaved() && !Ask("Close without saving?", "Your changes to the save have not been written to the game yet.", "Close without saving")) e.Cancel = true; };
            Show(null);
        }

        // ---------- pages ----------
        static TabItem Tab(string header, UIElement page) { return new TabItem { Header = header, Content = new ScrollViewer { FontWeight = FontWeights.Normal, Foreground = Form.Brush("Ink"), Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 12, 0, 0) } }; }

        bool NameInput(string text, int at, int length) { if (text.Any(c => !Letters.Known(c))) return false; if (at == 0 && text.Trim().Length == 0) return false; Letters.Write(form.P.F, at, length, text); return true; }

        UIElement ProfilePage()
        {
            Func<byte[]> f = () => form.P.F;
            var names = Form.Stack(
                Form.Row("Name in game", form.Input("Name in game", 10, () => form.P.Display, t => NameInput(t, 0, 10))),
                Form.Row("First name", form.Input("First name", 14, () => form.P.First, t => NameInput(t, 0x30, 14))),
                Form.Row("Last name", form.Input("Last name", 14, () => form.P.Last, t => NameInput(t, 0x14, 14))),
                Form.Row("Uniform number", form.Input("Uniform number", 3, () => form.P.Number, t => { int n; if (!int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out n)) return false; form.P.Number = t; return true; })),
                Form.Row("Birthday", form.Input("Birthday", 10, Birthday, SetBirthday)),
                Form.Row("Years in majors", form.Choice("Years in majors", Enumerable.Range(0, 32).Select(i => new Option(i, i.ToString())).ToArray(), () => f()[0x95], v => f()[0x95] = (byte)v)),
                Form.Row("Throws", form.Field("Throws", Info.Throws, 0x6F)), Form.Row("Bats", form.Field("Bats", Info.Bats, 0x70)));
            var grid = new UniformGrid { Columns = 3 };
            for (int i = 1; i <= 9; i++) { int k = i; var c = form.Field("Aptitude at " + Info.PositionLong[k], Info.Aptitude, 0x62 + k); c.Width = 62; var t = Form.Text(Info.PositionShort[k], 13, true); t.Width = 28; var s = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 8, 8) }; s.Children.Add(t); s.Children.Add(c); grid.Children.Add(s); }
            var main = form.Choice("Main position", Info.Positions, () => f()[0x62], v => { form.P.SetPosition(v); Dispatcher.BeginInvoke(new Action(form.Refresh)); });
            var roles = new WrapPanel(); string[] role = { "Starter", "Reliever", "Closer" }; for (int i = 0; i < 3; i++) { int k = 0x6C + i; roles.Children.Add(form.Flag(role[i], true, () => f()[k] != 0, on => f()[k] = (byte)(on ? 7 : 0))); }
            var pos = Form.Stack(Form.Row("Main position", main), Form.Row("Pitching role", roles), Space(Form.Text("Skill at each position, from G (lowest) to A (highest)", 13, false, "Soft")), grid);
            return Form.Columns(new double[] { -1, -1 }, Form.Card("Player", names), Form.Card("Position", pos));
        }
        static TextBlock Space(TextBlock t) { t.Margin = new Thickness(0, 4, 0, 8); return t; }
        string Birthday() { var f = form.P.F; return f[0x92] + "/" + f[0x93] + "/" + (1900 + f[0x91] + form.P.YearShift); }
        bool SetBirthday(string t)
        {
            string[] p = t.Split('/', '-', '.', ' '); int m, d, y; if (p.Length != 3 || !int.TryParse(p[0], out m) || !int.TryParse(p[1], out d) || !int.TryParse(p[2], out y)) return false;
            int real = y; y -= form.P.YearShift; if (y < 1900 || y > 2027 || m < 1 || m > 12 || d < 1 || d > DateTime.DaysInMonth(real, m)) return false; var f = form.P.F; f[0x92] = (byte)m; f[0x93] = (byte)d; f[0x91] = (byte)(y - 1900); return true;
        }

        FrameworkElement Stat(string label, int field, int min, int max, int add, int[] cuts) { return form.Stat(label, min, max, () => form.P.F[field] + add, v => form.P.F[field] = (byte)(v - add), cuts); }

        UIElement BattingPage()
        {
            var bat = Form.Stack(Stat("Trajectory", 0x71, 1, 4, 1, null), Stat("Contact", 0x72, 1, 15, 1, Info.Cut15), Stat("Power", 0x73, 0, 255, 0, Info.CutPower));
            var field = Form.Stack(Stat("Run speed", 0x74, 1, 15, 0, Info.Cut15), Stat("Arm strength", 0x75, 1, 15, 0, Info.Cut15), Stat("Fielding", 0x76, 1, 15, 0, Info.Cut15), Stat("Error resistance", 0x77, 1, 15, 0, Info.Cut15));
            var zones = new UniformGrid { Columns = 3, Width = 288, Height = 210, HorizontalAlignment = HorizontalAlignment.Left };
            for (int i = 0; i < 9; i++)
            {
                int k = 0xC6 + i; string n = Info.HotNames[i]; var b = new Button { Margin = new Thickness(2), Padding = new Thickness(2) }; System.Windows.Automation.AutomationProperties.SetName(b, "Hot zone " + n);
                Action paint = () => { int v = form.P.F[k]; b.Content = v == 1 ? n + "\nHot" : v == 3 ? n + "\nCold" : n; b.Background = (Brush)new BrushConverter().ConvertFromString(v == 1 ? "#F6B8B0" : v == 3 ? "#B9D3F8" : "#FFFFFF"); };
                b.Click += (s, e) => { form.P.F[k] = (byte)(form.P.F[k] == 0 ? 1 : form.P.F[k] == 1 ? 3 : 0); paint(); Edited(); }; form.OnLoad(paint); zones.Children.Add(b);
            }
            return Form.Columns(new double[] { -3, -2 }, Form.Stack(Form.Card("Batting", bat), Form.Card("Running and fielding", field)), Form.Card("Hot zones", Form.Stack(Space(Form.Text("Click a zone to switch between normal, hot and cold.", 13, false, "Soft")), zones)));
        }

        UIElement PitchingPage()
        {
            Func<string, int?> readMph = t => { double v; return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? (int)Math.Round(v / 0.621371) : (int?)null; };
            var kmh = Form.Text("", 12, false, "Soft"); kmh.Margin = new Thickness(130, -4, 0, 10); Action showKmh = () => kmh.Text = form.P.Kmh + " km/h. The four-seam fastball gets stronger with it: " + form.P.F[0x97] + " of 7."; form.OnLoad(showKmh);
            var stats = Form.Stack(form.Stat("Top speed (mph)", 80, 170, () => form.P.Kmh, v => { form.P.SetSpeed(v); showKmh(); }, null, v => Info.Mph(v).ToString(), t => { int? v = readMph(t); return v != null && Info.Mph(form.P.Kmh).ToString() == t ? form.P.Kmh : v; }), kmh,
                Stat("Control", 0x8D, 0, 255, 0, Info.CutControl), Stat("Stamina", 0x8E, 0, 255, 0, Info.CutStamina));
            var pitches = new StackPanel(); Option[] moves = Enumerable.Range(1, 7).Select(i => new Option(i, i.ToString())).ToArray();
            foreach (var p in Info.Pitches)
            {
                int k = p.Field; string label = p.Name.Trim(); ComboBox move = null;
                var type = form.Choice(label + " type", p.Types, () => form.P.F[k], v => { var f = form.P.F; f[k] = (byte)v; f[k + 1] = (byte)(v == 0 ? 0 : Math.Max(1, (int)f[k + 1])); Dispatcher.BeginInvoke(new Action(form.Refresh)); }, "Type {0}");
                move = form.Choice(label + " movement", moves, () => form.P.F[k + 1], v => { if (form.P.F[k] != 0) form.P.F[k + 1] = (byte)v; }, "\u2013"); form.OnLoad(() => move.IsEnabled = form.P.F[k] != 0);
                type.Margin = new Thickness(0, 0, 8, 0); var r = Form.Columns(new double[] { 120, -1, 64 }, Form.Text(p.Name, 13, false, "Soft"), type, move); r.Margin = new Thickness(0, 0, 0, 6); pitches.Children.Add(r);
            }
            return Form.Columns(new double[] { -1, -1 }, Form.Card("Pitching", stats), Form.Card("Pitches and their movement (1\u20137)", pitches));
        }

        UIElement AbilitiesPage()
        {
            var cols = new StackPanel[] { new StackPanel(), new StackPanel() };
            foreach (var g in Info.Abilities.GroupBy(a => a.Group))
            {
                var body = new StackPanel(); var flags = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
                foreach (var x in g)
                {
                    var a = x; if (a.Kind == 's') body.Children.Add(form.Pair(a));
                    else if (a.Kind == 'c') { var r = Form.Row(a.Name, form.Choice(a.Name, a.Options, () => a.Get(form.P.F), v => a.Set(form.P.F, v)), 150); r.Margin = new Thickness(0, 0, 0, 5); body.Children.Add(r); }
                    else flags.Children.Add(form.Flag(a.Name, a.Kind == 'g', () => a.Get(form.P.F) != 0, on => a.Set(form.P.F, on ? 1 : 0)));
                }
                body.Children.Add(flags); cols[g.Key == "Pitching" || g.Key == "General" ? 1 : 0].Children.Add(Form.Card(g.Key, body));
            }
            return Form.Columns(new double[] { -1, -1 }, cols[0], cols[1]);
        }

        UIElement LooksPage()
        {
            Func<string, Option[], int, FrameworkElement> row = (n, o, k) => Form.Row(n, form.Field(n, o, k));
            Func<string, string, int, FrameworkElement> wide = (n, kind, k) => Form.Row(n, form.Choice(n, Info.Names(kind, kind == "face"), () => form.P.F[k] << 8 | form.P.F[k + 1], v => { form.P.F[k] = (byte)(v >> 8); form.P.F[k + 1] = (byte)v; }));
            var face = Form.Stack(Form.Row("Face", form.Choice("Face", Info.Names("face", false), () => form.P.F[0xD8] << 16 | form.P.F[0xD9] << 8 | form.P.F[0xDA], v => { form.P.F[0xD9] = (byte)(v >> 8); form.P.F[0xDA] = (byte)v; })),
                row("Skin and eyes", Info.Skin, 0x57), row("Hair", Info.Hair, 0xCF), row("Hair color", Info.HairColor, 0xD0), row("Facial hair", Info.FacialHair, 0xD1), row("Facial hair color", Info.HairColor, 0xD2),
                row("Eyewear", Info.Eyewear, 0xD5), row("Eyewear color", Info.EyewearColor, 0xD6), row("Earrings", Info.Earring, 0xD3), row("Earring color", Info.EarringColor, 0xD4));
            var form1 = Form.Stack(wide("Batting form", "batting", 0x5D), wide("Pitching form", "pitching", 0x5F));
            var gear = Form.Stack(row("Bat", Info.Bat, 0x58), row("Glove", Info.Glove, 0x59), row("Right wristband", Info.Accessory, 0x5A), row("Left wristband", Info.Accessory, 0x5B));
            var voices = new[] { new Option(0, "\u2013") }.Concat(Info.Names("voice", true).Select(o => new Option(o.Value | 0x8000, o.Text))).ToArray();
            var voice = Form.Stack(Form.Row("Announcer says", form.Choice("Announcer says", voices, () => form.P.F[0xE5] << 8 | form.P.F[0xE6], v => { form.P.F[0xE5] = (byte)(v >> 8); form.P.F[0xE6] = (byte)v; })), Form.Text("Only the save keeps this name; passwords cannot carry it.", 12, false, "Soft"));
            return Form.Columns(new double[] { -1, -1 }, Form.Card("Face", face), Form.Stack(Form.Card("Forms", form1), Form.Card("Gear", gear), Form.Card("Voice", voice)));
        }

        UIElement SuccessPage()
        {
            Func<string, int, int, int, FrameworkElement> num = (n, at, min, max) => form.Stat(n, min, max, () => save == null ? min : save.Get16(SaveFile.State + at), v => save.Put16(SaveFile.State + at, v), null);
            var points = Form.Stack(num("Strength", 0x2A1E, 0, 999), num("Agility", 0x2A20, 0, 999), num("Technique", 0x2A22, 0, 999), num("Breaking ball", 0x2A26, 0, 999), num("Mental", 0x2A24, 0, 999));
            var state = Form.Stack(num("Vitality", 0xE8, 0, 100), num("Max vitality", 0xEA, 1, 100),
                form.Stat("Condition", 1, 10, () => save == null ? 1 : Math.Max(1, (int)save.Data[SaveFile.State + 0x2A2C]), v => { save.Data[SaveFile.State + 0x2A2C] = (byte)v; save.Data[SaveFile.State + 0xE6] = (byte)(4 - (v - 1) / 2); }, null),
                form.Stat("Money", 0, 9999, () => save == null ? 0 : (int)Math.Min(9999, GameFile.Get32(save.Data, SaveFile.State + 0x2C50)), v => GameFile.Put32(save.Data, SaveFile.State + 0x2C50, (uint)v), null));
            return Form.Columns(new double[] { -1, -1 }, Form.Card("Experience points", points), Form.Card("Condition and money", state));
        }

        // ---------- list and current player ----------
        void Fill()
        {
            filling = true; list.Items.Clear(); if (rosterMode) { FillRoster(); filling = false; Buttons(); return; }
            if (loose.Count > 0) { Head("From passwords"); foreach (var p in loose) Item(p); }
            var prog = inSave.Where(p => p.InProgress).ToList(); if (prog.Count > 0) { Head("Success game in progress"); foreach (var p in prog) Item(p); }
            if (careers.Count > 0) { Head("MLB Life careers"); foreach (var p in careers) Item(p); }
            if (save != null) { var done = inSave.Where(p => !p.InProgress).OrderBy(p => p.Slot).ToList(); Head("Success players in your save"); foreach (var p in done) Item(p); if (done.Count == 0) Head("No finished Success players yet", false); }
            filling = false; Buttons();
        }
        void Head(string t, bool bold = true) { var x = Form.Text(t, 12, bold, "Soft"); list.Items.Add(new ListBoxItem { Content = x, IsHitTestVisible = false, Focusable = false }); }
        void Item(Player p) { var i = new ListBoxItem { Tag = p }; Label(i); list.Items.Add(i); if (p == current) list.SelectedItem = i; }
        static void Label(ListBoxItem i) { var p = (Player)i.Tag; i.Content = Form.Stack(Form.Text(p.FullName + ((p.Slot >= 0 || p.InProgress || p.Life != null) && p.Changed ? "  \u2022" : ""), 14, true), Form.Text(p.Summary, 12, false, "Soft")); System.Windows.Automation.AutomationProperties.SetName(i, p.FullName); }

        void Show(Player p)
        {
            if (eyesMode && rosterMode) { current = p; ShowEyes(p); Buttons(); return; }
            current = p; editor.Visibility = p == null ? Visibility.Collapsed : Visibility.Visible; empty.Visibility = p == null ? Visibility.Visible : Visibility.Collapsed;
            successTab.Visibility = p != null && p.InProgress ? Visibility.Visible : Visibility.Collapsed; lifeTab.Visibility = p != null && p.Life != null ? Visibility.Visible : Visibility.Collapsed; foreach (var t in new[] { successTab, lifeTab }) if (t.IsSelected && t.Visibility != Visibility.Visible) tabs.SelectedIndex = 0;
            if (p != null) { form.Load(p); advanced.Fill(p); Refresh(); ShowReal(p); } Buttons();
        }
        void Edited() { if (Real(current) != null) rosterTouched = true; Refresh(); foreach (ListBoxItem i in list.Items) if (i.Tag == current) Label(i); Buttons(); if (tabs.SelectedIndex != tabs.Items.Count - 1) advanced.Fill(current); }
        void Refresh()
        {
            var p = current; name.Text = p.FullName; summary.Text = p.Summary; string bad = p.Problem(); problem.Text = bad ?? ""; problem.Visibility = bad == null ? Visibility.Collapsed : Visibility.Visible;
            passwordPanel.Visibility = p.InProgress ? Visibility.Collapsed : Visibility.Visible;
            byte[] v = Password.Encode((Real(p) != null || p.Life != null ? Own(p) : p).F, p.Key); password.Text = bad == null ? Password.Format(v) : ""; bool fits = v.Length <= Password.MaxLength;
            length.Text = bad != null ? "No password until the problem above is fixed." : v.Length + " of " + Password.MaxLength + " characters." + (fits ? "" : " Too long for the game's password screen. Take off some abilities or pitches, or add the player to your save instead.");
            length.Foreground = Form.Brush(fits && bad == null ? "Soft" : "Red"); copyButton.IsEnabled = exportButton.IsEnabled = fits && bad == null;
        }
        bool SuccessTouched { get { return save != null && inSave.Any(p => p.InProgress) && Enumerable.Range(SaveFile.SuccessAt, SaveFile.SuccessSize).Any(i => save.Data[i] != successBefore[i - SaveFile.SuccessAt]); } }
        byte[] successBefore;
        bool Unsaved() { return save != null && (MainTouched || careers.Any(p => p.Changed)); }
        bool MainTouched { get { return removed.Count > 0 || inSave.Any(p => p.Changed) || SuccessTouched; } }
        void Buttons()
        {
            int n = inSave.Count(p => p.Changed) + careers.Count(p => p.Changed) + removed.Count; writeButton.IsEnabled = Unsaved(); writeButton.Content = n > 0 ? "Save to game (" + n + ")" : "Save to game";
            var p2 = current; addButton.Visibility = p2 != null && p2.Slot < 0 && !p2.InProgress ? Visibility.Visible : Visibility.Collapsed; addButton.Content = p2 != null && p2.Life != null ? "Copy to my players" : "Add to save"; addButton.IsEnabled = save != null; modButton.IsEnabled = league != null; teamButton.IsEnabled = league != null && save != null; deleteButton.Visibility = p2 != null && !p2.InProgress && p2.Life == null && Real(p2) == null ? Visibility.Visible : Visibility.Collapsed;
            deleteButton.Content = p2 != null && p2.Slot < 0 ? "Remove from list" : "Delete"; revertButton.IsEnabled = p2 != null && (!p2.F.SequenceEqual(p2.Original) || p2.Life != null && p2.Changed);
            saveInfo.Text = save == null ? "No save open. Passwords work without one." : inSave.Count(p => !p.InProgress && p.Pitcher) + " of 90 pitchers, " + inSave.Count(p => !p.InProgress && !p.Pitcher) + " of 110 hitters" + (careers.Count > 0 ? ", " + careers.Count + (careers.Count == 1 ? " career" : " careers") : "");
        }
        void Say(string s, bool bad = false) { status.Text = s; status.Foreground = Form.Brush(bad ? "Red" : "Ink"); }

        // ---------- passwords ----------
        void Keys(object o, KeyEventArgs e) { if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return; if (e.Key == Key.S) { e.Handled = true; if (writeButton.IsEnabled) WriteSave(); } if (e.Key == Key.V && !(Keyboard.FocusedElement is TextBox && !((TextBox)Keyboard.FocusedElement).IsReadOnly)) { e.Handled = true; Paste(); } }
        void Paste() { string t = ""; try { t = Clipboard.GetText(); } catch { } if (t.Trim().Length == 0) { Say("The clipboard has no text. Copy a password first.", true); return; } Take(t, "the clipboard"); }
        public bool Take(string text, string from)
        {
            try { var p = Player.FromPassword(Password.DecodeText(text)); if (rosterMode) Mode(false); loose.Add(p); current = p; Fill(); Show(p); Say("Read " + p.FullName + " from " + from + "."); return true; }
            catch (PasswordException e) { Say(e.Message, true); return false; }
        }
        string PlayersFolder() { if (save != null) { int at = save.Path.IndexOf(@"\UserData\", StringComparison.OrdinalIgnoreCase); if (at > 0) return save.Path.Substring(0, at) + @"\UserData\Players"; } return null; }
        void Import()
        {
            var d = new OpenFileDialog { Filter = "Player passwords (*.txt)|*.txt|All files|*.*", Multiselect = true, Title = "Import player passwords" }; string f = PlayersFolder(); if (f != null && Directory.Exists(f)) d.InitialDirectory = f;
            if (d.ShowDialog(this) == true) foreach (string x in d.FileNames) try { if (new FileInfo(x).Length > 65536) { Say(System.IO.Path.GetFileName(x) + " is too big to be a password.", true); break; } if (!Take(File.ReadAllText(x), System.IO.Path.GetFileName(x))) break; } catch (IOException e) { Say(e.Message, true); break; }
        }
        void CopyPassword() { try { Clipboard.SetText(password.Text.Replace("\n", "\r\n")); Say("Copied. In the game, open My Data > Password Input and press Ctrl+V."); } catch (Exception e) { Say("Windows did not let the editor use the clipboard: " + e.Message, true); } }
        void Export()
        {
            var d = new SaveFileDialog { Filter = "Player password (*.txt)|*.txt", FileName = string.Concat(current.FullName.Split(System.IO.Path.GetInvalidFileNameChars())) + ".txt", Title = "Export the password" };
            string f = PlayersFolder(); if (f != null) try { Directory.CreateDirectory(f); d.InitialDirectory = f; } catch { }
            if (d.ShowDialog(this) == true) try { File.WriteAllText(d.FileName, password.Text + "\n", new UTF8Encoding(false)); Say("Exported to " + d.FileName + ". The game's password screen lists the files in its Players folder under Import."); } catch (Exception e) { Say(e.Message, true); }
        }
        void NewPlayer() { var p = Player.New(); loose.Add(p); current = p; Fill(); Show(p); tabs.SelectedIndex = 0; Say("A new, average player. Set a name and the stats, then copy the password or add the player to your save."); }

        // ---------- the save ----------
        public void Start(string path)
        {
            string last = null; try { if (File.Exists(SettingsPath)) last = File.ReadAllText(SettingsPath).Trim(); } catch { }
            if (path == null && last != null && File.Exists(last)) path = last;
            if (path != null) { OpenPath(path); return; }
            Say("Looking for the game's save\u2026"); var find = new System.Threading.Thread(() => { var found = Game.FindUserData(); Dispatcher.BeginInvoke(new Action(() => { if (save != null) return; if (found.Count == 0) Say("No save found. Use Open save\u2026, or paste a password."); else OpenPath(Game.SavesIn(found[0])[0].Value); })); }); find.IsBackground = true; find.Start();
        }
        void Browse() { var d = new OpenFileDialog { Filter = "MLB Power Pros 2008 saves|pm3usma.dat;pm3usmy?.dat|All files|*.*", Title = "Open the game's save" }; if (d.ShowDialog(this) == true && Leave()) OpenPath(d.FileName); }
        bool Leave() { return !Unsaved() || Ask("Drop your changes?", "Your changes to this save have not been written to the game yet.", "Drop changes"); }
        void SwitchTo(SaveChoice c) { if (save != null && c.Path == save.Path) return; if (Leave()) OpenPath(c.Path); else SelectSave(); }
        void Reload() { if (save != null && Leave()) OpenPath(save.Path); }
        void SelectSave() { filling = true; saves.SelectedItem = saves.Items.Cast<SaveChoice>().FirstOrDefault(x => x.Path == save.Path); filling = false; }

        public bool OpenPath(string path)
        {
            string career = null, file = System.IO.Path.GetFileName(path).ToLowerInvariant(); if (file.StartsWith("pm3usmy")) { career = path; path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path), "pm3usma.dat"); if (!File.Exists(path)) { Say("An MLB Life career needs the main save (pm3usma.dat) next to it.", true); return false; } }
            SaveFile s; try { s = SaveFile.Load(path); } catch (Exception e) { Say(e.Message, true); return false; }
            save = s; removed.Clear(); inSave.Clear(); successBefore = s.Data.Skip(SaveFile.SuccessAt).Take(SaveFile.SuccessSize).ToArray(); string trouble = LoadCareers(path);
            for (int i = 0; i < SaveFile.Slots; i++) if (s.Used(i)) inSave.Add(new Player(s.GetSlot(i)) { Slot = i });
            if (s.SuccessInProgress) inSave.Insert(0, new Player(Record.ToFields(s.Data, SaveFile.State)) { InProgress = true });
            filling = true; saves.Items.Clear(); int at = path.IndexOf(@"\UserData\", StringComparison.OrdinalIgnoreCase); var known = at > 0 ? Game.SavesIn(path.Substring(0, at) + @"\UserData") : new List<KeyValuePair<string, string>>();
            foreach (var k in known) saves.Items.Add(new SaveChoice { Name = k.Key, Path = k.Value }); if (!known.Any(k => string.Equals(k.Value, path, StringComparison.OrdinalIgnoreCase))) saves.Items.Add(new SaveChoice { Name = System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(path)) + "\\" + System.IO.Path.GetFileName(path), Path = path });
            saves.SelectedItem = saves.Items.Cast<SaveChoice>().First(x => string.Equals(x.Path, path, StringComparison.OrdinalIgnoreCase)); saves.ToolTip = path; filling = false;
            if (current != null && !loose.Contains(current) && Real(current) == null) current = null; if (career != null) { if (rosterMode) Mode(false); current = careers.FirstOrDefault(p => string.Equals(p.Life.Path, career, StringComparison.OrdinalIgnoreCase)); } if (current == null && !rosterMode) current = careers.Concat(inSave).FirstOrDefault(); sources.Items.Clear(); if (rosterMode) Sources(null); Fill(); Show(current);
            if (!Testing) try { File.WriteAllText(SettingsPath, path); } catch { }
            if (trouble != null) Say(trouble, true); else Say(Game.Running ? "The game is running. You can look around, but close it before you save." : "Opened " + path); return true;
        }
        void AddToSave()
        {
            string bad = current.Problem(); if (bad != null) { Say(bad, true); return; }
            if (current.Life != null) { var c = Own(current); loose.Add(c); current = c; Fill(); Show(c); Say("A copy of " + c.FullName + " to use as a player of your own. Copy the password or add the player to your save."); return; }
            if (Real(current) != null) { if (Put(Own(current))) { Buttons(); Say(current.FullName + " will be in the game after you press Save to game."); } return; }
            int slot = SaveFile.FreeSlot(current.Pitcher, i => inSave.Any(p => p.Slot == i)); if (slot < 0) { Say("Your save has no room left for " + (current.Pitcher ? "pitchers" : "hitters") + ".", true); return; }
            current.Slot = slot; current.Added = true; loose.Remove(current); inSave.Add(current); Fill(); Show(current); Say(current.FullName + " will be in the game after you press Save to game.");
        }
        void Delete()
        {
            var p = current; if (p.Slot < 0) loose.Remove(p); else { if (!p.Added) removed.Add(p.Slot); inSave.Remove(p); Say(p.FullName + " is gone once you press Save to game. Reload brings the player back until then."); }
            current = null; Fill(); Show(inSave.Concat(loose).FirstOrDefault()); Fill();
        }
        void Revert() { current.F = (byte[])current.Original.Clone(); if (current.Life != null) current.Life.Undo(); form.Load(current); Edited(); advanced.Fill(current); }

        public void WriteSave()
        {
            if (save == null) return;
            foreach (var p in inSave.Concat(careers).Where(x => x.Changed)) { string bad = p.Problem(); if (bad != null && !p.InProgress) { if (rosterMode) Mode(false); current = p; Fill(); Show(p); Say(p.FullName + ": " + bad, true); return; } }
            if (Game.Running) { Say("Close the game first. It would write over your changes the next time it saves.", true); return; }
            byte[] before = (byte[])save.Data.Clone(); bool main = MainTouched; var lives = careers.Where(p => p.Changed).ToList(); var was = lives.Select(p => (byte[])p.Life.Data.Clone()).ToList();
            try
            {
                if (main) save.Fresh(); foreach (var p in lives) p.Life.Fresh();   // nothing is written if any of the files is newer than what is open here
                foreach (var p in inSave.Where(x => !x.InProgress && SaveFile.PitcherSlot(x.Slot) != x.Pitcher).ToList())   // pitchers and hitters have their own slots
                {
                    int to = SaveFile.FreeSlot(p.Pitcher, i => inSave.Any(q => q.Slot == i)); if (to < 0) throw new SaveException("Your save has no room left for " + (p.Pitcher ? "pitchers" : "hitters") + ".");
                    if (!p.Added) removed.Add(p.Slot); p.Slot = to; p.Added = true;
                }
                foreach (int i in removed) if (!inSave.Any(p => p.Slot == i)) save.SetSlot(i, null);
                foreach (var p in inSave.Where(x => x.Changed)) if (p.InProgress) Record.Apply(save.Data, SaveFile.State, p.Original, p.F); else save.SetSlot(p.Slot, p.F);
                string backup = main ? save.Write() : null;
                foreach (var p in inSave) { p.Original = (byte[])p.F.Clone(); p.Added = false; } removed.Clear(); successBefore = save.Data.Skip(SaveFile.SuccessAt).Take(SaveFile.SuccessSize).ToArray();
                before = (byte[])save.Data.Clone(); foreach (var p in lives) { p.Life.Apply(p.Original, p.F); string b = p.Life.Write(); was[lives.IndexOf(p)] = (byte[])p.Life.Data.Clone(); p.Original = (byte[])p.F.Clone(); backup = backup ?? b; }
                Fill(); Show(current); Say("Saved. The save as it was before is in " + backup);
            }
            catch (Exception e) { bool some = main && !MainTouched || lives.Any(p => !p.Changed); save.Data = before; for (int i = 0; i < lives.Count; i++) lives[i].Life.Data = was[i]; Buttons(); Say((some ? "Only a part was saved. " : "Nothing was saved. ") + e.Message, true); }
        }

        // ---------- small things ----------
        static void Dock(DockPanel p, UIElement c, System.Windows.Controls.Dock d) { DockPanel.SetDock(c, d); p.Children.Add(c); }
        Button Make(string text, Action run, bool main) { var b = new Button { Content = text }; if (main) b.Style = (System.Windows.Style)Application.Current.Resources["Main"]; b.Click += (s, e) => run(); return b; }
        public static bool Testing; public bool Quiet; bool Ask(string title, string text, string yes) { if (Quiet) return true; var t = Form.Text(text, 14); t.MaxWidth = 400; return Dialog(title, yes, t); }
        bool Dialog(string title, string yes, params UIElement[] body)
        {
            var w = new Window { Title = title, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Background = Form.Brush("Card"), FontFamily = FontFamily };
            var go = Make(yes, () => w.DialogResult = true, true); var stay = Make("Cancel", () => w.DialogResult = false, false); stay.IsCancel = true; stay.Margin = new Thickness(8, 0, 0, 0); var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) }; row.Children.Add(go); row.Children.Add(stay);
            w.Content = new Border { Padding = new Thickness(22), Child = Form.Stack(body.Concat(new UIElement[] { row }).ToArray()) }; return w.ShowDialog() == true;
        }
        static ImageSource Ball()
        {
            var g = new DrawingGroup(); var red = new Pen(Brushes.Firebrick, 5); g.Children.Add(new GeometryDrawing(Brushes.White, new Pen(Brushes.DarkSlateGray, 4), new EllipseGeometry(new Point(50, 50), 46, 46)));
            g.Children.Add(new GeometryDrawing(null, red, Geometry.Parse("M 22,14 Q 46,50 22,86"))); g.Children.Add(new GeometryDrawing(null, red, Geometry.Parse("M 78,14 Q 54,50 78,86")));
            var v = new DrawingVisual(); using (var c = v.RenderOpen()) { c.PushTransform(new ScaleTransform(0.64, 0.64)); c.DrawDrawing(g); } var b = new System.Windows.Media.Imaging.RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b;
        }
        public void OpenTab(int i) { tabs.SelectedIndex = i; } public Player Current { get { return current; } } public IEnumerable<Player> InSave { get { return inSave; } } public string Status { get { return status.Text; } }
        public void Pick(Player p) { current = p; Fill(); Show(p); } public void DoAdd() { AddToSave(); } public void DoDelete() { Delete(); } public void SetSuccess(int at, int v) { save.Put16(SaveFile.State + at, v); } public void Touch() { form.Load(current); Edited(); }
    }

    /// <summary>All raw numbers, for what the other pages do not cover.</summary>
    public class DataGridLike
    {
        public readonly FrameworkElement View; readonly List<TextBox> boxes = new List<TextBox>(); Player p; bool filling;
        public DataGridLike(Form form)
        {
            var grid = new WrapPanel();
            for (int i = 0x4C; i < Fields.Save; i++)
            {
                int k = i, top = (1 << Fields.Width[k]) - 1; string n = Info.FieldName(k); var b = new TextBox { Width = 46, TextAlignment = TextAlignment.Right }; System.Windows.Automation.AutomationProperties.SetName(b, "Field " + k.ToString("X2") + " " + n); boxes.Add(b);
                b.TextChanged += (s, e) => { if (filling || p == null) return; int v; if (int.TryParse(b.Text, out v) && v >= 0 && v <= top) { p.F[k] = (byte)v; b.BorderBrush = Form.Brush("Line"); form.Refresh(); if (form.Changed != null) form.Changed(); } else b.BorderBrush = Form.Brush("Red"); };
                var l = Form.Text(k.ToString("X2") + "  " + n, 12, false, n == "Unknown" ? "Red" : "Soft"); l.ToolTip = "0 to " + top + (k >= Fields.Password ? ". Kept only in the save." : ""); l.TextWrapping = TextWrapping.NoWrap; l.TextTrimming = TextTrimming.CharacterEllipsis;
                var r = Form.Columns(new double[] { 176, 46 }, l, b); r.Margin = new Thickness(0, 0, 22, 5); grid.Children.Add(r);
            }
            var note = Form.Text("Every number the game stores for a player, names aside. Nobody has worked out the red ones, so change them only to experiment. Fields DB and up exist only in the save.", 13, false, "Soft"); note.Margin = new Thickness(0, 0, 0, 12);
            View = Form.Card(null, Form.Stack(note, grid));
        }
        public void Fill(Player x) { p = x; if (x == null) return; filling = true; for (int i = 0; i < boxes.Count; i++) { string t = x.F[0x4C + i].ToString(); if (boxes[i].Text != t) { boxes[i].Text = t; boxes[i].BorderBrush = Form.Brush("Line"); } } filling = false; }
    }
}
