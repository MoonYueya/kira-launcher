using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Threading.Tasks;

// Downloads the official GTA VI artwork from rockstargames.com on first launch
// and derives the launcher's local assets (hero, cover, logo, icon) from it.
// Nothing copyrighted ships with the launcher; if the download fails the UI
// simply runs without artwork.
static class AssetFetcher
{
    const string PosterUrl = "https://www.rockstargames.com/VI/_next/static/media/poster_full.0az_iud2g3y4j.jpg?akim=1&imdensity=1&imwidth=3840";
    const string LogoUrl = "https://www.rockstargames.com/VI/_next/static/media/logo_vi.02gnpy7k4ozcz.png?akim=1&imdensity=1&imwidth=3840";
    const string UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Kira-Launcher";

    public static bool NeedsFetch(string assetsDir)
    {
        return !File.Exists(Path.Combine(assetsDir, "hero.jpg"))
            || !File.Exists(Path.Combine(assetsDir, "cover.jpg"))
            || !File.Exists(Path.Combine(assetsDir, "vi-trim.png"))
            || !File.Exists(Path.Combine(assetsDir, "vi-original.ico"));
    }

    public static void EnsureAsync(string assetsDir, Action onDone)
    {
        Task.Run(delegate
        {
            try
            {
                Directory.CreateDirectory(assetsDir);
                string poster = Path.Combine(assetsDir, "official-poster.jpg");
                string logo = Path.Combine(assetsDir, "official-logo.png");
                if (!File.Exists(poster)) Download(PosterUrl, poster);
                if (!File.Exists(logo)) Download(LogoUrl, logo);

                string hero = Path.Combine(assetsDir, "hero.jpg");
                string cover = Path.Combine(assetsDir, "cover.jpg");
                if (!File.Exists(hero)) File.Copy(poster, hero, true);
                if (!File.Exists(cover)) File.Copy(poster, cover, true);
                string trim = Path.Combine(assetsDir, "vi-trim.png");
                if (!File.Exists(trim)) File.Copy(logo, trim, true);
                string ico = Path.Combine(assetsDir, "vi-original.ico");
                if (!File.Exists(ico)) WriteIco(logo, ico);
            }
            catch { }
            if (onDone != null) { try { onDone(); } catch { } }
        });
    }

    static void Download(string url, string dest)
    {
        try { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; } catch { }
        var req = (HttpWebRequest)WebRequest.Create(url);
        req.UserAgent = UserAgent;
        req.Referer = "https://www.rockstargames.com/VI";
        req.Timeout = 30000;
        req.ReadWriteTimeout = 120000;
        req.AllowAutoRedirect = true;
        string tmp = dest + ".part";
        using (var resp = req.GetResponse())
        using (var s = resp.GetResponseStream())
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write))
        {
            byte[] buf = new byte[81920];
            int n;
            while ((n = s.Read(buf, 0, buf.Length)) > 0) fs.Write(buf, 0, n);
        }
        if (File.Exists(dest)) File.Delete(dest);
        File.Move(tmp, dest);
    }

    static void SaveCroppedJpeg(Image src, string dest, int w, int h)
    {
        double target = (double)w / h;
        double srcAspect = (double)src.Width / src.Height;
        Rectangle crop;
        if (srcAspect > target)
        {
            int cw = (int)Math.Round(src.Height * target);
            crop = new Rectangle((src.Width - cw) / 2, 0, cw, src.Height);
        }
        else
        {
            int ch = (int)Math.Round(src.Width / target);
            crop = new Rectangle(0, (src.Height - ch) / 2, src.Width, ch);
        }
        using (var bmp = new Bitmap(w, h))
        {
            using (var g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.DrawImage(src, new Rectangle(0, 0, w, h), crop, GraphicsUnit.Pixel);
            }
            ImageCodecInfo jpg = null;
            foreach (var c in ImageCodecInfo.GetImageEncoders())
                if (c.MimeType == "image/jpeg") { jpg = c; break; }
            if (jpg != null)
            {
                using (var pars = new EncoderParameters(1))
                {
                    pars.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 88L);
                    bmp.Save(dest, jpg, pars);
                }
            }
            else bmp.Save(dest, ImageFormat.Jpeg);
        }
    }

    static void WriteIco(string pngPath, string icoPath)
    {
        int[] sizes = new int[] { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
        var frames = new List<byte[]>();
        using (var src = Image.FromFile(pngPath))
        {
            foreach (int size in sizes)
            {
                using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.Clear(Color.Transparent);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.SmoothingMode = SmoothingMode.HighQuality;
                        double scale = Math.Min((double)size / src.Width, (double)size / src.Height);
                        int w = Math.Max(1, (int)Math.Round(src.Width * scale));
                        int h = Math.Max(1, (int)Math.Round(src.Height * scale));
                        g.DrawImage(src, new Rectangle((size - w) / 2, (size - h) / 2, w, h));
                    }
                    using (var ms = new MemoryStream())
                    {
                        bmp.Save(ms, ImageFormat.Png);
                        frames.Add(ms.ToArray());
                    }
                }
            }
        }
        using (var fs = new FileStream(icoPath, FileMode.Create, FileAccess.Write))
        using (var w = new BinaryWriter(fs))
        {
            w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)frames.Count);
            int offset = 6 + 16 * frames.Count;
            for (int i = 0; i < frames.Count; i++)
            {
                int size = sizes[i];
                w.Write((byte)(size >= 256 ? 0 : size));
                w.Write((byte)(size >= 256 ? 0 : size));
                w.Write((byte)0); w.Write((byte)0);
                w.Write((ushort)1); w.Write((ushort)32);
                w.Write(frames[i].Length);
                w.Write(offset);
                offset += frames[i].Length;
            }
            foreach (var f in frames) w.Write(f);
        }
    }
}
