// The packed player (0xB0 bytes): how MLB Life saves and the roster file keep every player of the league.
using System;
using System.Collections.Generic;

namespace PlayerEditor
{
    public static class Packed
    {
        public const int Size = 0xB0;
        class Piece { public int Bit, Width, Field, Shift, Add; public bool Signed; }
        static readonly List<Piece> Map = Make();

        // <bit> . <width> = <field> [/ shift inside the field] [+ what to add to a stored number to get the field] [s = signed around 2]
        const string Numbers =
            "2BF.1=5C 284.1=52 288.5=55 28D.2=53/2 28F.2=53 291.8=54 2A0.4=D9 2A4.8=DA 2AC.4=57 2B0.4=58 2B4.3=59 2B7.4=5A 2BB.4=5B 2C0.5=CF 2C5.4=D0 2C9.5=D1 2CE.4=D2 2D2.4=D3 2D6.4=D4 2DA.4=D5 2E0.4=D6 " +
            "2E4.1=5D 2E5.8=5E 2ED.1=5F 2EE.8=60 2F6.4=62 2FA.3=63 2FD.3=64 300.3=65 303.3=66 306.3=67 309.3=68 30C.3=69 30F.3=6A 312.3=6B 315.3=6C 318.3=6D 31B.3=6E " +
            "320.3=BD 323.3=BE 326.3=BF 329.3=C0 32C.3=C1 32F.3=C2 332.3=C3 335.3=C4 338.3=C5 33B.2=C6 33D.2=C7 340.2=C8 342.2=C9 344.2=CA 346.2=CB 348.2=CC 34A.2=CD 34C.2=CE " +
            "34E.2=70 350.2=6F 354.3=71 357.4=72-1 360.8=73 368.4=74 36C.4=75 370.4=76 374.4=77 37A.3=78s 37D.3=79s 3A7.3=7A 3C6.8=8C-80 3CE.8=8D 3D6.8=8E " +
            "414.11=91-1900 420.4=92 424.5=93 429.6=95 42F.2=DD 431.8=DE 440.2=DF 442.8=E0 44A.2=DB 44C.8=DC 460.6=E1 466.8=E2 46E.5=94 473.1=E7 480.8=E3 488.8=E4 490.8=E5 498.8=E6 " +
            "500.8=AE 510.8=B0 518.8=B1 520.8=B2 528.8=B3 530.8=B4 538.8=B5 540.8=B6 548.8=B7 550.8=BA+4 558.8=BB 560.8=B8+15 568.8=B9 570.8=BC";
        // Ability bits: <bit> = <field><bit in the field>. Where the game reads two bits for one ability, the second is in Twins.
        const string Bits =
            "352=827 353=826 378=825 379=824 380=7E4 381=811 382=810 383=7E6 384=7C6 385=7B2 386=7B1 387=7B0 388=7C5 389=7C4 38A=831 38B=830 38C=7C3 38D=7C2 38E=7C1 38F=7C0 390=7D7 391=807 392=806 393=7F1 394=7F0 395=805 396=804 " +
            "397=7E1 398=7E7 399=803 39A=802 39B=801 39C=800 39D=817 39E=816 39F=7D3 3A0=7E3 3A1=815 3A2=814 3A3=7C7 3A4=7E2 3A5=7F7 3A6=7E5 3AA=7D0 3AB=7D6 3AC=823 3AD=822 3AE=7D1 3AF=7B7 3B0=821 3B1=820 3B2=7F5 3B3=7F4 3B4=7F3 3B5=7F2 3B6=813 3B7=812 " +
            "3B9=7D2 3BB=7E0 3BC=864 3BD=7D5 3BE=7F6 3BF=7D4 3C0=837 3C1=836 3C2=835 3C3=834 3C4=833 3C5=832 3DE=871 3DF=870 3E0=887 3E1=886 3E2=875 3E3=874 3E4=883 3E5=882 3E6=897 3E7=896 3E8=895 3E9=894 3EA=841 3EB=851 3EC=877 3ED=876 " +
            "3EE=861 3EF=860 3F0=873 3F1=872 3F2=881 3F3=880 3F4=885 3F5=884 3F6=844 3F7=857 3F8=866 3F9=867 3FA=865 3FB=854 3FC=850 3FD=852 3FE=853 3FF=846 400=855 401=843 402=840 403=842 404=856 405=847 406=845 407=863 408=862";
        static readonly int[,] Twins = { { 0x3B8, 0x7D, 2 }, { 0x3BA, 0x7E, 0 } };

