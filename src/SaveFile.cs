// The main save, pm3usma.dat: 200 finished Success / password players and the Success game in progress.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace PlayerEditor
{
    /// <summary>The game's player record in memory (0xE4 bytes, big-endian), used by the Success game in progress.</summary>
    public static class Record
    {
        public const int Size = 0xE4;
        // Ability bits: record byte 0x7C-0x8B, bit 0-7 -> field * 8 + bit (-1: not stored).
        static readonly short[] Bit = MakeBits();
        static short[] MakeBits()
        {
            string t =
                "7F3 7B3 7F4 7F5 7B4 7B5 7B6 7B7 " + "7C4 7C5 7C6 7C7 7B0 7B1 7B2 7F2 " + "804 805 806 807 7C2 7C3 7F0 7F1 " +
                "802 803 7D4 7D5 7D6 7D7 7C0 7C1 " + "815 7D1 816 817 800 801 7D2 7D3 " + "7E6 810 811 7E7 812 813 7D0 814 " +
                "821 7E5 822 823 824 825 826 827 " + "7F6 7F7 7E0 7E1 7E2 7E3 7E4 820 " + "830 831 832 833 834 835 836 837 " +
                "860 861 845 846 862 863 847 864 " + "873 874 875 842 843 844 876 877 " + "855 856 857 840 870 871 841 872 " +
                "882 883 853 884 885 886 887 854 " + "867 896 897 850 851 880 881 852 " + "--- --- --- --- 865 866 894 895 " + "--- --- 890 891 892 893 --- ---";
            string[] p = t.Split(' '); var r = new short[p.Length];
            for (int i = 0; i < p.Length; i++) r[i] = p[i] == "---" ? (short)-1 : (short)(Convert.ToInt32(p[i].Substring(0, 2), 16) * 8 + p[i][2] - '0');
            return r;
        }

        // Where a whole-byte field lives in the record, and what to add to the record's byte to get the field.
        static int Place(int field, out int add)
        {
            add = 0;
            if (field <= 0x51) return field;
            if (field == 0x52) return 0x61;
            if (field <= 0x61) { if (field == 0x56) add = -1; return field - 1; }
            if (field <= 0x7A) { if (field == 0x72) add = -1; return field; }
            if (field == 0x8C) { add = -0x50; return 0x90; }
            if (field == 0x90) return -1;                              // one bit of 0x94, never needed
            if (field >= 0x8D && field <= 0x95) return field + 4;
            if (field >= 0xAE && field <= 0xCE) { if (field == 0xB8) add = 0xF; if (field == 0xBA) add = 4; return field + 7; }
            if (field >= 0xCF && field <= 0xD6) return field + 7;
            if (field >= 0xD7 && field <= 0xDA) return field + 9;
            if (field == 0xDB || field == 0xDC) return field - 0xDB + 0x9C;
            if (field == 0xDD || field == 0xDE) return field - 0xDD + 0x9E;
            if (field == 0xDF || field == 0xE0) return field - 0xDF + 0x9A;
            if (field >= 0xE1 && field <= 0xE7) return field - 0xE1 + 0xA0 + (field >= 0xE3 ? 2 : 0);
            return -1;
        }

        public static byte[] ToFields(byte[] d, int at)
        {
            var f = new byte[Fields.Save];
            for (int i = 0; i < f.Length; i++)
            {
                if (i >= 0x7B && i <= 0x8B) continue;
                if (i >= 0x96 && i <= 0xAD) { int b = d[at + 0xA9 + (i - 0x96) / 2]; f[i] = (byte)(i % 2 == 0 ? b >> 3 : b & 7); continue; }
                int add, o = Place(i, out add); if (o < 0) continue;
                int v = d[at + o] + add; f[i] = (byte)(Math.Max(0, v) & ((1 << Fields.Width[i]) - 1));
            }
            for (int i = 0; i < Bit.Length; i++) if (Bit[i] >= 0 && (d[at + 0x7C + i / 8] >> (i % 8) & 1) != 0) f[Bit[i] / 8] |= (byte)(1 << Bit[i] % 8);
            return f;
        }

        /// <summary>Writes only what changed, so everything the editor does not know stays as it was.</summary>
        public static void Apply(byte[] d, int at, byte[] old, byte[] now)
        {
            for (int i = 0; i < Fields.Save; i++)
            {
                if (old[i] == now[i] || i >= 0x7B && i <= 0x8B) continue;
                if (i >= 0x96 && i <= 0xAD) { int o2 = at + 0xA9 + (i - 0x96) / 2; d[o2] = (byte)(i % 2 == 0 ? now[i] << 3 | d[o2] & 7 : d[o2] & 0xF8 | now[i] & 7); continue; }
                int add, o = Place(i, out add); if (o >= 0) d[at + o] = (byte)(now[i] - add);
            }
            for (int i = 0; i < Bit.Length; i++)
            {
                if (Bit[i] < 0) continue;
                int k = Bit[i] / 8, m = 1 << Bit[i] % 8; if (((old[k] ^ now[k]) & m) == 0) continue;
                int o = at + 0x7C + i / 8, b = 1 << i % 8; d[o] = (byte)((now[k] & m) != 0 ? d[o] | b : d[o] & ~b);
            }
        }
    }

    public class SaveException : Exception { public SaveException(string m) : base(m) { } }

    /// <summary>What every save of the game has in common: checks, a backup before each write, and no overwriting of newer progress.</summary>
    public abstract class GameFile
    {
        public string Path;
        public byte[] Data;
        byte[] onDisk;
        protected abstract void Check(byte[] d);
        protected abstract void Seal();

        protected void Open(string path) { Path = path; Data = Read(path); onDisk = (byte[])Data.Clone(); }
        byte[] Read(string path)
        {
            byte[] d; using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) { if (f.Length > 0x1000000) throw new SaveException("This file is too big to be a save of the game."); d = new byte[f.Length]; int n = 0, r; while (n < d.Length && (r = f.Read(d, n, d.Length - n)) > 0) n += r; }
            Check(d); return d;
        }
        protected static bool Marked(byte[] d, int size) { return d.Length == size && System.Text.Encoding.ASCII.GetString(d, 0, 10) == "PAWAMAJOR3"; }

        public static uint Get32(byte[] d, int o) { return (uint)(d[o] << 24 | d[o + 1] << 16 | d[o + 2] << 8 | d[o + 3]); }
        public static void Put32(byte[] d, int o, uint v) { d[o] = (byte)(v >> 24); d[o + 1] = (byte)(v >> 16); d[o + 2] = (byte)(v >> 8); d[o + 3] = (byte)v; }
        public int Get16(int o) { return (short)(Data[o] << 8 | Data[o + 1]); }
        public void Put16(int o, int v) { Data[o] = (byte)(v >> 8); Data[o + 1] = (byte)v; }

        /// <summary>The game's check of one part: the sum of its bytes, with the bits of each result byte shuffled.</summary>
        protected static uint Sum(byte[] d, int start, int length)
        {
            uint s = 0; for (int k = 0; k < length; k++) s += d[start + k];
            uint r = 0; int[] to = { 7, 5, 3, 2, 6, 1, 4, 0 };
            for (int b = 0; b < 32; b++) if ((s >> b & 1) != 0) r |= 1u << (b & ~7 | to[b & 7]);
            return r;
        }

        /// <summary>Backs up what is on disk, then writes: a full temporary copy first, so a crash cannot leave half a save.</summary>
        public string Write()
        {
            Seal(); Check(Data); byte[] now = Fresh();
            int user = Path.IndexOf(@"\UserData\", StringComparison.OrdinalIgnoreCase);   // not among the game's own save files
            string dir = System.IO.Path.Combine(user > 0 ? Path.Substring(0, user) + @"\UserData" : System.IO.Path.GetDirectoryName(Path), "PlayerEditorBackups"); Directory.CreateDirectory(dir);
            string name = System.IO.Path.GetFileNameWithoutExtension(Path) + " " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss"), backup = System.IO.Path.Combine(dir, name + ".dat");
            for (int i = 2; File.Exists(backup); i++) backup = System.IO.Path.Combine(dir, name + " (" + i + ").dat");
            File.WriteAllBytes(backup, now);
            string temp = Path + ".new"; try { File.WriteAllBytes(temp, Data); File.Replace(temp, Path, null); } finally { try { if (File.Exists(temp)) File.Delete(temp); } catch { } }
            onDisk = (byte[])Data.Clone(); return backup;
        }
        /// <summary>What is on disk now, or an error when the game has written it since.</summary>
        public byte[] Fresh()
        {
            byte[] now = Read(Path); if (now.Length != onDisk.Length) throw new SaveException("This save has changed since it was opened. Reload it first.");
            for (int i = 0; i < now.Length; i++) if (now[i] != onDisk[i]) throw new SaveException("The game has saved since this file was opened. Reload it first, so that newer progress is not overwritten.");
            return now;
        }
        public void Undo() { Data = (byte[])onDisk.Clone(); }
        public bool Changed { get { for (int i = 0; i < Data.Length; i++) if (Data[i] != onDisk[i]) return true; return false; } }
    }

    public class SaveFile : GameFile
    {
        public const int Size = 0xD4000, Slots = 200, SlotSize = 0xC8, SlotsAt = 0x5C769, SuccessAt = 0x59A01, SuccessSize = 0x2D68;
        public const int State = SuccessAt + 0x10;   // the player's record, then the rest of the Success game
        static readonly int[] Start = { 0x88, 0x218B0, 0x21A1A, 0x5851A, 0x5851E, 0x58556, 0x58563, 0x58567, 0x59A01, 0x5C769, 0x663A9, 0x663DF, 0x6642F, 0x6A69B, 0xAE69B };
        static readonly int[] Length = { 0x21828, 0x16A, 0x36B00, 4, 0x38, 0xD, 4, 0x149A, 0x2D68, 0x9C40, 0x36, 0x50, 0x426C, 0x44000, 0x1DAA8 };

        public static SaveFile Load(string path) { var s = new SaveFile(); s.Open(path); return s; }

        protected override void Check(byte[] d)
        {
            if (!Marked(d, Size)) throw new SaveException("This is not a main save of MLB Power Pros 2008 (pm3usma.dat, 848 KB).");
            for (int i = 0; i < Start.Length; i++)
                if (Get32(d, 0x48 + 4 * i) != Sum(d, Start[i], Length[i])) throw new SaveException("This save is damaged (part " + i + " fails its own check), so the editor leaves it alone.");
        }
        protected override void Seal() { for (int i = 8; i <= 9; i++) Put32(Data, 0x48 + 4 * i, Sum(Data, Start[i], Length[i])); }

        public bool Used(int slot) { for (int i = 0; i < SlotSize; i++) if (Data[SlotsAt + slot * SlotSize + i] != 0) return true; return false; }
        public byte[] GetSlot(int slot) { return Fields.Unpack(Data, SlotsAt + slot * SlotSize, Fields.Save); }
        public void SetSlot(int slot, byte[] fields)
        {
            int o = SlotsAt + slot * SlotSize; Array.Clear(Data, o, Fields.SaveBytes);
            if (fields == null) Array.Clear(Data, o, SlotSize); else Fields.Pack(fields, Fields.Save).CopyTo(Data, o);
        }
        /// <summary>Slots come in 5 groups of 40: 18 for pitchers, then 22 for everyone else (0x8079B658).</summary>
        public static bool PitcherSlot(int slot) { return slot % 40 < 18; }
        public static int FreeSlot(bool pitcher, Func<int, bool> taken) { for (int i = 0; i < Slots; i++) if (PitcherSlot(i) == pitcher && !taken(i)) return i; return -1; }

        /// <summary>A Success game saved part-way.</summary>
        public bool SuccessInProgress { get { for (int i = 0x10; i < SuccessSize; i++) if (Data[SuccessAt + i] != 0) return true; return false; } }

    }

    /// <summary>Finds the recompilation's saves and tells whether it is running.</summary>
    public static class Game
    {
        public const string Exe = "MLBPowerPros2008";
        public static bool Running { get { try { return Process.GetProcessesByName(Exe).Length > 0; } catch { return false; } } }

        /// <summary>Folders called UserData that hold this game's saves.</summary>
        public static List<string> FindUserData()
        {
            var r = new List<string>();
            foreach (var p in SafeProcesses()) try { Add(r, System.IO.Path.Combine(System.IO.Path.GetDirectoryName(p.MainModule.FileName), "UserData")); } catch { }
            var roots = new List<string>();
            foreach (var d in DriveInfo.GetDrives()) try { if (d.DriveType == DriveType.Fixed && d.IsReady) roots.Add(d.RootDirectory.FullName); } catch { }
            var clock = Stopwatch.StartNew(); var queue = new Queue<KeyValuePair<string, int>>(); foreach (var x in roots) queue.Enqueue(new KeyValuePair<string, int>(x, 0));
            while (queue.Count > 0 && clock.ElapsedMilliseconds < 8000)
            {
                var at = queue.Dequeue(); string[] subs; try { subs = Directory.GetDirectories(at.Key); } catch { continue; }
                foreach (string s in subs)
                {
                    string n = System.IO.Path.GetFileName(s);
                    if (n == "UserData") { Add(r, s); continue; }
                    bool trail = Like(n, "quiver") || Like(n, "power pros") || Like(n, "powerpros") || n == "data" || n == "apps" || n == "Game";
                    if (at.Value >= 3 && !trail || at.Value > 10 || n.StartsWith("$") || n.StartsWith(".") || Like(n, "Windows") || n == "ProgramData" || n == "node_modules" || n == "workspace" || n == "mods") continue;
                    queue.Enqueue(new KeyValuePair<string, int>(s, at.Value + 1));
                }
            }
            return r;
        }
        static Process[] SafeProcesses() { try { return Process.GetProcessesByName(Exe); } catch { return new Process[0]; } }
        static bool Like(string s, string part) { return s.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0; }
        static void Add(List<string> r, string userData) { if (!r.Contains(userData) && SavesIn(userData).Count > 0) r.Add(userData); }

        /// <summary>Normal save first, then one per set of roster mods.</summary>
        public static List<KeyValuePair<string, string>> SavesIn(string userData)
        {
            var r = new List<KeyValuePair<string, string>>();
            string normal = System.IO.Path.Combine(userData, @"NAND\title\00010000\524c3845\data\pm3usma.dat");
            if (File.Exists(normal)) r.Add(new KeyValuePair<string, string>("Normal save", normal));
            string mods = System.IO.Path.Combine(userData, "ModSaves");
            if (Directory.Exists(mods)) foreach (string d in Directory.GetDirectories(mods))
                    foreach (string f in Directory.GetFiles(d, "pm3usma.dat", SearchOption.AllDirectories)) if (!f.Contains("PlayerEditorBackups")) r.Add(new KeyValuePair<string, string>("Mod save: " + System.IO.Path.GetFileName(d), f));
            return r;
        }
    }
}
