using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

class IconTool
{
    const uint LOAD_LIBRARY_AS_DATAFILE = 0x00000002;
    static readonly IntPtr RT_ICON = (IntPtr)3;
    static readonly IntPtr RT_GROUP_ICON = (IntPtr)14;

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern IntPtr LoadLibraryExW(string file, IntPtr hFile, uint flags);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr FindResourceExW(IntPtr hModule, IntPtr type, IntPtr name, ushort lang);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr FindResourceW(IntPtr hModule, IntPtr name, IntPtr type);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr LoadResource(IntPtr hModule, IntPtr hResInfo);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr LockResource(IntPtr hResData);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern uint SizeofResource(IntPtr hModule, IntPtr hResInfo);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool FreeLibrary(IntPtr hModule);

    delegate bool EnumResNameProc(IntPtr hModule, IntPtr type, IntPtr name, IntPtr lParam);
    delegate bool EnumResLangProc(IntPtr hModule, IntPtr type, IntPtr name, ushort lang, IntPtr lParam);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool EnumResourceNamesW(IntPtr hModule, IntPtr type, EnumResNameProc proc, IntPtr lParam);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool EnumResourceLanguagesW(IntPtr hModule, IntPtr type, IntPtr name, EnumResLangProc proc, IntPtr lParam);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern IntPtr BeginUpdateResourceW(string file, bool deleteExisting);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool UpdateResourceW(IntPtr hUpdate, IntPtr type, IntPtr name, ushort lang, byte[] data, uint cb);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool EndUpdateResourceW(IntPtr hUpdate, bool discard);

    class ResName
    {
        public bool IsInt;
        public int Id;
        public string Name;
        public override string ToString() { return IsInt ? Id.ToString() : Name; }
    }

    class IconEntry
    {
        public byte Width, Height, ColorCount, Reserved;
        public ushort Planes, BitCount;
        public uint BytesInRes;
        public ushort Id;
        public byte[] Data;
    }

    class IconGroup
    {
        public ResName Name;
        public List<IconEntry> Entries = new List<IconEntry>();
        public int MaxSize { get { int m = 0; foreach (var e in Entries) { int w = e.Width == 0 ? 256 : e.Width; int h = e.Height == 0 ? 256 : e.Height; if (w * h > m) m = w * h; } return m; } }
    }

    static ResName ToResName(IntPtr p)
    {
        long v = p.ToInt64();
        if ((v >> 16) == 0) return new ResName { IsInt = true, Id = (int)(v & 0xFFFF) };
        return new ResName { IsInt = false, Name = Marshal.PtrToStringUni(p) };
    }

    static List<ResName> EnumNames(IntPtr mod, IntPtr type)
    {
        var list = new List<ResName>();
        EnumResourceNamesW(mod, type, (h, t, n, l) => { list.Add(ToResName(n)); return true; }, IntPtr.Zero);
        return list;
    }

    static List<ushort> EnumLangs(IntPtr mod, IntPtr type, ResName name)
    {
        var list = new List<ushort>();
        IntPtr pn = name.IsInt ? (IntPtr)name.Id : Marshal.StringToHGlobalUni(name.Name);
        try
        {
            EnumResourceLanguagesW(mod, type, pn, (h, t, n, lang, l) => { list.Add(lang); return true; }, IntPtr.Zero);
        }
        finally { if (!name.IsInt) Marshal.FreeHGlobal(pn); }
        return list;
    }

    static byte[] ReadRes(IntPtr mod, IntPtr type, ResName name)
    {
        IntPtr pn = name.IsInt ? (IntPtr)name.Id : Marshal.StringToHGlobalUni(name.Name);
        try
        {
            IntPtr info = FindResourceW(mod, pn, type);
            if (info == IntPtr.Zero) return null;
            uint size = SizeofResource(mod, info);
            IntPtr data = LoadResource(mod, info);
            if (data == IntPtr.Zero) return null;
            IntPtr p = LockResource(data);
            if (p == IntPtr.Zero) return null;
            var bytes = new byte[size];
            Marshal.Copy(p, bytes, 0, (int)size);
            return bytes;
        }
        finally { if (!name.IsInt) Marshal.FreeHGlobal(pn); }
    }