        static List<Piece> Make()
        {
            var r = new List<Piece> { new Piece { Bit = 0, Width = 8, Field = 0x4C }, new Piece { Bit = 8, Width = 8, Field = 0x4D } };
            for (int i = 0; i < 0x4C; i++) r.Add(new Piece { Bit = 16 + 8 * i, Width = 8, Field = i });
            foreach (string s in Numbers.Split(' '))
            {
                int eq = s.IndexOf('='), dot = s.IndexOf('.'); string f = s.Substring(eq + 1);
                var p = new Piece { Bit = Convert.ToInt32(s.Substring(0, dot), 16), Width = int.Parse(s.Substring(dot + 1, eq - dot - 1)), Field = Convert.ToInt32(f.Substring(0, 2), 16) };
                if (f.Length > 2) { if (f[2] == '/') p.Shift = f[3] - '0'; else if (f[2] == '-' || f[2] == '+') p.Add = int.Parse(f.Substring(2)); else p.Signed = true; } r.Add(p);
            }
            foreach (string s in Bits.Split(' '))
            {
                var p = new Piece { Bit = Convert.ToInt32(s.Substring(0, 3), 16), Width = 1, Field = Convert.ToInt32(s.Substring(4, 2), 16), Shift = s[6] - '0' }; var q = r[r.Count - 1];
                if (q.Width == 1 && q.Bit + 1 == p.Bit && q.Field == p.Field && q.Shift == p.Shift + 1) { q.Width = 2; q.Shift = p.Shift; } else r.Add(p);   // the two bits of one ability
            }
            for (int i = 0; i < 12; i++) { r.Add(new Piece { Bit = 0x4A0 + 8 * i, Width = 5, Field = 0x96 + 2 * i }); r.Add(new Piece { Bit = 0x4A5 + 8 * i, Width = 3, Field = 0x97 + 2 * i }); }
            return r;
        }

        static int Get(byte[] d, int at, int bit, int n) { int v = 0; for (int i = bit; i < bit + n; i++) v = v << 1 | d[at + (i >> 3)] >> (7 - (i & 7)) & 1; return v; }
        static void Set(byte[] d, int at, int bit, int n, int v)
        {
            for (int i = 0; i < n; i++) { int b = bit + i, m = 0x80 >> (b & 7), o = at + (b >> 3); d[o] = (byte)((v >> (n - 1 - i) & 1) != 0 ? d[o] | m : d[o] & ~m); }
        }
        static int Mask(Piece p) { return p.Shift == 0 && !(p.Field == 0x53) && !(p.Width <= 2 && p.Field >= 0x7B && p.Field <= 0x89) ? 0xFF : ((1 << p.Width) - 1) << p.Shift; }

