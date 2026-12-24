// The part of the window where you go over the eyes the program gave to the players of a roster.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PlayerEditor
{
    public partial class MainWindow
    {
        class Order { public string Text; public Club Club; public int Kind; public override string ToString() { return Text; } }
        const int ListLength = 150;
        bool eyesMode; ToggleButton eyesButton; ComboBox order; DockPanel eyesPage; StackPanel eyesBody; FrameworkElement eyesFoot; TextBlock eyesName, eyesLine, eyesDoubt, eyesNow, eyesLeft; Image eyesPhoto, eyesGame; ToggleButton lightButton, brownButton; Button rightButton, skipButton, backButton, forgetButton, readButton; readonly Dictionary<int, ToggleButton> shapeButtons = new Dictionary<int, ToggleButton>(); readonly List<Pro> visited = new List<Pro>();
        Dictionary<int, BitmapSource[]> eyePictures; string eyePicturesFrom; List<Pro> queue = new List<Pro>(); int waiting; Pro follow, shown; Dictionary<Pro, string> eyeKeys = new Dictionary<Pro, string>(); HashSet<Pro> eyeReady = new HashSet<Pro>();

        UIElement EyesSwitch()
        {
            eyesButton = new ToggleButton { Content = "Check eyes", Style = (System.Windows.Style)Application.Current.Resources["Good"], Margin = new Thickness(0, 8, 0, 10), Padding = new Thickness(8, 6, 8, 6), Visibility = Visibility.Collapsed, ToolTip = "Compare each player's eyes with the portrait, starting with the least certain ones" }; eyesButton.Click += (s, e) => Eyes(eyesButton.IsChecked == true);
            order = new ComboBox { Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed }; AutomationProperties.SetName(order, "Which players to check"); order.SelectionChanged += (s, e) => { if (filling || order.SelectedItem == null) return; if (find.Text.Length > 0) { filling = true; find.Text = ""; filling = false; } visited.Clear(); NextEyes(null); };
            readButton = Make("Fill in from portraits", ReadEyes, true); readButton.Margin = new Thickness(0, 0, 0, 10); readButton.Visibility = Visibility.Collapsed; readButton.ToolTip = "Gives eyes to the players of this saved roster who still have the plain ones. Everything else stays as it is.";
            return Form.Stack(eyesButton, order, readButton);
        }

        UIElement EyesPage()
        {
            eyesName = Form.Text("", 24, true); eyesLine = Form.Text("", 14, false, "Soft"); eyesDoubt = Form.Text("", 13, false, "Soft"); eyesNow = Form.Text("", 14, true); eyesLeft = Form.Text("", 13, false, "Soft"); eyesLeft.VerticalAlignment = VerticalAlignment.Bottom; eyesLeft.Margin = new Thickness(0, 0, 14, 0);
            eyesPhoto = new Image { Stretch = Stretch.Uniform }; eyesGame = new Image { Stretch = Stretch.Uniform }; foreach (var i in new[] { eyesPhoto, eyesGame }) RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); AutomationProperties.SetName(eyesPhoto, "Eyes in the portrait"); AutomationProperties.SetName(eyesGame, "Eyes in the game");
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) }; DockPanel.SetDock(eyesLeft, System.Windows.Controls.Dock.Right); head.Children.Add(eyesLeft); head.Children.Add(Form.Stack(eyesName, eyesLine));

            Func<string, bool, ToggleButton> color = (t, light) => { var b = new ToggleButton { Content = t, Style = (System.Windows.Style)Application.Current.Resources["Good"], Margin = new Thickness(0, 0, 6, 0) }; b.Click += (s, e) => Eye(null, light); return b; }; lightButton = color("Light eyes", true); brownButton = color("Brown eyes", false);
            var colors = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) }; colors.Children.Add(lightButton); colors.Children.Add(brownButton); eyesNow.Margin = new Thickness(0, 8, 0, 0);
            var two = Form.Columns(new double[] { -1.15, -1 }, Form.Card("Portrait", Form.Stack(new Border { Child = eyesPhoto, Height = 156 }, eyesDoubt)), Form.Card("In the game", Form.Stack(new Border { Child = eyesGame, Height = 118 }, eyesNow, colors))); eyesDoubt.Margin = new Thickness(0, 6, 0, 0); eyesDoubt.MinHeight = 36; ((Border)((Grid)two).Children[1]).VerticalAlignment = VerticalAlignment.Stretch; ((Border)((Grid)two).Children[0]).VerticalAlignment = VerticalAlignment.Stretch;

            var grid = new UniformGrid { Columns = 6 }; foreach (var o in Info.Names("face", false).Where(o => o.Value >= Shapes.First && o.Value <= Shapes.Last))
            {
                int s = o.Value; var t = Form.Text(o.Text, 11); t.TextAlignment = TextAlignment.Center; t.TextWrapping = TextWrapping.Wrap; t.ClearValue(TextBlock.ForegroundProperty); var picture = new Image { Height = 44, Margin = new Thickness(0, 0, 0, 2) }; RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
                var b = new ToggleButton { Content = Form.Stack(picture, t), Tag = picture, Style = (System.Windows.Style)Application.Current.Resources["Good"], Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(4, 4, 4, 4), MinHeight = 80 }; AutomationProperties.SetName(b, o.Text); b.Click += (x, e) => Eye(s, null); shapeButtons[s] = b; grid.Children.Add(b);
            }
            rightButton = Make("Looks right, next", () => Settle(), true); skipButton = Make("Skip", Skip, false); backButton = Make("Back", Back, false); forgetButton = Make("Forget my pick", ForgetPick, false); rightButton.ToolTip = "Enter"; skipButton.ToolTip = "Page Down"; backButton.ToolTip = "Page Up"; forgetButton.ToolTip = "Goes back to what the program read from the portrait";
            var act = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var b in new[] { rightButton, skipButton, backButton, forgetButton }) { b.Margin = new Thickness(0, 0, 8, 0); act.Children.Add(b); }
            var note = Form.Text("Your picks are remembered and used in every roster you make from now on.", 12, false, "Soft"); note.Margin = new Thickness(6, 0, 0, 0); eyesFoot = Form.Columns(new double[] { 0, -1 }, act, note); ((Grid)eyesFoot).ColumnDefinitions[0].Width = GridLength.Auto; eyesFoot.Margin = new Thickness(0, 8, 0, 14);
            var page = Form.Stack(head, two, Form.Card("Pick the closest pair", grid)); eyesPage = new DockPanel { Margin = new Thickness(14, 14, 4, 0), Visibility = Visibility.Collapsed }; Dock(eyesPage, eyesFoot, System.Windows.Controls.Dock.Bottom); eyesBody = page; eyesPage.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = page }); return eyesPage;
        }

        string EyeKey(Pro p) { string k; if (!eyeKeys.TryGetValue(p, out k)) eyeKeys[p] = k = Picks.Key(p.P, league.Year); return k; }
        /// <summary>Players with a portrait to compare. Faces the game already has from 2008 are left alone.</summary>
        void FindEyes()
        {
            eyeKeys.Clear(); eyeReady.Clear(); if (league == null) return; if (web == null) web = new Web(Generator.Cache);
            foreach (var p in league.Everyone) { if (!Shapes.Plain(p.P.F)) continue; if (p.Look == null) p.Look = Generator.Remembered(web, EyeKey(p)); if (p.Look != null && p.Look.Found) eyeReady.Add(p); }
        }
        static double Sure(Pro p) { return p.Look.ShapeSure * p.Look.ColorSure; }
        void Orders()
        {
            order.Items.Clear(); order.Items.Add(new Order { Text = "Major leaguers, least certain first" }); order.Items.Add(new Order { Text = "Everyone, least certain first", Kind = 1 }); if (league.Clubs.Any(c => c.Players.Any(p => p.Value != 0))) order.Items.Add(new Order { Text = "Best players first", Kind = 2 }); foreach (var c in league.Clubs.OrderBy(c => c.Name)) order.Items.Add(new Order { Text = c.Name, Club = c, Kind = 3 });
        }

        public void Eyes(bool on)
        {
            if (on && league == null) return; bool was = eyesMode; eyesMode = on; eyesButton.IsChecked = on; var o = on ? Visibility.Visible : Visibility.Collapsed; order.Visibility = o; clubs.Visibility = on || league == null ? Visibility.Collapsed : Visibility.Visible; eyesPage.Visibility = o; if (on) editor.Visibility = empty.Visibility = Visibility.Collapsed;
            readButton.Visibility = on && league.Everyone.Any(p => p.Id < 0) ? Visibility.Visible : Visibility.Collapsed; if (!on) { if (was) { Fill(); Show(current); } return; }
            string file = save == null ? null : Shapes.GameData(UserData()); if (eyePictures == null || eyePicturesFrom != file) { eyePictures = Shapes.Pictures(file); eyePicturesFrom = file; }
            FindEyes(); filling = true; Orders(); order.SelectedIndex = 0; find.Text = ""; filling = false; visited.Clear(); NextEyes(null);
        }
        string UserData() { int at = save.Path.IndexOf(@"\UserData\", StringComparison.OrdinalIgnoreCase); return at < 0 ? System.IO.Path.GetDirectoryName(save.Path) : save.Path.Substring(0, at) + @"\UserData"; }

        /// <summary>Who is still to be checked, in the chosen order, and then those already done.</summary>
        void Queue()
        {
            var o = order.SelectedItem as Order ?? new Order(); IEnumerable<Pro> all; string t = League.Plain(find.Text);
            if (t.Length >= 2) all = eyeReady.Where(p => League.Plain(p.P.FullName).Contains(t)); else if (o.Club != null) all = o.Club.Seats.Select(s => s.Who).Where(eyeReady.Contains); else if (o.Kind == 0) all = league.Clubs.SelectMany(c => c.Seats).Where(s => s.Majors).Select(s => s.Who).Where(eyeReady.Contains); else all = eyeReady;
            var list = (o.Kind == 2 ? all.OrderByDescending(p => p.Value) : all.OrderBy(Sure)).ThenBy(p => p.P.FullName, StringComparer.Ordinal).Distinct().ToList(); var open = list.Where(p => Picks.Get(EyeKey(p)) == null).ToList(); waiting = open.Count; queue = open.Concat(list.Where(p => Picks.Get(EyeKey(p)) != null)).ToList();
        }
        void FillEyes()
        {
            Queue(); if (queue.Count == 0) { Head(League.Plain(find.Text).Length >= 2 ? "Nobody by that name with a portrait" : league.Everyone.Any(p => p.Id < 0) ? "Press Fill in from portraits first." : "No portraits here.", false); return; }
            if (waiting > 0) Head(waiting > ListLength ? "To check (the first " + ListLength + " of " + waiting + ")" : "To check (" + waiting + ")"); foreach (var p in queue.Take(Math.Min(waiting, ListLength))) Item(p.P); if (queue.Count > waiting) Head("Checked by you (" + (queue.Count - waiting) + ")"); foreach (var p in queue.Skip(waiting).Take(ListLength)) Item(p.P);
        }
        void NextEyes(Pro after)
        {
            Queue(); int at = after == null ? -1 : queue.IndexOf(after); var p = queue.Take(waiting).Skip(at < 0 || at >= waiting ? 0 : at + 1).FirstOrDefault() ?? queue.Take(waiting).FirstOrDefault(x => x != after) ?? (after == null ? queue.FirstOrDefault() : after); current = p == null ? null : p.P; Fill(); ShowEyes(current); if (list.SelectedItem != null) list.ScrollIntoView(list.SelectedItem);
        }
        void ShowEyes(Player who)
        {
            var p = Real(who); bool any = p != null && p.Look != null; if (p != shown) { if (shown != null && follow != p && p != null) follow = null; shown = p; } eyesBody.Visibility = eyesFoot.Visibility = any ? Visibility.Visible : Visibility.Collapsed; if (!any) return;
            int shape = who.F[0xDA]; bool light = who.F[0x57] < 6; var pick = Picks.Get(EyeKey(p)); var club = league.Clubs.FirstOrDefault(c => c.Players.Contains(p) || c.Seats.Any(s => s.Who == p));
            eyesName.Text = who.FullName; eyesLine.Text = (club != null ? club.Name : "Free agent") + ", " + Info.PositionLong[who.F[0x62]].ToLowerInvariant() + (pick != null ? ". Checked by you" : ""); eyesLeft.Text = waiting == 0 ? "All checked" : waiting + " left to check"; eyesPhoto.Source = Generator.Eyes(web, EyeKey(p));
            var why = new List<string>(); if ((p.Look.Unsure & 1) != 0) why.Add("how they slant"); if ((p.Look.Unsure & 2) != 0) why.Add("the fold over the lid"); if ((p.Look.Unsure & 4) != 0) why.Add("how wide they open"); if (p.Look.ColorSure < .8) why.Add("light or brown"); eyesDoubt.Text = p.Look.ShapeSure == 0 ? "The eyes could not be read here." : why.Count == 0 ? "The program is fairly sure about these." : "Unclear to the program: " + string.Join(", ", why) + ".";
            eyesNow.Text = ShapeName(shape); BitmapSource[] now; eyesGame.Source = eyePictures != null && eyePictures.TryGetValue(shape, out now) ? now[light ? 0 : 1] : null; ((Border)eyesGame.Parent).Visibility = eyePictures == null ? Visibility.Collapsed : Visibility.Visible; lightButton.IsChecked = light; brownButton.IsChecked = !light;
            foreach (var b in shapeButtons) { b.Value.IsChecked = b.Key == shape; var i = (Image)b.Value.Tag; i.Source = eyePictures == null ? null : eyePictures[b.Key][light ? 0 : 1]; i.Visibility = eyePictures == null ? Visibility.Collapsed : Visibility.Visible; }
            rightButton.Content = pick == null ? "Looks right, next" : "Next"; backButton.IsEnabled = visited.Count > 0; forgetButton.Visibility = pick != null ? Visibility.Visible : Visibility.Collapsed;
        }
        static string ShapeName(int shape) { var o = Info.Names("face", false).FirstOrDefault(x => x.Value == shape); return o == null ? "" : o.Text; }

        void Put(Player who, int shape, bool light) { var f = (byte[])who.F.Clone(); Picks.Wear(who.F, shape, light); if (!f.SequenceEqual(who.F)) rosterTouched = true; }
        /// <summary>A click on a shape or a color is a pick, and remembered at once.</summary>
        void Eye(int? shape, bool? light)
        {
            var p = Real(current); if (p == null) return; if (Picks.Get(EyeKey(p)) == null) { Queue(); follow = After(p); } Put(current, shape ?? current.F[0xDA], light ?? current.F[0x57] < 6); if (Remember(p)) { waiting = queue.Count(x => Picks.Get(EyeKey(x)) == null); Say(Remembered); } ShowEyes(current);
        }
        Pro After(Pro p) { return queue.Take(waiting).SkipWhile(x => x != p).Skip(1).FirstOrDefault(); }
        static string Remembered { get { return Picks.Count + (Picks.Count == 1 ? " pick" : " picks") + " remembered. Save the roster as a mod to use them in the game."; } }
        bool Remember(Pro p) { try { Picks.Set(EyeKey(p), new Picks.Pick { Shape = p.P.F[0xDA], Light = p.P.F[0x57] < 6, Name = p.P.FullName }); return true; } catch (Exception e) { Say("Your pick could not be written to " + Picks.Path + ": " + e.Message, true); return false; } }
        public void Settle()
        {
            var p = Real(current); if (p == null) return; Queue(); bool done = Picks.Get(EyeKey(p)) != null; var next = done ? follow : After(p); if (!done && !Remember(p)) return; visited.Remove(p); visited.Add(p);
            if (next == null || next == p || Picks.Get(EyeKey(next)) != null) NextEyes(p); else { current = next.P; Fill(); ShowEyes(current); if (list.SelectedItem != null) list.ScrollIntoView(list.SelectedItem); } follow = null; if (!done) Say(Remembered);
        }
        void Skip() { var p = Real(current); if (p == null) return; visited.Remove(p); visited.Add(p); NextEyes(p); }
        void Back() { if (visited.Count == 0) return; var p = visited[visited.Count - 1]; visited.RemoveAt(visited.Count - 1); current = p.P; Fill(); ShowEyes(current); }
        void ForgetPick() { var p = Real(current); if (p == null) return; try { Picks.Set(EyeKey(p), null); } catch (Exception e) { Say("The pick could not be removed: " + e.Message, true); return; } Put(current, p.Look.Shape, p.Look.LightEyes); Fill(); ShowEyes(current); }
        void EyeKeysPressed(object o, KeyEventArgs e)
        {
            if (!eyesMode || !rosterMode || Keyboard.Modifiers != ModifierKeys.None || Keyboard.FocusedElement is TextBox || order.IsDropDownOpen) return; if (e.Key == Key.Enter) Settle(); else if (e.Key == Key.PageDown) Skip(); else if (e.Key == Key.PageUp) Back(); else return; e.Handled = true;
        }

        /// <summary>For a saved roster: reads the portraits of that season and gives eyes to everyone who still has the plain ones.</summary>
        void ReadEyes()
        {
            if (league == null || work != null) return; var mine = league; Work(mine.Year, "Reading the portraits", l =>
            {
                var by = new Dictionary<string, Look>(); foreach (var p in l.Everyone) if (p.Look != null && p.Look.Found) by[Picks.Key(p.P, l.Year)] = p.Look; if (league != mine) return; int seen = 0, changed = 0;
                foreach (var p in mine.Everyone)
                {
                    string key = Picks.Key(p.P, mine.Year); var own = Picks.Get(key); var f = (byte[])p.P.F.Clone(); Look k; if (by.TryGetValue(key, out k)) { p.Look = k; seen++; if (p.P.F[0xDA] == Shapes.First && Shapes.Plain(p.P.F) && own == null) p.P.F[0xDA] = (byte)k.Shape; }
                    if (own != null) Picks.Wear(p.P.F, own.Shape, own.Light); if (!f.SequenceEqual(p.P.F)) changed++;
                }
                if (changed > 0) rosterTouched = true; Eyes(true); Say("Found the portraits of " + seen + " players and changed the eyes of " + changed + ". Nothing else was touched. Save the roster as a mod to use them in the game.");
            });
        }
        public void FillInEyes() { ReadEyes(); } public void PickEyes(int shape, bool light) { Eye(shape, light); } public int EyesWaiting { get { return waiting; } } public void EyesOrder(int i) { order.SelectedIndex = i; } public void EyesBack() { Back(); } public void EyesForget() { ForgetPick(); }
    }
}