    static List<IconGroup> LoadGroups(IntPtr mod)
    {
        var groups = new List<IconGroup>();
        foreach (var gname in EnumNames(mod, RT_GROUP_ICON))
        {
            var raw = ReadRes(mod, RT_GROUP_ICON, gname);
            if (raw == null || raw.Length < 6) continue;
            int count = BitConverter.ToUInt16(raw, 4);
            var g = new IconGroup { Name = gname };
            for (int i = 0; i < count; i++)
            {
                int off = 6 + i * 14;
                if (off + 14 > raw.Length) break;
                var e = new IconEntry
                {
                    Width = raw[off], Height = raw[off + 1], ColorCount = raw[off + 2], Reserved = raw[off + 3],
                    Planes = BitConverter.ToUInt16(raw, off + 4),
                    BitCount = BitConverter.ToUInt16(raw, off + 6),
                    BytesInRes = BitConverter.ToUInt32(raw, off + 8),
                    Id = BitConverter.ToUInt16(raw, off + 12)
                };
                e.Data = ReadRes(mod, RT_ICON, new ResName { IsInt = true, Id = e.Id });
                if (e.Data != null) g.Entries.Add(e);
            }
            groups.Add(g);
        }
        return groups;
    }

    static byte[] BuildIco(IconGroup g)
    {
        var ms = new MemoryStream();
        var bw = new BinaryWriter(ms);
        bw.Write((ushort)0); bw.Write((ushort)1); bw.Write((ushort)g.Entries.Count);
        int offset = 6 + 16 * g.Entries.Count;
        foreach (var e in g.Entries)
        {
            bw.Write(e.Width); bw.Write(e.Height); bw.Write(e.ColorCount); bw.Write(e.Reserved);
            bw.Write(e.Planes); bw.Write(e.BitCount);
            bw.Write((uint)e.Data.Length); bw.Write((uint)offset);
            offset += e.Data.Length;
        }
        foreach (var e in g.Entries) bw.Write(e.Data);
        bw.Flush();
        return ms.ToArray();
    }

