// --test window <save copy> <password file> <folder> <report>: drives the real window off-screen and draws each page to a picture.
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PlayerEditor
{
    static class WindowTest
    {
        static void Idle() { Dispatcher.CurrentDispatcher.Invoke(new Action(() => { }), DispatcherPriority.ApplicationIdle); }
        static void Shot(Window w, string file)
        {
            Idle(); w.UpdateLayout(); var b = new RenderTargetBitmap((int)w.ActualWidth, (int)w.ActualHeight, 96, 96, PixelFormats.Pbgra32); var v = (FrameworkElement)w.Content; var d = new DrawingVisual();
            using (var c = d.RenderOpen()) { c.DrawRectangle(w.Background, null, new Rect(0, 0, v.ActualWidth, v.ActualHeight)); c.DrawRectangle(new VisualBrush(v), null, new Rect(0, 0, v.ActualWidth, v.ActualHeight)); } b.Render(d);
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(file)) e.Save(f);
        }
        static void Wait(Func<bool> until, int seconds) { var end = DateTime.UtcNow.AddSeconds(seconds); while (!until() && DateTime.UtcNow < end) { Idle(); System.Threading.Thread.Sleep(20); } Idle(); }
        /// <summary>--test rosters <save in a copy of the game's folders> <download cache> <folder> <report>: MLB Life careers and rosters, through the window.</summary>
        public static int Rosters(string[] a)
        {
            var o = new StringWriter(); int bad = 0; string dir = a[2]; var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; app.Resources = Style.Load(); MainWindow.Testing = true; Picks.Path = Path.Combine(dir, "eye-picks.txt"); Action<bool, string> check = (ok, what) => { o.WriteLine((ok ? "ok    " : "WRONG ") + what); if (!ok) bad++; };
            try
            {
                Generator.Cache = a[1]; var w = new MainWindow { Left = -5000, Top = 0, WindowStartupLocation = WindowStartupLocation.Manual, ShowInTaskbar = false, ShowActivated = false, Quiet = true }; w.Show(); check(w.OpenPath(a[0]), "opens the save: " + w.Status); var all = w.Careers.ToList(); check(all.Count == 3, all.Count + " careers: " + string.Join(", ", all.Select(p => p.FullName)));
                foreach (var p in all) { w.Pick(p); for (int i = 0; i < 8; i++) if (i != 5) { w.OpenTab(i); Idle(); } check(!p.Changed, "looking at " + p.FullName + " changes nothing"); } w.Pick(all[1]); w.OpenTab(6); Shot(w, Path.Combine(dir, "life.png"));
                string folder = Path.GetDirectoryName(a[0]); var files = Directory.GetFiles(folder, "pm3usm*.dat").ToDictionary(f => f, f => File.ReadAllBytes(f)); var c = all[1]; c.F[0x73] = 201; c.Life.Money = 1234567; c.Life.Fans = 55555; c.Life.Vitality = 77; w.Touch(); check(c.Changed, "an edited career counts as changed"); w.WriteSave(); o.WriteLine("      " + w.Status);
                var l2 = LifeFile.Load(c.Life.Path); check(l2.GetPlayer()[0x73] == 201 && l2.Money == 1234567 && l2.Fans == 55555 && l2.Vitality == 77, "the career file holds the edits"); check(files.All(f => f.Key == c.Life.Path || File.ReadAllBytes(f.Key).SequenceEqual(f.Value)), "the main save and the other careers are untouched"); w.DoAdd(); check(w.Current != c && w.Current.F[0x73] == 201 && w.Current.Life == null, "a career can be copied to your own players");
                var clock = System.Diagnostics.Stopwatch.StartNew(); w.Mode(true); Shot(w, Path.Combine(dir, "r0-start.png")); w.StartRosters(); Wait(() => clock.ElapsedMilliseconds > 700 || !w.Working, 5); Shot(w, Path.Combine(dir, "r1-working.png")); Wait(() => !w.Working, 200); o.WriteLine("      " + w.Status + " (" + clock.ElapsedMilliseconds / 1000 + " s)"); check(w.Rosters != null, "makes the rosters");
                w.PickTeam("New York Yankees"); Shot(w, Path.Combine(dir, "r2-team.png")); var judge = w.Rosters.Everyone.First(p => p.Last == "Judge").P; w.Pick(judge); string[] n = { "profile", "batting", "pitching", "abilities", "looks" }; for (int i = 0; i < 5; i++) { w.OpenTab(i); Shot(w, Path.Combine(dir, "r3-" + n[i] + ".png")); }
                w.Eyes(true); int open = w.EyesWaiting; Shot(w, Path.Combine(dir, "e1-eyes.png")); w.Height = 640; w.Width = 980; Shot(w, Path.Combine(dir, "e0-small.png")); w.Height = 860; w.Width = 1240; Idle(); check(open > 500, open + " major leaguers to check"); var one = w.Current; int old = one.F[0xDA], hue = one.F[0x57]; w.PickEyes(204, hue >= 6); check(one.F[0xDA] == 204 && one.F[0x57] == (hue + 6) % 12 && Picks.Count == 1 && w.EyesWaiting == open - 1, "a pick changes the player and is remembered"); Shot(w, Path.Combine(dir, "e2-picked.png")); w.Settle(); var two = w.Current; check(two != one && w.EyesWaiting == open - 1, "goes on to the next player");
                var same = (byte[])two.F.Clone(); w.Settle(); check(two.F.SequenceEqual(same) && Picks.Count == 2 && w.Current != two && w.EyesWaiting == open - 2, "Looks right keeps the eyes and remembers them"); w.EyesBack(); w.EyesBack(); check(w.Current == one, "Back"); w.EyesForget(); check(one.F[0xDA] == old && one.F[0x57] == hue && Picks.Count == 1, "forgetting a pick brings the old eyes back"); w.PickEyes(204, hue >= 6); w.Search("judge"); check(w.Current.Last == "Judge", "finds a player"); Shot(w, Path.Combine(dir, "e3-find.png")); w.EyesOrder(1); check(w.EyesWaiting > open, w.EyesWaiting + " with the minors"); w.EyesOrder(5); Shot(w, Path.Combine(dir, "e4-team.png"));
                Picks.Forget(); check(Picks.Count == 2, "the picks are in the file: " + string.Join(" | ", File.ReadAllLines(Picks.Path))); w.Eyes(false); w.PickTeam("New York Yankees"); Shot(w, Path.Combine(dir, "e5-left.png"));
                var team = w.Rosters.Clubs[2].Seats.Select(s => s.Who.P).ToList(); foreach (var p in team) { w.Pick(p); for (int i = 0; i < 8; i++) if (i != 5 && i != 6) { w.OpenTab(i); Idle(); } } check(team.All(p => !p.Changed), "looking at " + team.Count + " generated players changes nothing" + string.Concat(team.Where(p => p.Changed).Take(4).Select(p => "; " + p.FullName + string.Concat(Enumerable.Range(0, p.F.Length).Where(i => p.F[i] != p.Original[i]).Select(i => " " + i.ToString("X2") + ":" + p.Original[i] + ">" + p.F[i]))))); w.OpenTab(0); w.Search("ohtani"); Shot(w, Path.Combine(dir, "r4-find.png")); w.Search("");
                string mods = RosterMod.ModsFolder(a[0].Substring(0, a[0].IndexOf(@"\UserData\")) + @"\UserData"); Directory.CreateDirectory(Path.Combine(mods, "Somebody else")); check(!w.SaveMod("Somebody else", true) && Directory.GetFileSystemEntries(Path.Combine(mods, "Somebody else")).Length == 0, "leaves other mods alone: " + w.Status); check(!w.SaveMod("a/b", true), "refuses a bad name");
                w.Pick(judge); judge.F[0x73] = 111; w.Touch(); check(w.SaveMod("Test roster", true), w.Status); var d = File.ReadAllBytes(Path.Combine(mods, @"Test roster\project\game_data.pack")); var back = Pack.Read(d, 2026, Pack.ClubNames); check(back.Everyone.Count(p => p.Last == "Judge" && p.P.F[0x73] == 111) == 1, "the mod holds the edited roster"); o.WriteLine(File.ReadAllText(Path.Combine(mods, @"Test roster\mod.toml")));
                int had = w.InSave.Count(); w.Pick(judge); w.DoAdd(); check(w.InSave.Count() == had + 1 && w.InSave.Last().F[0x73] == 111 && w.InSave.Last().F[0x51] == 5, "adds one player: " + w.Status); w.PickTeam("Pittsburgh Pirates"); w.DoTeam(); check(w.InSave.Count() == had + 26, "adds a team: " + w.Status); w.WriteSave(); o.WriteLine("      " + w.Status); var s2 = SaveFile.Load(a[0]); check(Enumerable.Range(0, 200).Count(s2.Used) == had + 26 - (s2.SuccessInProgress ? 1 : 0), "the save holds them all");
                Dispatcher.CurrentDispatcher.BeginInvoke(new Action(() => { var q = app.Windows.Cast<Window>().Last(x => x != w); Shot(q, Path.Combine(dir, "r7-dialog.png")); q.DialogResult = false; }), DispatcherPriority.ContextIdle); w.OpenModDialog(); check(!Directory.Exists(Path.Combine(mods, "2026 MLB (Player Editor)")), "Cancel saves nothing");
                w.StartRosters(); Idle(); check(w.Rosters.Everyone.Any(p => p.Last == "Judge" && p.P.F[0x73] == 111), "opens the saved roster again: " + w.Status); w.PickTeam("New York Yankees"); Shot(w, Path.Combine(dir, "r5-reopened.png")); check(w.SaveMod("Test roster", true) && File.ReadAllBytes(Path.Combine(mods, @"Test roster\project\game_data.pack")).SequenceEqual(d), "saving it again gives the same file");
                var before = w.Rosters.Everyone.ToDictionary(p => p.Slot, p => (byte[])p.P.F.Clone()); var plain = new Func<byte[], byte[]>(f => { f = (byte[])f.Clone(); if (Shapes.Plain(f)) f[0xDA] = 189; return f; }); foreach (var p in w.Rosters.Everyone) p.P.F = plain(p.P.F); check(w.SaveMod("Plain eyes", true), "saves a roster with plain eyes"); w.StartRosters(); Idle(); w.Eyes(true); Shot(w, Path.Combine(dir, "e6-saved.png")); check(w.EyesWaiting > 500, w.EyesWaiting + " to check in the saved roster"); w.FillInEyes(); Wait(() => !w.Working, 200); o.WriteLine("      " + w.Status);
                check(w.Rosters.Everyone.All(p => Enumerable.Range(0, p.P.F.Length).All(i => i == 0xDA || p.P.F[i] == before[p.Slot][i] || i == 0x57)), "only the eyes changed"); check(w.Rosters.Everyone.Count(p => p.P.F[0xDA] == before[p.Slot][0xDA]) == w.Rosters.Everyone.Count(), "everyone has the eyes back that were read or picked: " + w.Rosters.Everyone.Count(p => p.P.F[0xDA] != before[p.Slot][0xDA]) + " differ"); check(w.Rosters.Everyone.Any(p => p.Last == "Judge" && p.P.F[0x73] == 111), "edits stay"); w.Eyes(false);
                w.Mode(false); Shot(w, Path.Combine(dir, "r6-mine.png"));
            }
            catch (Exception e) { bad++; o.WriteLine(e.ToString()); }
            o.WriteLine(bad == 0 ? "PASS" : "FAIL: " + bad); File.WriteAllText(a[a.Length - 1], o.ToString()); Environment.Exit(bad == 0 ? 0 : 1); return 0;
        }
        public static int Run(string[] a)
        {
            var o = new StringWriter(); int bad = 0; string dir = a[2]; var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; app.Resources = Style.Load(); MainWindow.Testing = true;
            Action<bool, string> check = (ok, what) => { o.WriteLine((ok ? "ok    " : "WRONG ") + what); if (!ok) bad++; };
            try
            {
                var w = new MainWindow { Left = -5000, Top = 0, WindowStartupLocation = WindowStartupLocation.Manual, ShowInTaskbar = false, ShowActivated = false }; w.Show();
                check(w.OpenPath(a[0]), "opens the save"); int had = w.InSave.Count(); string[] n = { "profile", "batting", "pitching", "abilities", "looks", "success", "life", "advanced" };
                byte[] first = (byte[])w.Current.F.Clone(); foreach (var p in w.InSave.ToList()) { w.Pick(p); for (int i = 0; i < 8; i++) if (i != 6 && (i != 5 || p.InProgress)) { w.OpenTab(i); Idle(); } check(p.F.SequenceEqual(p.Original), "looking at " + p.FullName + " changes nothing"); }
                w.Pick(w.InSave.First()); for (int i = 0; i < 8; i++) if (i != 6 && (i != 5 || w.Current.InProgress)) { w.OpenTab(i); Shot(w, Path.Combine(dir, i + "-" + n[i] + ".png")); }
                w.Pick(w.InSave.Last()); w.OpenTab(0); Shot(w, Path.Combine(dir, "7-hitter.png"));
                string line = File.ReadAllLines(a[1])[0].Trim(); check(w.Take(Password.Format(Password.Encode(Fields.Unpack(Hex(line), 0, 219), 5)), "a test"), "reads a password"); check(!w.Take("ABC def", "a test"), "refuses nonsense: " + w.Status);
                var x = w.Current; x.F[0x73] = 222; w.Touch(); w.DoAdd(); check(x.Slot >= 0 && SaveFile.PitcherSlot(x.Slot) == x.Pitcher, "adds the player to slot " + x.Slot); Shot(w, Path.Combine(dir, "8-added.png"));
                Player s2 = w.InSave.FirstOrDefault(p => p.InProgress); if (s2 != null) { w.SetSuccess(0x2A20, 777); s2.F[0x73] = 199; }
                int was = x.Slot; x.SetPosition(x.Pitcher ? 3 : 1); w.Touch(); var g = w.InSave.First(p => p != x && !p.InProgress); int goneSlot = g.Slot; w.Pick(g); w.DoDelete(); w.WriteSave(); o.WriteLine("      " + w.Status);
                if (!w.Status.StartsWith("Saved")) { check(false, "saves"); } else
                {
                    check(x.Slot != was && SaveFile.PitcherSlot(x.Slot) == x.Pitcher, "moves a changed position to slot " + x.Slot); var s = SaveFile.Load(a[0]);
                    check(s.GetSlot(x.Slot).SequenceEqual(x.F) && !s.Used(was) && !s.Used(goneSlot), "the file holds the new player and not the deleted one"); check(Enumerable.Range(0, 200).Count(s.Used) + (s.SuccessInProgress ? 1 : 0) == had, "player count");
                }
                if (s2 != null) { var d = SaveFile.Load(a[0]); check(d.Get16(SaveFile.State + 0x2A20) == 777 && Record.ToFields(d.Data, SaveFile.State)[0x73] == 199 && d.Get16(SaveFile.State + 0xE8) == 73, "Success game in progress keeps its edit and the rest"); }
                var fresh = Player.New(); check(fresh.Problem() == null, "a new player is valid " + fresh.Problem()); o.WriteLine("NEW " + string.Concat(Password.ToCodes(Password.Encode(fresh.F, 7)).Select(c => c.ToString("X4"))));
                w.Take(Password.Format(Password.Encode(fresh.F, 7)), "a test"); foreach (var ab in Info.Abilities) ab.Set(w.Current.F, ab.Kind == 'c' ? ab.Options.Last().Value : 1); foreach (var pt in Info.Pitches) { w.Current.F[pt.Field] = (byte)pt.Types.Last().Value; w.Current.F[pt.Field + 1] = 7; } w.Touch(); w.OpenTab(3); Shot(w, Path.Combine(dir, "9-everything.png"));
                o.WriteLine("ALL " + string.Concat(Password.ToCodes(Password.Encode(w.Current.F, 9)).Select(c => c.ToString("X4")))); o.WriteLine("ALLF " + string.Concat(w.Current.F.Take(219).Select(b => b.ToString("X2"))));
            }
            catch (Exception e) { bad++; o.WriteLine(e.ToString()); }
            o.WriteLine(bad == 0 ? "PASS" : "FAIL: " + bad); File.WriteAllText(a[a.Length - 1], o.ToString()); Environment.Exit(bad == 0 ? 0 : 1); return 0;
        }
        static byte[] Hex(string s) { s = s.Split(' ')[0]; var f = new byte[Fields.Save]; for (int i = 0; i < 219; i++) f[i] = Convert.ToByte(s.Substring(2 * i, 2), 16); return Fields.Pack(f, 219); }
    }
}
