// MLB Life careers: pm3usmy0.dat to pm3usmy2.dat, one file per career, next to the main save.
using System;
using System.Collections.Generic;
using System.IO;

namespace PlayerEditor
{
    public class LifeFile : GameFile
    {
        const int Size = 0xF8000, Start = 0x88, HeadLength = 0xBC, AllLength = 0xF2264;
        const int Head = 0x94, Live = 0x8EDB8, Mine = 0x47FB4;   // the copy shown in the load menu, the player among the 1,498 of the league, the career itself
        public int Number;

        public static LifeFile Load(string path) { var s = new LifeFile(); s.Open(path); string n = System.IO.Path.GetFileNameWithoutExtension(path); s.Number = n.Length > 0 && char.IsDigit(n[n.Length - 1]) ? n[n.Length - 1] - '0' + 1 : 1; return s; }
        public static List<string> Beside(string mainSave)
        {
            var r = new List<string>(); string dir = System.IO.Path.GetDirectoryName(mainSave);
            for (int i = 0; i < 3; i++) { string f = System.IO.Path.Combine(dir, "pm3usmy" + i + ".dat"); if (File.Exists(f)) r.Add(f); } return r;
        }

        protected override void Check(byte[] d)
        {
            if (!Marked(d, Size)) throw new SaveException("This is not an MLB Life save of MLB Power Pros 2008.");
            if (Get32(d, 0x48) != Sum(d, Start, HeadLength) || Get32(d, 0x4C) != Sum(d, Start, AllLength)) throw new SaveException("This MLB Life save is damaged (it fails its own check), so the editor leaves it alone.");
            if (d[Live] << 8 != (d[Mine] << 8 & 0xFF00) || d[Live + 1] != d[Mine + 1]) throw new SaveException("This MLB Life save has no player where one is expected, so the editor leaves it alone.");
        }
        protected override void Seal() { Put32(Data, 0x48, Sum(Data, Start, HeadLength)); Put32(Data, 0x4C, Sum(Data, Start, AllLength)); }

        public byte[] GetPlayer() { return Packed.ToFields(Data, Live); }
        public void Apply(byte[] old, byte[] now) { Packed.Apply(Data, Live, old, now); Packed.Apply(Data, Head, old, now); }

        // Money is kept in hundreds of dollars.
        int Get(int o) { return (int)Get32(Data, Mine + o); }
        void Put(int o, int v) { Put32(Data, Mine + o, (uint)v); }
        public const int Most = 9999999;
        public int Money { get { return Get(0x50); } set { Put(0x50, value); } }
        public int Salary { get { return Get(0x44); } set { Put(0x44, value); } }
        public int Fans { get { return Get(0x68); } set { Put(0x68, value); } }
        public int Vitality { get { return Data[Mine + 4]; } set { Data[Mine + 4] = (byte)value; } }
        public int Fatigue { get { return Data[Mine + 5]; } set { Data[Mine + 5] = (byte)value; } }
        public int Year { get { return Get16(0x88) >> 4 & 0xFFF; } }
    }
}
