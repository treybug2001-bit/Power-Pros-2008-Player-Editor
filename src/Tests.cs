// Command-line checks: PlayerEditor.exe --test <what> <files>. The reference files come from the game's own code.
using System;
using System.IO;
using System.Linq;
using System.Text;

namespace PlayerEditor
{
    static class Tests
    {
        static byte[] Hex(string s) { var r = new byte[s.Length / 2]; for (int i = 0; i < r.Length; i++) r[i] = Convert.ToByte(s.Substring(2 * i, 2), 16); return r; }
        static string Hex(byte[] b, int n) { var s = new StringBuilder(); for (int i = 0; i < n; i++) s.Append(b[i].ToString("X2")); return s.ToString(); }
        static string CodeHex(byte[] values) { return string.Concat(Password.ToCodes(values).Select(x => x.ToString("X4"))); }

        public static int Run(string[] a)
        {
            var o = new StringWriter(); int bad = 0;
            switch (a[0])
            {
                case "passwords": bad = Passwords(a[1], a.Length > 3 ? a[2] : null, o); break;       // lines "<fields> <key> <codes>" from the game
                case "records": bad = Records(a[1], a[2], o); break;      // lines "<record> <232 fields>" from the game
                case "packed": bad = PackedRecords(a[1], a[2], o); break;   // lines "<packed record> <232 fields>" from the game
                case "save": bad = Saves(a[1], a[2], o); break;           // a save, and a folder for edited copies
                case "life": bad = Life(a[1], a[2], o); break;             // an MLB Life save, and a folder for edited copies
                case "makeprogress": { var s = SaveFile.Load(a[1]); byte[] r = Hex(File.ReadAllLines(a[2])[0].Split(' ')[0]); s.Path = a[3]; File.Copy(a[1], a[3], true); r.CopyTo(s.Data, SaveFile.State); foreach (var v in new[] { new[] { 0xE8, 73 }, new[] { 0xEA, 100 }, new[] { 0x2A1E, 41 }, new[] { 0x2A20, 42 }, new[] { 0x2A22, 43 }, new[] { 0x2A26, 44 }, new[] { 0x2A24, 45 }, new[] { 0x2C52, 200 } }) s.Put16(SaveFile.State + v[0], v[1]); s.Data[SaveFile.State + 0x2A2C] = 9; s.Write(); break; }   // no real save of this kind was at hand
                default: o.WriteLine("unknown test"); bad = 1; break;
            }
            o.WriteLine(bad == 0 ? "PASS" : "FAIL: " + bad); File.WriteAllText(a[a.Length - 1], o.ToString()); return bad == 0 ? 0 : 1;
        }

        static int Passwords(string file, string outFile, TextWriter o)
        {
            var wrong = new StringBuilder(); int passed = 0, n = 0, bad = 0, bits = 0; for (int i = 0; i < Fields.Password; i++) bits += Fields.Width[i];
            int all = Fields.Width.Sum(x => (int)x); o.WriteLine("bits " + bits + " / " + all + ", fields " + Fields.Width.Length); if (bits != 1175 || all != 1256 || Fields.Width.Length != 232) bad++;
            foreach (string l in File.ReadAllLines(file))
            {
                string[] p = l.Split(' '); if (p.Length != 3) continue; n++;
                byte[] f = Hex(p[0]); byte[] mine = Password.Encode(f, int.Parse(p[1]));
                if (CodeHex(mine) != p[2]) { if (bad++ < 12) { byte[] g = Password.FromCodes(Enumerable.Range(0, p[2].Length / 4).Select(i => Convert.ToUInt16(p[2].Substring(4 * i, 4), 16)).ToArray()); string r; try { byte[] b = Password.Decode(g); r = string.Join(" ", Enumerable.Range(0, 219).Where(i => b[i] != f[i]).Select(i => i.ToString("X2") + ":" + b[i].ToString("X2") + "/" + f[i].ToString("X2"))); } catch (Exception e) { r = e.Message; } o.WriteLine("encode differs, line " + n + " length " + mine.Length + ", game " + g.Length + " " + r); } continue; }
                byte[] back = Password.DecodeText(Password.Format(mine));
                if (Hex(back, 219) != p[0]) { if (bad++ < 5) o.WriteLine("decode differs, line " + n); }
                string text = Password.Format(mine).Replace("! =", "!="); if (Password.Format(mine).Contains("!=") || Hex(Password.DecodeText(text), 219) != p[0]) { bad++; o.WriteLine("!= misread, line " + n); }
                for (int k = 0; k < 3; k++) // one wrong character: the game lets a few through (its check is short), and so does this
                {
                    var c = (byte[])mine.Clone(); int at = (n * 7 + k * 31) % c.Length; c[at] = (byte)((c[at] + 1 + n % 62) & 63);
                    try { Password.Decode(c); passed++; } catch (PasswordException) { }
                    wrong.AppendLine("x " + CodeHex(c));
                }
            }
            o.WriteLine(n + " passwords, " + passed + " of " + 3 * n + " wrong ones pass the check"); if (outFile != null) File.WriteAllText(outFile, wrong.ToString()); return n == 0 ? 1 : bad;
        }

