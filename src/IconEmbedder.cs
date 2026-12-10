using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace Kira
{
    static class IconEmbedder
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr BeginUpdateResourceW(string file, bool deleteExisting);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool UpdateResourceW(IntPtr hUpdate, IntPtr type, IntPtr name, ushort lang, byte[] data, uint cb);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool EndUpdateResourceW(IntPtr hUpdate, bool discard);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr LoadLibraryExW(string file, IntPtr hFile, uint flags);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool FreeLibrary(IntPtr hModule);

        delegate bool EnumResNameProc(IntPtr hModule, IntPtr type, IntPtr name, IntPtr lParam);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool EnumResourceNamesW(IntPtr hModule, IntPtr type, EnumResNameProc proc, IntPtr lParam);

        delegate bool EnumResLangProc(IntPtr hModule, IntPtr type, IntPtr name, ushort lang, IntPtr lParam);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool EnumResourceLanguagesW(IntPtr hModule, IntPtr type, IntPtr name, EnumResLangProc proc, IntPtr lParam);

        class ResRef
        {
            public IntPtr Type;
            public int Id;
            public string Name;
            public ushort Lang;
        }

        // Every icon group/icon under every language currently in the file.
        // Replacing icons without deleting the old ones leaves stale groups
        // that Explorer may prefer over the new one.
        static List<ResRef> EnumIconResources(string exePath)
        {
            var list = new List<ResRef>();
            IntPtr mod = LoadLibraryExW(exePath, IntPtr.Zero, LOAD_LIBRARY_AS_DATAFILE);
            if (mod == IntPtr.Zero) return list;
            try
            {
                EnumIconType(mod, RT_GROUP_ICON, list);
                EnumIconType(mod, RT_ICON, list);
            }
            finally { FreeLibrary(mod); }
            return list;
        }

        static void EnumIconType(IntPtr mod, IntPtr type, List<ResRef> list)
        {
            var names = new List<ResRef>();
            EnumResourceNamesW(mod, type, delegate(IntPtr h, IntPtr t, IntPtr n, IntPtr l)
            {
                var r = new ResRef { Type = type };
                long v = n.ToInt64();
                if ((v >> 16) == 0) r.Id = (int)v;
                else r.Name = Marshal.PtrToStringUni(n);
                names.Add(r);
                return true;
            }, IntPtr.Zero);
            foreach (var r in names)
            {
                var rr = r;
                IntPtr hName = rr.Name != null ? Marshal.StringToHGlobalUni(rr.Name) : IntPtr.Zero;
                try
                {
                    IntPtr pass = rr.Name != null ? hName : new IntPtr(rr.Id);
                    EnumResourceLanguagesW(mod, type, pass, delegate(IntPtr h, IntPtr t, IntPtr n, ushort lang, IntPtr l)
                    {
                        list.Add(new ResRef { Type = type, Id = rr.Id, Name = rr.Name, Lang = lang });
                        return true;
                    }, IntPtr.Zero);
                }
                finally { if (hName != IntPtr.Zero) Marshal.FreeHGlobal(hName); }
            }
        }

        const uint LOAD_LIBRARY_AS_DATAFILE = 0x2;
        static readonly IntPtr RT_ICON = (IntPtr)3;
        static readonly IntPtr RT_GROUP_ICON = (IntPtr)14;

        public static bool HasIcon(string exePath)
        {
            try
            {
                if (!File.Exists(exePath)) return false;
                IntPtr mod = LoadLibraryExW(exePath, IntPtr.Zero, LOAD_LIBRARY_AS_DATAFILE);
                if (mod == IntPtr.Zero) return false;
                try
                {
                    int count = 0;
                    EnumResourceNamesW(mod, RT_GROUP_ICON, delegate(IntPtr h, IntPtr t, IntPtr n, IntPtr l)
                    {
                        count++;
                        return true;
                    }, IntPtr.Zero);
                    return count > 0;
                }
                finally { FreeLibrary(mod); }
            }
            catch { return false; }
        }

        public static string ApplyIcon(string exePath, string icoPath)
        {
            if (!File.Exists(exePath)) throw new Exception("larp.exe not found: " + exePath);
            if (!File.Exists(icoPath)) throw new Exception("icon not found: " + icoPath);

            byte[] ico = File.ReadAllBytes(icoPath);
            if (ico.Length < 6 || BitConverter.ToUInt16(ico, 0) != 0 || BitConverter.ToUInt16(ico, 2) != 1)
                throw new Exception("not an .ico file");

            int count = BitConverter.ToUInt16(ico, 4);
            var images = new byte[count][];
            var metas = new byte[count][];
            for (int i = 0; i < count; i++)
            {
                int off = 6 + i * 16;
                if (off + 16 > ico.Length) throw new Exception("truncated ico");
                uint size = BitConverter.ToUInt32(ico, off + 8);
                uint dataOff = BitConverter.ToUInt32(ico, off + 12);
                if ((long)dataOff + size > ico.Length) throw new Exception("truncated ico entry");
                var data = new byte[size];
                Array.Copy(ico, (int)dataOff, data, 0, (int)size);
                images[i] = data;
                var meta = new byte[14];
                Array.Copy(ico, off, meta, 0, 8); // width,height,colors,reserved,planes,bitcount
                Array.Copy(BitConverter.GetBytes(size), 0, meta, 8, 4);
                metas[i] = meta;
            }

            // No backup copy: larp.exe is rebuilt constantly and the old
            // backups only pile up. Existing backups can be removed from the
            // maintenance page ("旧版 larp 构建 → 一键删除").
            var stale = EnumIconResources(exePath);

            IntPtr h = BeginUpdateResourceW(exePath, false);
            if (h == IntPtr.Zero) throw new Exception("BeginUpdateResource failed (err " + Marshal.GetLastWin32Error() + ")");
            bool ok = true;
            try
            {
                // Deleting a resource = UpdateResource with null data.
                foreach (var r in stale)
                {
                    IntPtr hName = r.Name != null ? Marshal.StringToHGlobalUni(r.Name) : IntPtr.Zero;
                    try
                    {
                        IntPtr namePtr = r.Name != null ? hName : new IntPtr(r.Id);
                        ok &= UpdateResourceW(h, r.Type, namePtr, r.Lang, null, 0);
                    }
                    finally { if (hName != IntPtr.Zero) Marshal.FreeHGlobal(hName); }
                }

                ushort lang = 1033;
                for (int i = 0; i < count; i++)
                    ok &= UpdateResourceW(h, RT_ICON, (IntPtr)(i + 1), lang, images[i], (uint)images[i].Length);

                var group = new MemoryStream();
                var bw = new BinaryWriter(group);
                bw.Write((ushort)0);
                bw.Write((ushort)1);
                bw.Write((ushort)count);
                for (int i = 0; i < count; i++)
                {
                    bw.Write(metas[i], 0, 12);
                    bw.Write((ushort)(i + 1));
                }
                bw.Flush();
                var groupBytes = group.ToArray();
                ok &= UpdateResourceW(h, RT_GROUP_ICON, (IntPtr)1, lang, groupBytes, (uint)groupBytes.Length);
                if (!ok) throw new Exception("UpdateResource failed (err " + Marshal.GetLastWin32Error() + ")");
            }
            finally
            {
                EndUpdateResourceW(h, !ok);
            }
            return "";
        }
    }
}
