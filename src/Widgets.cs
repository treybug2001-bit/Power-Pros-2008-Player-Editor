// Small building blocks: every control reads its value from the current player and writes it back.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace PlayerEditor
{
    public class Form
    {
        public Player P; public Action Changed; bool loading; readonly List<Action> loaders = new List<Action>();
        public void Load(Player p) { P = p; if (p == null) return; loading = true; try { foreach (var l in loaders) l(); } finally { loading = false; } }
        public void Refresh() { Load(P); }
        void Edit(Action a) { if (loading || P == null) return; a(); if (Changed != null) Changed(); }
        public void OnLoad(Action a) { loaders.Add(a); }

        public static TextBlock Text(string s, double size = 13, bool bold = false, string color = "Ink") { return new TextBlock { Text = s, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Foreground = Brush(color), TextWrapping = TextWrapping.Wrap }; }
        public static Brush Brush(string key) { return (Brush)Application.Current.Resources[key]; }
        public static Brush GradeBrush(string g) { string c = g == "A" ? "#D6336C" : g == "B" ? "#D9372B" : g == "C" ? "#DB7411" : g == "D" ? "#A98600" : g == "E" ? "#2F8F46" : g == "F" ? "#2B6CD4" : "#7C8696"; return (Brush)new BrushConverter().ConvertFromString(c); }

        public static Border Card(string title, UIElement body)
        {
            var s = new StackPanel(); if (title != null) { var t = Text(title, 14, true); t.Margin = new Thickness(0, 0, 0, 10); s.Children.Add(t); } s.Children.Add(body);
            return new Border { Background = Brush("Card"), BorderBrush = Brush("Line"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(16, 14, 16, 12), Margin = new Thickness(0, 0, 12, 12), Child = s, VerticalAlignment = VerticalAlignment.Top };
        }
        public static StackPanel Stack(params UIElement[] c) { var s = new StackPanel(); foreach (var x in c) s.Children.Add(x); return s; }
        public static Grid Columns(double[] widths, params UIElement[] c)
        {
            var g = new Grid(); foreach (double w in widths) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w < 0 ? new GridLength(-w, GridUnitType.Star) : new GridLength(w) });
            for (int i = 0; i < c.Length; i++) { Grid.SetColumn(c[i], i); g.Children.Add(c[i]); } return g;
        }
        public static FrameworkElement Row(string label, UIElement control, double labelWidth = 130) { var g = Columns(new[] { labelWidth, -1 }, Text(label, 13, false, "Soft"), control); g.Margin = new Thickness(0, 0, 0, 8); return g; }

        /// <summary>Slider, number box and grade letter for one number.</summary>
        public FrameworkElement Stat(string label, int min, int max, Func<int> get, Action<int> set, int[] cuts, Func<int, string> show = null, Func<string, int?> read = null)
        {
            var slider = new Slider { Minimum = min, Maximum = max, IsSnapToTickEnabled = true, TickFrequency = 1, SmallChange = 1, LargeChange = Math.Max(1, (max - min) / 10), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            var box = new TextBox { Width = 62, TextAlignment = TextAlignment.Right }; var grade = Text("", 20, true); grade.HorizontalAlignment = HorizontalAlignment.Center; grade.FontStyle = FontStyles.Italic; grade.FontWeight = FontWeights.Black;
            System.Windows.Automation.AutomationProperties.SetName(slider, label); System.Windows.Automation.AutomationProperties.SetName(box, label);
            Func<int, string> text = v => show != null ? show(v) : v.ToString();
            Action after = () => { int v = get(); if (!box.IsKeyboardFocused) box.Text = text(v); if (cuts != null) { grade.Text = Info.Grade(v, cuts); grade.Foreground = GradeBrush(grade.Text); } };
            slider.ValueChanged += (s, e) => Edit(() => { set((int)slider.Value); after(); });
            Action commit = () => { int n; int? v = read != null ? read(box.Text) : int.TryParse(box.Text, out n) ? n : (int?)null; if (v != null && P != null) { int w = Math.Max(min, Math.Min(max, v.Value)); if (w != get()) Edit(() => { set(w); loading = true; slider.Value = w; loading = false; }); } };
            box.LostFocus += (s, e) => { commit(); if (P != null) box.Text = text(get()); }; box.TextChanged += (s, e) => { if (box.IsKeyboardFocused) { commit(); after(); } };
            box.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter) { commit(); box.Text = text(get()); box.SelectAll(); } };
            OnLoad(() => { slider.Value = get(); box.Text = text(get()); after(); });
            var g = Columns(new double[] { 130, -1, 62, cuts != null ? 40 : 8 }, Text(label, 13, false, "Soft"), slider, box, grade); g.Margin = new Thickness(0, 0, 0, 8); return g;
        }

        public ComboBox Choice(string name, Option[] options, Func<int> get, Action<int> set, string unknown = "No. {0}")
        {
            var c = new ComboBox { IsTextSearchEnabled = true }; System.Windows.Automation.AutomationProperties.SetName(c, name); foreach (var o in options) c.Items.Add(o);
            c.SelectionChanged += (s, e) => { var o = c.SelectedItem as Option; if (o != null) Edit(() => set(o.Value)); };
            OnLoad(() =>
            {
                while (c.Items.Count > options.Length) c.Items.RemoveAt(c.Items.Count - 1);
                int v = get(); var hit = options.FirstOrDefault(o => o.Value == v); if (hit == null) { hit = new Option(v, string.Format(unknown, v)); c.Items.Add(hit); } c.SelectedItem = hit; // a value without a name stays selectable
            });
            return c;
        }
        public ComboBox Field(string name, Option[] options, int field) { return Choice(name, options, () => P.F[field], v => P.F[field] = (byte)v); }

        public ToggleButton Flag(string text, bool good, Func<bool> get, Action<bool> set)
        {
            var b = new ToggleButton { Content = text, Style = (System.Windows.Style)Application.Current.Resources[good ? "Good" : "Bad"] };
            b.Click += (s, e) => Edit(() => set(b.IsChecked == true)); OnLoad(() => b.IsChecked = get()); return b;
        }
        /// <summary>Two opposite abilities of which at most one is on.</summary>
        public FrameworkElement Pair(Ability a)
        {
            ToggleButton high = null, low = null; bool plain = a.Low == "Bad";
            high = Flag(a.High, true, () => a.Get(P.F) == 1, on => { a.Set(P.F, on ? 1 : 0); low.IsChecked = false; });
            low = Flag(a.Low, !plain && a.Low != "Fat pitch", () => a.Get(P.F) == 3, on => { a.Set(P.F, on ? 3 : 0); high.IsChecked = false; });
            foreach (var b in new[] { high, low }) { System.Windows.Automation.AutomationProperties.SetName(b, a.Name + ": " + b.Content); b.Margin = new Thickness(0, 0, 4, 0); }
            var w = new WrapPanel(); w.Children.Add(high); w.Children.Add(low); var r = Row(a.Name, w, 150); r.Margin = new Thickness(0, 0, 0, 5); return r;
        }
        public TextBox Input(string name, int max, Func<string> get, Func<string, bool> set)
        {
            var b = new TextBox { MaxLength = max }; System.Windows.Automation.AutomationProperties.SetName(b, name); Brush normal = b.BorderBrush;
            b.TextChanged += (s, e) => { bool ok = true; Edit(() => ok = set(b.Text)); b.BorderBrush = ok ? Brush("Line") : Brush("Red"); };
            b.LostFocus += (s, e) => { if (P == null) return; loading = true; b.Text = get(); loading = false; b.BorderBrush = Brush("Line"); };
            OnLoad(() => { b.Text = get(); b.BorderBrush = Brush("Line"); }); return b;
        }
    }
}