        static int Records(string file, string outFile, TextWriter o)
        {
            int n = 0, bad = 0; var w = new StringBuilder(); byte[] prev = null, prevF = null;
            foreach (string l in File.ReadAllLines(file))
            {
                string[] p = l.Split(' '); if (p.Length != 2) continue; n++; byte[] r = Hex(p[0]), f = Record.ToFields(r, 0);
                byte[] want = Hex(p[1]);
                for (int i = 0; i < Fields.Save; i++) if (f[i] != want[i] && i != 0x90) { if (bad++ < 10) o.WriteLine("line " + n + " field " + i.ToString("X2") + ": " + f[i].ToString("X2") + ", game " + want[i].ToString("X2")); }
                if (prev != null) { var d = (byte[])prev.Clone(); Record.Apply(d, 0, prevF, f); w.Append(Hex(d, Record.Size)).Append(' ').Append(Hex(f, Fields.Save)).Append('\n'); }
                prev = r; prevF = f;
            }
            File.WriteAllText(outFile, w.ToString()); o.WriteLine(n + " records"); return n == 0 ? 1 : bad;
        }

        static int Life(string file, string dir, TextWriter o)
        {
            int bad = 0; string copy = Path.Combine(dir, Path.GetFileName(file)); File.Copy(file, copy, true); var before = File.ReadAllBytes(file); var s = LifeFile.Load(copy); byte[] f = s.GetPlayer(); var p = new Player(f);
            o.WriteLine("career " + s.Number + ", " + s.Year + ": " + p.FullName + ", " + p.Summary + ", money " + s.Money + ", salary " + s.Salary + ", fans " + s.Fans + ", vitality " + s.Vitality + ", fatigue " + s.Fatigue + (p.Problem() == null ? "" : ", " + p.Problem()));
            byte[] n = (byte[])f.Clone(); n[0x73] = 201; n[0x74] = 13; n[0x7B] ^= 0x80; n[0x82] ^= 0x40; s.Apply(f, n); s.Money = 1234567; s.Vitality = 100; string backup = s.Write(); if (!File.ReadAllBytes(backup).SequenceEqual(before)) { o.WriteLine("backup differs"); bad++; }
            var again = LifeFile.Load(copy); if (!again.GetPlayer().SequenceEqual(n) || again.Money != 1234567 || again.Vitality != 100) { o.WriteLine("edit lost"); bad++; }
            o.WriteLine("changed bytes: " + string.Join(" ", Enumerable.Range(0, before.Length).Where(i => before[i] != again.Data[i]).Select(i => i.ToString("X"))));
            again.Data[0x60000] ^= 1; File.WriteAllBytes(copy, again.Data); try { LifeFile.Load(copy); o.WriteLine("accepted a damaged save"); bad++; } catch (SaveException) { } return bad;
        }