    static void SavePng(string icoPath, string pngPath, int minSize)
    {
        var dec = new IconBitmapDecoder(new Uri(icoPath, UriKind.Absolute), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        BitmapFrame best = null; int bestArea = -1;
        foreach (var f in dec.Frames)
        {
            if (f.PixelWidth < minSize) continue;
            if (f.PixelWidth * f.PixelHeight > bestArea) { best = f; bestArea = f.PixelWidth * f.PixelHeight; }
        }
        if (best == null) foreach (var f in dec.Frames) { if (f.PixelWidth * f.PixelHeight > bestArea) { best = f; bestArea = f.PixelWidth * f.PixelHeight; } }
        if (best != null)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(best));
            using (var fs = File.Create(pngPath)) enc.Save(fs);
        }
    }

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            if (args.Length >= 2 && args[0] == "list") return List(args[1]);
            if (args.Length >= 3 && args[0] == "extract") return Extract(args[1], args[2]);
            if (args.Length >= 3 && args[0] == "set") return SetIcon(args[1], args[2], args.Length > 3 && args[3] == "--backup");
            if (args.Length >= 3 && args[0] == "makeico") return MakeIco(args[1], args[2], args.Length > 3 ? args[3] : null);
            if (args.Length >= 3 && args[0] == "trim") return TrimAlpha(args[1], args[2]);
            if (args.Length >= 3 && args[0] == "compose") return Compose(args[1], args[2]);
            if (args.Length >= 3 && args[0] == "sheet") return Sheet(args[1], args[2]);
            Console.Error.WriteLine("usage: IconTool list <exe> | extract <exe> <outdir> | makeico <png> <ico> [x,y,w,h] | set <exe> <ico> [--backup]");
            return 2;
        }
        catch (Exception ex) { Console.Error.WriteLine("ERROR: " + ex.Message); return 1; }
    }

    static BitmapSource TrimAlpha(BitmapSource src)
    {
        var conv = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
        int w = conv.PixelWidth, h = conv.PixelHeight, stride = w * 4;
        var px = new byte[stride * h];
        conv.CopyPixels(px, stride, 0);
        int minX = w, minY = h, maxX = -1, maxY = -1;
        for (int y = 0; y < h; y++)
        {
            int row = y * stride;
            for (int x = 0; x < w; x++)
            {
                if (px[row + x * 4 + 3] > 8)
                {
                    if (x < minX) minX = x; if (x > maxX) maxX = x;
                    if (y < minY) minY = y; if (y > maxY) maxY = y;
                }
            }
        }
        if (maxX < 0) return conv;
        return new CroppedBitmap(conv, new Int32Rect(minX, minY, maxX - minX + 1, maxY - minY + 1));
    }

    static int TrimAlpha(string pngPath, string outPath)
    {
        var src = BitmapFrame.Create(new Uri(pngPath, UriKind.Absolute), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        var logo = TrimAlpha(src);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(logo));
        using (var fs = File.Create(outPath)) enc.Save(fs);
        Console.WriteLine("trimmed " + logo.PixelWidth + "x" + logo.PixelHeight + " -> " + outPath);
        return 0;
    }

    static Color Hex(string s) { return (Color)ColorConverter.ConvertFromString(s); }

    static BitmapSource Silhouette(BitmapSource src, byte alphaScale)
    {
        var conv = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
        int w = conv.PixelWidth, h = conv.PixelHeight, stride = w * 4;
        var px = new byte[stride * h];
        conv.CopyPixels(px, stride, 0);
        for (int i = 0; i < px.Length; i += 4)
        {
            int a = px[i + 3] * alphaScale / 255;
            px[i] = 18; px[i + 1] = 2; px[i + 2] = 28; px[i + 3] = (byte)a;
        }
        var wb = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgra32, null);
        wb.WritePixels(new Int32Rect(0, 0, w, h), px, stride, 0);
        wb.Freeze();
        return wb;
    }

    static void WriteIco(BitmapSource source, string icoPath)
    {
        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 96, 128, 256 };
        var imgs = new List<byte[]>();
        foreach (int s in sizes)
        {
            var dv = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(dv, BitmapScalingMode.HighQuality);
            using (var dc = dv.RenderOpen()) dc.DrawImage(source, new System.Windows.Rect(0, 0, s, s));
            var rtb = new RenderTargetBitmap(s, s, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var ms = new MemoryStream()) { enc.Save(ms); imgs.Add(ms.ToArray()); }
        }
        var ico = new MemoryStream();
        var bw = new BinaryWriter(ico);
        bw.Write((ushort)0); bw.Write((ushort)1); bw.Write((ushort)sizes.Length);
        int offset = 6 + 16 * sizes.Length;
        for (int i = 0; i < sizes.Length; i++)
        {
            int s = sizes[i];
            bw.Write((byte)(s >= 256 ? 0 : s)); bw.Write((byte)(s >= 256 ? 0 : s));
            bw.Write((byte)0); bw.Write((byte)0);
            bw.Write((ushort)1); bw.Write((ushort)32);
            bw.Write((uint)imgs[i].Length); bw.Write((uint)offset);
            offset += imgs[i].Length;
        }
        foreach (var d in imgs) bw.Write(d);
        bw.Flush();
        File.WriteAllBytes(icoPath, ico.ToArray());
        var big = BitmapFrame.Create(new Uri(icoPath, UriKind.Absolute), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        var enc2 = new PngBitmapEncoder(); enc2.Frames.Add(big);
        string preview = Path.Combine(Path.GetDirectoryName(icoPath), Path.GetFileNameWithoutExtension(icoPath) + "-256.png");
        using (var fs = File.Create(preview)) enc2.Save(fs);
        Console.WriteLine("wrote " + icoPath + " (" + sizes.Length + " sizes) and " + preview);
    }

    static int Compose(string pngPath, string icoPath)
    {
        var src = BitmapFrame.Create(new Uri(pngPath, UriKind.Absolute), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        var logo = TrimAlpha(src);
        var shadow = Silhouette(logo, 70);
        const int S = 1024;
        var bg = new LinearGradientBrush { StartPoint = new Point(0.5, 0), EndPoint = new Point(0.5, 1) };
        bg.GradientStops.Add(new GradientStop(Hex("#0D0422"), 0.0));
        bg.GradientStops.Add(new GradientStop(Hex("#2A0E50"), 0.24));
        bg.GradientStops.Add(new GradientStop(Hex("#6E1D86"), 0.50));
        bg.GradientStops.Add(new GradientStop(Hex("#D63E86"), 0.74));
        bg.GradientStops.Add(new GradientStop(Hex("#FF8248"), 1.0));
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(bg, null, new Rect(0, 0, S, S));
            var glow = new RadialGradientBrush(Color.FromArgb(95, 255, 170, 130), Color.FromArgb(0, 255, 90, 160));
            dc.DrawEllipse(glow, null, new Point(S * 0.5, S * 0.54), S * 0.48, S * 0.48);
            var ringPen = new Pen(new SolidColorBrush(Color.FromArgb(34, 255, 238, 214)), S * 0.003);
            dc.DrawEllipse(null, ringPen, new Point(S * 0.5, S * 0.5), S * 0.435, S * 0.435);
            dc.DrawEllipse(null, ringPen, new Point(S * 0.5, S * 0.5), S * 0.475, S * 0.475);
            double maxW = S * 0.74, maxH = S * 0.64;
            double scale = Math.Min(maxW / logo.PixelWidth, maxH / logo.PixelHeight);
            double dw = logo.PixelWidth * scale, dh = logo.PixelHeight * scale;
            double x = (S - dw) / 2, y = (S - dh) / 2 - S * 0.012;
            dc.DrawImage(shadow, new Rect(x + S * 0.007, y + S * 0.012, dw, dh));
            dc.DrawImage(logo, new Rect(x, y, dw, dh));
            var borderPen = new Pen(new SolidColorBrush(Color.FromArgb(100, 255, 240, 216)), S * 0.0035);
            dc.DrawRectangle(null, borderPen, new Rect(S * 0.035, S * 0.035, S * 0.93, S * 0.93));
        }
        var rtb = new RenderTargetBitmap(S, S, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        var pngEnc = new PngBitmapEncoder(); pngEnc.Frames.Add(BitmapFrame.Create(rtb));
        string bigPng = Path.Combine(Path.GetDirectoryName(icoPath), "gta6-icon-1024.png");
        using (var fs = File.Create(bigPng)) pngEnc.Save(fs);
        WriteIco(rtb, icoPath);
        Console.WriteLine("composed " + bigPng);
        return 0;
    }

    static int Sheet(string icoPath, string outPath)
    {
        var dec = new IconBitmapDecoder(new Uri(icoPath, UriKind.Absolute), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        var frames = new List<BitmapFrame>();
        foreach (var f in dec.Frames) if (f.PixelWidth <= 160) frames.Add(f);
        frames.Sort((a, b) => a.PixelWidth.CompareTo(b.PixelWidth));
        int w = 1000, h = 640;
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(22, 18, 32)), null, new Rect(0, 0, w, 320));
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(238, 238, 242)), null, new Rect(0, 320, w, 320));
            double x = 30;
            var tf = new Typeface("Segoe UI");
            foreach (var fr in frames)
            {
                int s = fr.PixelWidth;
                double y1 = 300 - s, y2 = 620 - s;
                dc.DrawImage(fr, new Rect(x, y1, s, s));
                dc.DrawImage(fr, new Rect(x, y2, s, s));
                var ft = new FormattedText(s.ToString(), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 12, new SolidColorBrush(Color.FromRgb(180, 180, 190)), 1.0);
                dc.DrawText(ft, new Point(x, 306));
                var ft2 = new FormattedText(s.ToString(), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 12, new SolidColorBrush(Color.FromRgb(60, 60, 70)), 1.0);
                dc.DrawText(ft2, new Point(x, 626));
                x += Math.Max(s, 44) + 22;
            }
        }
        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
        using (var fs = File.Create(outPath)) enc.Save(fs);
        Console.WriteLine("sheet: " + outPath);
        return 0;
    }

    static int MakeIco(string pngPath, string icoPath, string cropSpec)
    {
        var src = BitmapFrame.Create(new Uri(pngPath, UriKind.Absolute), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        BitmapSource source = src;
        if (!string.IsNullOrWhiteSpace(cropSpec))
        {
            var p = cropSpec.Split(',');
            var rect = new Int32Rect(int.Parse(p[0]), int.Parse(p[1]), int.Parse(p[2]), int.Parse(p[3]));
            source = new CroppedBitmap(src, rect);
        }
        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 96, 128, 256 };
        var imgs = new List<byte[]>();
        var dims = new List<int>();
        foreach (int s in sizes)
        {
            var dv = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(dv, BitmapScalingMode.HighQuality);
            using (var dc = dv.RenderOpen())
            {
                double sc = Math.Min((double)s / source.PixelWidth, (double)s / source.PixelHeight);
                double dw = source.PixelWidth * sc, dh = source.PixelHeight * sc;
                dc.DrawImage(source, new System.Windows.Rect((s - dw) / 2, (s - dh) / 2, dw, dh));
            }
            var rtb = new RenderTargetBitmap(s, s, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var ms = new MemoryStream()) { enc.Save(ms); imgs.Add(ms.ToArray()); }
            dims.Add(s);
        }
        var ico = new MemoryStream();
        var bw = new BinaryWriter(ico);
        bw.Write((ushort)0); bw.Write((ushort)1); bw.Write((ushort)sizes.Length);
        int offset = 6 + 16 * sizes.Length;
        for (int i = 0; i < sizes.Length; i++)
        {
            int s = sizes[i];
            bw.Write((byte)(s >= 256 ? 0 : s)); bw.Write((byte)(s >= 256 ? 0 : s));
            bw.Write((byte)0); bw.Write((byte)0);
            bw.Write((ushort)1); bw.Write((ushort)32);
            bw.Write((uint)imgs[i].Length); bw.Write((uint)offset);
            offset += imgs[i].Length;
        }
        foreach (var d in imgs) bw.Write(d);
        bw.Flush();
        File.WriteAllBytes(icoPath, ico.ToArray());
        // preview at 256
        var big = BitmapFrame.Create(new Uri(icoPath, UriKind.Absolute), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        var enc2 = new PngBitmapEncoder(); enc2.Frames.Add(big);
        string preview = Path.Combine(Path.GetDirectoryName(icoPath), Path.GetFileNameWithoutExtension(icoPath) + "-256.png");
        using (var fs = File.Create(preview)) enc2.Save(fs);
        Console.WriteLine("wrote " + icoPath + " (" + sizes.Length + " sizes) and " + preview);
        return 0;
    }

    static int List(string exe)
    {
        IntPtr mod = LoadLibraryExW(exe, IntPtr.Zero, LOAD_LIBRARY_AS_DATAFILE);
        if (mod == IntPtr.Zero) { Console.Error.WriteLine("cannot open " + exe + " (err " + Marshal.GetLastWin32Error() + ")"); return 1; }
        try
        {
            var groups = LoadGroups(mod);
            Console.WriteLine("icon groups in " + exe + ": " + groups.Count);
            foreach (var g in groups)
            {
                Console.WriteLine("group " + g.Name + ": " + g.Entries.Count + " entries");
                foreach (var e in g.Entries)
                    Console.WriteLine("  id=" + e.Id + " " + (e.Width == 0 ? 256 : e.Width) + "x" + (e.Height == 0 ? 256 : e.Height) + " bpp=" + e.BitCount + " bytes=" + e.Data.Length);
            }
            Console.WriteLine("total RT_ICON entries: " + EnumNames(mod, RT_ICON).Count);
        }
        finally { FreeLibrary(mod); }
        return 0;
    }

    static int Extract(string exe, string outDir)
    {
        Directory.CreateDirectory(outDir);
        IntPtr mod = LoadLibraryExW(exe, IntPtr.Zero, LOAD_LIBRARY_AS_DATAFILE);
        if (mod == IntPtr.Zero) { Console.Error.WriteLine("cannot open " + exe); return 1; }
        try
        {
            var groups = LoadGroups(mod);
            int n = 0;
            foreach (var g in groups)
            {
                string baseName = "icon-" + (g.Name.IsInt ? "id" + g.Name.Id : g.Name.Name);
                string ico = Path.Combine(outDir, baseName + ".ico");
                File.WriteAllBytes(ico, BuildIco(g));
                SavePng(ico, Path.Combine(outDir, baseName + "-max.png"), 0);
                Console.WriteLine("wrote " + ico + " (" + g.Entries.Count + " entries, max " + Math.Sqrt(g.MaxSize) + "px)");
                n++;
            }
            Console.WriteLine("groups: " + n);
        }
        finally { FreeLibrary(mod); }
        return 0;
    }

    static int SetIcon(string exe, string icoPath, bool backup)
    {
        byte[] ico = File.ReadAllBytes(icoPath);
        if (ico.Length < 6 || BitConverter.ToUInt16(ico, 0) != 0 || BitConverter.ToUInt16(ico, 2) != 1)
            throw new Exception("not an .ico file: " + icoPath);
        int count = BitConverter.ToUInt16(ico, 4);
        var entries = new List<byte[]>();
        var metas = new List<byte[]>();
        int maxArea = 0;
        for (int i = 0; i < count; i++)
        {
            int off = 6 + i * 16;
            uint size = BitConverter.ToUInt32(ico, off + 8);
            uint dataOff = BitConverter.ToUInt32(ico, off + 12);
            if (dataOff + size > ico.Length) throw new Exception("truncated ico entry " + i);
            var data = new byte[size];
            Array.Copy(ico, (int)dataOff, data, 0, (int)size);
            entries.Add(data);
            var meta = new byte[14];
            Array.Copy(ico, off, meta, 0, 8); // width,height,colors,reserved,planes,bitcount
            Array.Copy(BitConverter.GetBytes(size), 0, meta, 8, 4);
            int w = ico[off] == 0 ? 256 : ico[off], h = ico[off + 1] == 0 ? 256 : ico[off + 1];
            if (w * h > maxArea) maxArea = w * h;
            metas.Add(meta);
        }

        // Backups are opt-in: larp.exe is rebuilt constantly and .bak files
        // only pile up (the launcher deletes them from the maintenance page).
        if (backup) {
            string bak = exe + ".bak-icon-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            File.Copy(exe, bak, false);
            Console.WriteLine("backup: " + bak);
        }

        IntPtr mod = LoadLibraryExW(exe, IntPtr.Zero, LOAD_LIBRARY_AS_DATAFILE);
        var oldGroups = mod != IntPtr.Zero ? LoadGroups(mod) : new List<IconGroup>();
        var oldIconNames = mod != IntPtr.Zero ? EnumNames(mod, RT_ICON) : new List<ResName>();
        if (mod != IntPtr.Zero) FreeLibrary(mod);

        IntPtr hUpdate = BeginUpdateResourceW(exe, false);
        if (hUpdate == IntPtr.Zero) throw new Exception("BeginUpdateResource failed (err " + Marshal.GetLastWin32Error() + ")");
        bool ok = true;
        try
        {
            // remove every existing icon group and icon under every language
            // (deleting a resource = UpdateResource with null data)
            foreach (var g in oldGroups)
            {
                foreach (var lang in EnumLangsFromFile(exe, RT_GROUP_ICON, g.Name))
                    ok &= UpdateResourceW(hUpdate, RT_GROUP_ICON, NamePtr(g.Name), lang, null, 0);
            }
            foreach (var nm in oldIconNames)
            {
                foreach (var lang in EnumLangsFromFile(exe, RT_ICON, nm))
                    ok &= UpdateResourceW(hUpdate, RT_ICON, NamePtr(nm), lang, null, 0);
            }
            ushort langId = 1033;
            for (int i = 0; i < entries.Count; i++)
                ok &= UpdateResourceW(hUpdate, RT_ICON, (IntPtr)(i + 1), langId, entries[i], (uint)entries[i].Length);
            var grp = new MemoryStream();
            var bw = new BinaryWriter(grp);
            bw.Write((ushort)0); bw.Write((ushort)1); bw.Write((ushort)entries.Count);
            for (int i = 0; i < metas.Count; i++)
            {
                bw.Write(metas[i], 0, 12);
                bw.Write((ushort)(i + 1));
            }
            bw.Flush();
            var grpBytes = grp.ToArray();
            ok &= UpdateResourceW(hUpdate, RT_GROUP_ICON, (IntPtr)1, langId, grpBytes, (uint)grpBytes.Length);
            if (!ok) throw new Exception("UpdateResource failed (err " + Marshal.GetLastWin32Error() + ")");
        }
        finally
        {
            EndUpdateResourceW(hUpdate, !ok);
        }
        Console.WriteLine("icon set: " + exe + " <- " + icoPath + " (" + entries.Count + " entries, max " + Math.Sqrt(maxArea) + "px)");
        return ok ? 0 : 1;
    }

    static List<ushort> EnumLangsFromFile(string exe, IntPtr type, ResName name)
    {
        IntPtr mod = LoadLibraryExW(exe, IntPtr.Zero, LOAD_LIBRARY_AS_DATAFILE);
        if (mod == IntPtr.Zero) return new List<ushort> { 0, 1033 };
        try { return EnumLangs(mod, type, name); }
        finally { FreeLibrary(mod); }
    }

    static IntPtr NamePtr(ResName n)
    {
        return n.IsInt ? (IntPtr)n.Id : Marshal.StringToHGlobalUni(n.Name);
    }
}

