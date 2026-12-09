using Microsoft.Win32.SafeHandles;
using System;
using System.IO;
using System.Runtime.InteropServices;

namespace ZipPla
{
    /// <summary>
    /// 小さなファイルを「あれば開く」補助。File.Exists のあとに FileStream で開き直すと、ファイルシステムへの問い合わせが 2 回になる
    /// （NAS では往復 2 回）。CreateFile を 1 回だけ呼び、なければ例外を出さずに null を返す
    /// </summary>
    internal static class FastFile
    {
        private const uint GENERIC_READ = 0x80000000;
        private const uint FILE_SHARE_READ = 0x00000001;
        private const uint OPEN_EXISTING = 3;
        private const uint FILE_FLAG_SEQUENTIAL_SCAN = 0x08000000;

        // CreateFile にそのまま渡せる長さ。これ以上は .NET の FileStream（\\?\ を付けて開く）に任せる
        private const int MaxPlainPathLength = 259;

        [System.Security.SuppressUnmanagedCodeSecurity]
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFileW(string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSecurityAttributes,
            uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

        /// <summary>
        /// 読み取り用に開く（共有は FileStream の既定と同じ読み取りのみ）。ない・開けないときは null。
        /// 全体を一度に読む用途なので FileStream の内部バッファは持たない
        /// </summary>
        public static FileStream TryOpenRead(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (path.Length > MaxPlainPathLength)
            {
                try
                {
                    return File.Exists(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.SequentialScan) : null;
                }
                catch
                {
                    return null;
                }
            }
            var handle = CreateFileW(path, GENERIC_READ, FILE_SHARE_READ, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_SEQUENTIAL_SCAN, IntPtr.Zero);
            if (handle.IsInvalid)
            {
                handle.Dispose();
                return null;
            }
            try
            {
                return new FileStream(handle, FileAccess.Read, 1);
            }
            catch
            {
                handle.Dispose();
                return null;
            }
        }

        /// <summary>stream の残りを読み切って返す（Length から一度に確保する）</summary>
        public static byte[] ReadAll(Stream s)
        {
            var length = (int)(s.Length - s.Position);
            var all = new byte[length];
            var offset = 0;
            while (offset < length)
            {
                var n = s.Read(all, offset, length - offset);
                if (n <= 0) break;
                offset += n;
            }
            if (offset != length) Array.Resize(ref all, offset);
            return all;
        }
    }
}
