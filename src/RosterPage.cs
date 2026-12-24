// The parts of the window for MLB Life careers and for rosters of real MLB seasons.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace PlayerEditor
{
    class Source { public int Year; public string Folder; public override string ToString() { return Folder == null ? "Season " + Year : "Saved: " + System.IO.Path.GetFileName(Folder); } }

    public partial class MainWindow
    {
        // ---------- MLB Life ----------
        readonly List<Player> careers = new List<Player>(); TabItem lifeTab;
        string LoadCareers(string mainSave)
        {
            careers.Clear(); string trouble = null;
            foreach (string f in LifeFile.Beside(mainSave)) try { var l = LifeFile.Load(f); careers.Add(new Player(l.GetPlayer()) { Life = l }); } catch (Exception e) { trouble = System.IO.Path.GetFileName(f) + ": " + e.Message; } return trouble;
        }
        UIElement LifePage()
        {
            Func<LifeFile> life = () => form.P.Life;
            Func<string, Func<int>, Action<int>, int, bool, FrameworkElement> amount = (n, get, set, unit, minus) => Form.Row(n, form.Input(n, 16, () => life() == null ? "" : ((long)get() * unit).ToString("N0", CultureInfo.InvariantCulture), t =>
            {
                long v; if (life() == null || !long.TryParse(t.Replace("$", "").Trim(), NumberStyles.AllowThousands | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v)) return false; v = v / unit; if (v > LifeFile.Most || v < (minus ? -LifeFile.Most : 0)) return false; set((int)v); return true;
            }));
            var money = Form.Stack(amount("Money ($)", () => life().Money, v => life().Money = v, 100, true), amount("Yearly salary ($)", () => life().Salary, v => life().Salary = v, 100, false), amount("Fans", () => life().Fans, v => life().Fans = v, 1, false), Form.Text("Up to $999,999,900 and 9,999,999 fans. The game counts money in hundreds of dollars.", 12, false, "Soft"));
            var body = Form.Stack(form.Stat("Vitality", 0, 100, () => life() == null ? 0 : Math.Min(100, life().Vitality), v => life().Vitality = v, null), form.Stat("Fatigue", 0, 100, () => life() == null ? 0 : Math.Min(100, life().Fatigue), v => life().Fatigue = v, null));
            return Form.Columns(new double[] { -1, -1 }, Form.Card("Money and fans", money), Form.Card("Condition", body));
        }

        // ---------- rosters ----------
        bool rosterMode, rosterTouched; League league; Web web; Thread work; ToggleButton mineButton, rosterButton; UIElement minePanel, rosterPanel, rosterFoot; ComboBox sources, clubs; Button getButton, modButton, teamButton; ProgressBar bar; TextBlock barText, facts; TextBox find; Image photo; Border photoFrame;
        readonly Dictionary<Player, Pro> pros = new Dictionary<Player, Pro>();
        Pro Real(Player p) { Pro x; return p != null && pros.TryGetValue(p, out x) ? x : null; }

        UIElement ModeSwitch()
        {
            var g = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 10) }; var style = (System.Windows.Style)Application.Current.Resources["Good"];
            mineButton = new ToggleButton { Content = "My players", Style = style, IsChecked = true }; rosterButton = new ToggleButton { Content = "Modern rosters", Style = style };
            foreach (var b in new[] { mineButton, rosterButton }) { b.Padding = new Thickness(4, 8, 4, 8); b.Margin = new Thickness(0, 0, b == mineButton ? 6 : 0, 0); b.FontWeight = FontWeights.SemiBold; g.Children.Add(b); } mineButton.Click += (s, e) => Mode(false); rosterButton.Click += (s, e) => Mode(true); return g;
        }
        public void Mode(bool roster)
        {
            rosterMode = roster; mineButton.IsChecked = !roster; rosterButton.IsChecked = roster; minePanel.Visibility = roster ? Visibility.Collapsed : Visibility.Visible; rosterPanel.Visibility = rosterFoot.Visibility = roster ? Visibility.Visible : Visibility.Collapsed;
            if (roster && sources.Items.Count == 0) Sources(null); current = roster ? null : careers.Concat(inSave).Concat(loose).FirstOrDefault(); Fill(); if (!roster && eyesMode) { Eyes(false); eyesPage.Visibility = Visibility.Collapsed; } if (roster) First(); else Show(current);
        }
        void First() { var p = Shown().Select(s => s.Who.P).FirstOrDefault(); current = p; Fill(); Show(p); }

        UIElement RosterPanel()
        {
            sources = new ComboBox { Margin = new Thickness(0, 0, 6, 0) }; System.Windows.Automation.AutomationProperties.SetName(sources, "Season"); getButton = Make("Get rosters", GetRosters, true); getButton.Padding = new Thickness(8, 6, 8, 6); sources.SelectionChanged += (s, e) => { var x = sources.SelectedItem as Source; if (work == null) getButton.Content = x != null && x.Folder != null ? "Open" : "Get rosters"; };
            bar = new ProgressBar { Height = 6, Maximum = 1, Margin = new Thickness(0, 8, 0, 4), Visibility = Visibility.Collapsed, Foreground = Form.Brush("Blue") }; barText = Form.Text("", 12, false, "Soft"); barText.Visibility = Visibility.Collapsed; barText.Margin = new Thickness(2, 4, 0, 0); System.Windows.Automation.AutomationProperties.SetName(bar, "Progress");
            clubs = new ComboBox { Margin = new Thickness(0, 8, 0, 0), Visibility = Visibility.Collapsed }; System.Windows.Automation.AutomationProperties.SetName(clubs, "Team"); clubs.SelectionChanged += (s, e) => { if (filling || clubs.SelectedItem == null) return; if (find.Text.Length > 0) { filling = true; find.Text = ""; filling = false; } First(); };
            find = new TextBox { Margin = new Thickness(0, 0, 0, 10), Visibility = Visibility.Collapsed, ToolTip = "Finds a player on any team" }; System.Windows.Automation.AutomationProperties.SetName(find, "Find a player"); find.TextChanged += (s, e) => { if (filling) return; if (eyesMode) NextEyes(null); else Fill(); };
            var p = Form.Stack(Form.Columns(new double[] { -1, 104 }, sources, getButton), bar, barText, clubs, EyesSwitch(), FindRow()); p.Margin = new Thickness(0, 0, 0, 4); p.Visibility = Visibility.Collapsed; rosterPanel = p; return p;
        }
        FrameworkElement findRow; UIElement FindRow() { var l = Form.Text("Find", 12, false, "Soft"); l.Margin = new Thickness(2, 0, 0, 10); findRow = Form.Columns(new double[] { 38, -1 }, l, find); findRow.Visibility = Visibility.Collapsed; find.Visibility = Visibility.Visible; return findRow; }
        UIElement RosterFoot()
        {
            modButton = Make("Save as roster mod\u2026", AskMod, true); teamButton = Make("Add team to my save", AddTeam, false); teamButton.Margin = new Thickness(0, 6, 0, 0); foreach (var b in new[] { modButton, teamButton }) b.IsEnabled = false;
            var s = Form.Stack(modButton, teamButton); s.Margin = new Thickness(0, 10, 0, 0); s.Visibility = Visibility.Collapsed; rosterFoot = s; return s;
        }

        string Mods { get { int at = save == null ? -1 : save.Path.IndexOf(@"\UserData\", StringComparison.OrdinalIgnoreCase); if (at < 0) return null; string f = RosterMod.ModsFolder(save.Path.Substring(0, at) + @"\UserData"); return Directory.Exists(f) ? f : null; } }
        void Sources(string pick)
        {
            sources.Items.Clear(); for (int y = League.Latest; y >= 2015; y--) sources.Items.Add(new Source { Year = y });
            if (Mods != null) foreach (string f in Directory.GetDirectories(Mods).Where(f => RosterMod.Mine(f) && File.Exists(RosterMod.PackPath(f)))) sources.Items.Insert(0, new Source { Folder = f }); sources.SelectedItem = sources.Items.Cast<Source>().First(x => pick == null ? x.Folder == null : x.Folder == pick);
        }

        void GetRosters()
        {
            if (work != null) { web.Stop = true; barText.Text = "Stopping\u2026"; getButton.IsEnabled = false; return; }
            var x = (Source)sources.SelectedItem; if (rosterTouched && !Ask("Replace this roster?", "You have changed players in the roster that is open and have not saved it as a mod.", "Replace it")) return;
            if (x.Folder != null)
            {
                try { int y = RosterMod.Season(x.Folder); Take(Pack.Read(File.ReadAllBytes(RosterMod.PackPath(x.Folder)), y, Pack.ClubNames)); Say("Opened the roster \"" + System.IO.Path.GetFileName(x.Folder) + "\"."); } catch (Exception e) { Say(e.Message, true); } return;
            }
            Work(x.Year, "Starting", l => { Take(l); int seen = l.Everyone.Count(p => p.Look != null && p.Look.Found); Say(l.Everyone.Count() + " players on 30 teams. " + seen + " have looks matched to a portrait" + (l.Missing.Count > 0 ? ". Not available: " + string.Join("; ", l.Missing) : "") + ". Check eyes lets you compare them. Nothing is in the game until you save it as a mod."); rosterTouched = false; });
        }
        /// <summary>Makes the rosters of a season in the background and hands them over.</summary>
        void Work(int year, string first, Action<League> then)
        {
            var mine = web = new Web(Generator.Cache); getButton.Content = "Stop"; bar.Value = 0; bar.Visibility = barText.Visibility = Visibility.Visible; barText.Text = first + "\u2026"; sources.IsEnabled = readButton.IsEnabled = false; long last = 0;
            work = new Thread(() =>
            {
                League l = null; string bad = null; try { l = Generator.Make(mine, year, true, (t, part) => { long now = Environment.TickCount; if (now - last < 60) return; last = now; Dispatcher.BeginInvoke(new Action(() => { if (work == null) return; bar.Value = part; if (!mine.Stop) barText.Text = t; })); }); }
                catch (OperationCanceledException) { bad = "Stopped."; } catch (WebProblem e) { bad = "The rosters could not be fetched. " + e.Message; } catch (Exception e) { bad = "Something went wrong while making the rosters: " + e.Message; }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    work = null; bar.Visibility = barText.Visibility = Visibility.Collapsed; var x = sources.SelectedItem as Source; getButton.Content = x != null && x.Folder != null ? "Open" : "Get rosters"; getButton.IsEnabled = sources.IsEnabled = readButton.IsEnabled = true; if (bad != null) { Say(bad, bad != "Stopped."); return; } then(l);
                }));
            }) { IsBackground = true }; work.Start();
        }
        public bool Working { get { return work != null; } }

        public void Take(League l)
        {
            league = l; rosterTouched = false; pros.Clear(); foreach (var p in l.Everyone) { p.P.YearShift = l.Year - 2008; pros[p.P] = p; }
            filling = true; clubs.Items.Clear(); foreach (var c in l.Clubs.OrderBy(c => c.Name)) clubs.Items.Add(c); var free = new Club { Name = "Free agents" }; free.Seats.AddRange(l.FreeAgents.OrderByDescending(p => p.Value).Select(p => new Seat { Who = p, Majors = true })); if (free.Seats.Count > 0) clubs.Items.Add(free);
            clubs.SelectedIndex = 0; clubs.Visibility = findRow.Visibility = eyesButton.Visibility = Visibility.Visible; if (eyesMode) { eyesMode = false; Eyes(false); } find.Text = ""; filling = false; Mode(true);
        }
        IEnumerable<Seat> Shown()
        {
            if (league == null) return new Seat[0]; string t = League.Plain(find.Text); if (t.Length >= 2) return league.Clubs.SelectMany(c => c.Seats).Concat(league.FreeAgents.Select(p => new Seat { Who = p })).Where(s => League.Plain(s.Who.P.FullName).Contains(t)).Take(60);
            var club = clubs.SelectedItem as Club; return club == null ? new Seat[0] : club.Seats.AsEnumerable();
        }
        void FillRoster()
        {
            if (league == null) { Head("Pick a season and press Get rosters.", false); return; } if (eyesMode) { FillEyes(); return; }
            var s = Shown().ToList(); if (League.Plain(find.Text).Length >= 2) { Head(s.Count == 0 ? "Nobody by that name" : "Found"); foreach (var x in s) Item(x.Who.P); return; }
            var club = clubs.SelectedItem as Club; if (club == null) return; if (club.Name == "Free agents") { Head("Free agents"); foreach (var x in s) Item(x.Who.P); return; }
            string[] title = { "Starting pitchers", "Bullpen", "Hitters", "Minors" }; for (int g = 0; g < 4; g++) { var part = s.Where(x => (!x.Majors ? 3 : x.Duty == 0 ? 0 : x.Duty == 5 ? 2 : 1) == g).ToList(); if (part.Count == 0) continue; Head(title[g]); foreach (var x in part) Item(x.Who.P); }
        }
        /// <summary>The season behind the ratings, in one line.</summary>
        string Facts(Pro p)
        {
            if (p == null) return ""; var c = CultureInfo.InvariantCulture; var r = new List<string>(); if (p.HitNow != null && (!p.Pitcher || p.TwoWay) && p.HitNow.G("atBats") > 0) { var h = p.HitNow; r.Add(string.Format(c, "{0}, {1} HR, {2} RBI, {3} SB in {4} PA", (h.G("hits") / h.G("atBats")).ToString(".000", c), h.G("homeRuns"), h.G("rbi"), h.G("stolenBases"), h.G("plateAppearances"))); }
            if (p.PitchNow != null && p.Pitcher && p.PitchNow.G("inningsPitched") > 0) { var h = p.PitchNow; r.Add(string.Format(c, "{0:0.00} ERA, {1} K, {2} BB in {3:0.#} innings", 9 * h.G("earnedRuns") / h.G("inningsPitched"), h.G("strikeOuts"), h.G("baseOnBalls"), h.G("inningsPitched"))); }
            if (p.Id < 0) return ""; return league.Year + ": " + (r.Count > 0 ? string.Join("; ", r) : "no major league games") + (p.MinorShare > .5 ? ". Rated mostly from the minors" : "") + (p.Look == null || !p.Look.Found ? ". No portrait found, so the looks are plain" : "");
        }

        /// <summary>A player of a career or a roster as a player of your own.</summary>
        static Player Own(Player p) { var f = (byte[])p.F.Clone(); f[0x4C] = 0x10; f[0x4D] = 0x68; f[0x4E] = 3; f[0x4F] = 1; f[0x51] = 5; f[0x55] = 3; return Player.FromPassword(f); }
        void AddTeam()
        {
            var club = clubs.SelectedItem as Club; if (club == null || save == null) return; var who = club.Seats.Where(s => s.Majors).Select(s => s.Who.P).Take(25).ToList(); if (club.Name == "Free agents") { Say("Pick a team first.", true); return; }
            int p = who.Count(x => x.Pitcher), h = who.Count - p, freeP = Enumerable.Range(0, SaveFile.Slots).Count(i => SaveFile.PitcherSlot(i) && !inSave.Any(x => x.Slot == i)), freeH = Enumerable.Range(0, SaveFile.Slots).Count(i => !SaveFile.PitcherSlot(i) && !inSave.Any(x => x.Slot == i));
            if (p > freeP || h > freeH) { Say("Your save has room for " + freeP + " more pitchers and " + freeH + " more hitters; this team needs " + p + " and " + h + ".", true); return; }
            if (!Ask("Add " + club.Name + "?", "This adds the team's 25 players to the players you can use in the game, next to your own.", "Add 25 players")) return; foreach (var x in who) Put(Own(x)); Fill(); Say("The 25 players will be in the game after you press Save to game.");
        }
        bool Put(Player p) { int slot = SaveFile.FreeSlot(p.Pitcher, i => inSave.Any(q => q.Slot == i)); if (slot < 0) { Say("Your save has no room left for " + (p.Pitcher ? "pitchers" : "hitters") + ".", true); return false; } p.Slot = slot; p.Added = true; inSave.Add(p); return true; }

        void AskMod()
        {
            if (league == null) return; if (Mods == null) { Say("Open the game's save first, so the editor knows where the game keeps its mods.", true); return; }
            var x = sources.SelectedItem as Source; var name = new TextBox { Text = x != null && x.Folder != null ? System.IO.Path.GetFileName(x.Folder) : league.Year + " MLB (Player Editor)", MinWidth = 380, MaxLength = 60 }; System.Windows.Automation.AutomationProperties.SetName(name, "Name of the mod");
            var start = new CheckBox { Content = "New Season and MLB Life games start in " + league.Year + (league.Year >= 2022 ? ", with the DH and leagues of that year" : ""), IsChecked = true, Margin = new Thickness(0, 12, 0, 0) };
            var text = Form.Text("Afterwards switch it on in the game's launcher under MODS, and any other roster mod off. The game keeps separate saves for it, so your normal saves and careers stay as they are.", 13, false, "Soft"); text.MaxWidth = 460; text.HorizontalAlignment = HorizontalAlignment.Left; text.Margin = new Thickness(0, 14, 0, 0);
            if (Dialog("Save as roster mod", "Save the mod", Form.Text("Name", 13, true), name, start, text)) SaveMod(name.Text.Trim(), start.IsChecked == true);
        }
        public bool SaveMod(string title, bool thatYear)
        {
            foreach (var p in league.Everyone) { string bad = p.P.Problem(); if (bad != null) { current = p.P; Show(p.P); Say(p.P.FullName + ": " + bad, true); return false; } }
            if (!RosterMod.GoodName(title)) { Say("That name does not work as a folder name. Use letters, digits and spaces.", true); return false; } string folder = System.IO.Path.Combine(Mods, title);
            if (RosterMod.Mine(folder) && !Ask("Replace \"" + title + "\"?", "There is already a roster by that name that you saved with this editor.", "Replace it")) return false;
            try { RosterMod.Save(folder, title, league, thatYear); rosterTouched = false; Sources(folder); Say("Saved to " + folder + ". Switch it on in the game's launcher under MODS."); return true; } catch (Exception e) { Say("The mod was not saved. " + e.Message, true); return false; }
        }
        void ShowReal(Player p)
        {
            var x = Real(p); facts.Text = Facts(x); facts.Visibility = facts.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed; var b = x == null || web == null ? null : Generator.Picture(web, x); photo.Source = b; photoFrame.Visibility = b == null ? Visibility.Collapsed : Visibility.Visible;
        }
        public void StartRosters() { GetRosters(); } public void PickTeam(string n) { clubs.SelectedItem = clubs.Items.Cast<Club>().First(c => c.Name == n); } public void Search(string t) { find.Text = t; } public void DoTeam() { AddTeam(); } public void OpenModDialog() { AskMod(); }
        public League Rosters { get { return league; } } public IEnumerable<Player> Careers { get { return careers; } }
    }
}