        static int PackedRecords(string file, string outFile, TextWriter o)
        {
            int n = 0, bad = 0; var w = new StringBuilder(); byte[] prev = null, prevF = null; int[] skip = { 0x4E, 0x4F, 0x50, 0x51, 0x55, 0x90 };
            foreach (string l in File.ReadAllLines(file))
            {
                string[] p = l.Split(' '); if (p.Length != 2) continue; byte[] r = Hex(p[0]), f = Packed.ToFields(r, 0), want = Hex(p[1]); n++;
                var d = Enumerable.Range(0, Fields.Save).Where(i => f[i] != want[i] && !skip.Contains(i)).Select(i => i.ToString("X2") + ":" + f[i].ToString("X2") + "/" + want[i].ToString("X2")).ToArray(); if (d.Length > 0 && bad++ < 20) o.WriteLine("line " + n + " " + string.Join(" ", d));
                if (prev != null) { var e = (byte[])prev.Clone(); Packed.Apply(e, 0, prevF, f); w.Append(Hex(e, Packed.Size)).Append(' ').Append(Hex(f, Fields.Save)).Append('\n'); byte[] c = Packed.Create(f[0x4C] << 8 | f[0x4D], f); w.Append(Hex(c, Packed.Size)).Append(' ').Append(Hex(f, Fields.Save)).Append('\n'); }
                prev = r; prevF = f;
            }
            File.WriteAllText(outFile, w.ToString()); o.WriteLine(n + " packed records"); return n == 0 ? 1 : bad;
        }

        static int Saves(string file, string dir, TextWriter o)
        {
            int bad = 0; var s = SaveFile.Load(file); var before = (byte[])s.Data.Clone(); int used = 0;
            for (int i = 0; i < SaveFile.Slots; i++) if (s.Used(i)) { used++; s.SetSlot(i, s.GetSlot(i)); }
            if (!before.SequenceEqual(s.Data)) { o.WriteLine("rewriting unchanged players changed the save"); bad++; }
            o.WriteLine(used + " players, Success in progress: " + s.SuccessInProgress);
            string copy = Path.Combine(dir, "edited.dat"); File.Copy(file, copy, true); s = SaveFile.Load(copy);
            int from = Enumerable.Range(0, 200).First(s.Used), to = SaveFile.FreeSlot(true, s.Used); byte[] f = s.GetSlot(from); f[0x73] = 200; f[0x72] = 14; f[0x7B] |= 0x80; s.SetSlot(from, f); s.SetSlot(to, f); int gone = Enumerable.Range(0, 200).Last(s.Used); s.SetSlot(gone, null);
            string backup = s.Write(); if (!File.ReadAllBytes(backup).SequenceEqual(before)) { o.WriteLine("backup differs"); bad++; }
            var again = SaveFile.Load(copy); if (!again.GetSlot(to).SequenceEqual(f) || again.Used(gone)) { o.WriteLine("edit lost"); bad++; }
            int first = -1, last = -1; for (int i = 0; i < before.Length; i++) if (before[i] != again.Data[i] && !(i >= 0x48 && i < 0x88)) { if (first < 0) first = i; last = i; }
            o.WriteLine("changed bytes lie in " + first.ToString("X") + ".." + last.ToString("X")); if (first < SaveFile.SlotsAt || last >= SaveFile.SlotsAt + 0x9C40) bad++;
            again.Data[SaveFile.SlotsAt] ^= 1; File.WriteAllBytes(Path.Combine(dir, "damaged.dat"), again.Data);
            try { SaveFile.Load(Path.Combine(dir, "damaged.dat")); o.WriteLine("accepted a damaged save"); bad++; } catch (SaveException) { }
            s.SetSlot(from, null); byte[] other = File.ReadAllBytes(copy); other[0x90000] ^= 0; File.WriteAllBytes(copy, before); // the game saved meanwhile
            try { s.Write(); o.WriteLine("overwrote a newer save"); bad++; } catch (SaveException) { }
            return bad;
        }
    }
}