        public static byte[] ToFields(byte[] d, int at)
        {
            var f = new byte[Fields.Save]; f[0x4E] = 3; f[0x4F] = 1; f[0x51] = 5; f[0x89] = 5;   // these are not stored; Success players have the same
            foreach (var p in Map)
            {
                int v = Get(d, at, p.Bit, p.Width); if (p.Signed) v = Math.Max(-2, Math.Min(2, v > 3 ? v - 8 : v)) + 2; else if (p.Add != 0) v = Math.Max(0, Math.Min(255, (p.Add > 0 ? (sbyte)v : v) + p.Add));
                f[p.Field] |= (byte)(v << p.Shift);
            }
            for (int i = 0; i < Twins.GetLength(0); i++) if (Get(d, at, Twins[i, 0], 1) != 0) f[Twins[i, 1]] |= (byte)(1 << Twins[i, 2]);
            Tidy(f); return f;
        }
        /// <summary>Out-of-range numbers become what the game makes of them.</summary>
        static void Tidy(byte[] f)
        {
            foreach (var m in Info.Max) if (f[m.Key] > m.Value) f[m.Key] = (byte)m.Value;
            if (f[0x8C] > 90) f[0x8C] = 90; if (f[0x62] < 1) f[0x62] = 1; if (f[0x62] > 10) f[0x62] = 10;
            for (int i = 0x74; i <= 0x77; i++) if (f[i] == 0) f[i] = 1;
            if (f[0x92] < 1) f[0x92] = 1; if (f[0x92] > 12) f[0x92] = 12; if (f[0x93] < 1) f[0x93] = 1;
            for (int i = 0xC6; i <= 0xCE; i++) if (f[i] == 2) f[i] = 3;
            if (f[0x5D] != 0 || f[0x5E] > 116) { f[0x5D] = 0; f[0x5E] = 116; } if (f[0x5F] != 0 || f[0x60] > 126) { f[0x5F] = 0; f[0x60] = 126; }
            foreach (var a in Info.Abilities) { int v = a.Get(f); if (a.Kind == 's' && v == 2) a.Set(f, 3); if (a.Kind == 'c' && a.Options.Length == 3 && v == 3 && a.Field != 0x7A) a.Set(f, 2); }
            foreach (int k in new[] { 0xDB, 0xDF }) if ((f[k] << 8 | f[k + 1]) > 999 && (f[k] << 8 | f[k + 1]) != 1023) { f[k] = 3; f[k + 1] = 0xE7; }
            if ((f[0xDD] << 8 | f[0xDE]) > 1000 && (f[0xDD] << 8 | f[0xDE]) != 1023) { f[0xDD] = 3; f[0xDE] = 0xE8; }
            if (f[0xD3] > 3) f[0xD3] = 3; if (f[0x71] > 3) f[0x71] = 3; if (f[0x6F] > 2) f[0x6F] = 2; if ((f[0x82] & 12) == 8) f[0x82] |= 4;
            if (f[0x96] == 1) f[0x97] = Player.FastballStrength(f[0x8C] + 80);
        }

        /// <summary>Writes only what changed, so everything the editor does not know stays as it was.</summary>
        public static void Apply(byte[] d, int at, byte[] old, byte[] now)
        {
            foreach (var p in Map)
            {
                int m = Mask(p); if ((old[p.Field] & m) == (now[p.Field] & m)) continue;
                int v = (now[p.Field] & m) >> p.Shift; if (p.Signed) v = v - 2 & 7; else v -= p.Add; Set(d, at, p.Bit, p.Width, v);
            }
            for (int i = 0; i < Twins.GetLength(0); i++) { int k = Twins[i, 1], m = 1 << Twins[i, 2]; if (((old[k] ^ now[k]) & m) != 0) Set(d, at, Twins[i, 0], 1, 0); }
        }
        /// <summary>A whole new player.</summary>
        public static byte[] Create(int id, byte[] fields)
        {
            var d = new byte[Size]; var none = new byte[Fields.Save]; var f = (byte[])fields.Clone(); f[0x4C] = (byte)(id >> 8); f[0x4D] = (byte)id;
            foreach (var p in Map) { int m = Mask(p), v = (f[p.Field] & m) >> p.Shift; if (p.Signed) v = v - 2 & 7; else v -= p.Add; Set(d, 0, p.Bit, p.Width, v); }
            foreach (int b in new[] { 0x271, 0x272, 0x278, 0x283 }) Set(d, 0, b, 1, 1);   // set in every player of the game's own roster
            return d;
        }
    }
}
