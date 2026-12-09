using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace ZipPla
{
    /// <summary>
    /// WIC の縮小器（IWICBitmapScaler、Fant）を直接呼ぶ（K40）。
    /// 既定の縮小（BitmapResizer）は WPF の TransformedBitmap を使っていたが、BitmapSource.Create が原寸の画素をまるごと写すので、
    /// 大きな画像では数十 MB の確保とコピーが縮小そのものと同じくらいかかっていた。ここでは LockBits した画素をそのまま WIC に読ませる。
    /// TransformedBitmap も同じ縮小器を Fant で使うので、結果は画素単位で同じ（24bpp・32bpp・32bppArgb・8bpp のグレーで確認）
    /// </summary>
    internal static class WicScaler
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct WICRect { public int X, Y, Width, Height; }

        [ComImport, ComVisible(true), Guid("00000120-a8f2-4877-ba0a-fd2b6645fb94"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IWICBitmapSource
        {
            void GetSize(out uint width, out uint height);
            void GetPixelFormat(out Guid format);
            void GetResolution(out double dpiX, out double dpiY);
            void CopyPalette(IntPtr palette);
            void CopyPixels(IntPtr rect, uint stride, uint bufferSize, IntPtr buffer);
        }

        [ComImport, Guid("00000302-a8f2-4877-ba0a-fd2b6645fb94"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IWICBitmapScaler
        {
            void GetSize(out uint width, out uint height);
            void GetPixelFormat(out Guid format);
            void GetResolution(out double dpiX, out double dpiY);
            void CopyPalette(IntPtr palette);
            void CopyPixels(IntPtr rect, uint stride, uint bufferSize, IntPtr buffer);
            void Initialize(IWICBitmapSource source, uint width, uint height, int mode);
        }

        // vtable の並びだけが意味を持つ。使わないメソッドは引数を省いている
        [ComImport, Guid("ec5ec8a9-c395-4314-9c77-54d7a935ff70"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IWICImagingFactory
        {
            void CreateDecoderFromFilename();
            void CreateDecoderFromStream();
            void CreateDecoderFromFileHandle();
            void CreateComponentInfo();
            void CreateDecoder();
            void CreateEncoder();
            void CreatePalette();
            void CreateFormatConverter();
            IWICBitmapScaler CreateBitmapScaler();
        }

        private const int WICBitmapInterpolationModeFant = 3;

        private static readonly Guid CLSID_WICImagingFactory = new Guid("cacaf262-9370-4615-a13b-9f5539da4c0a");
        private static readonly Guid GUID_WICPixelFormat8bppGray = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc908");
        private static readonly Guid GUID_WICPixelFormat24bppBGR = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc90c");
        private static readonly Guid GUID_WICPixelFormat32bppBGR = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc90e");
        private static readonly Guid GUID_WICPixelFormat32bppBGRA = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc90f");

        // スレッドごとに持つ（UI スレッドは STA、ワーカーは MTA なので、ほかのスレッドで作ったものを使い回さない）
        [ThreadStatic]
        private static IWICImagingFactory factory;

        private static bool unavailable;

        /// <summary>
        /// 縮小・拡大した新しい画像を返す。扱わない形式（gray8 は恒等グレースケールの 8bppIndexed だけ）や、WIC が使えないときは null
        /// </summary>
        public static Bitmap TryResize(Bitmap bmp, int width, int height, bool keepGrayscale)
        {
            if (unavailable || width <= 0 || height <= 0) return null;
            var srcWidth = bmp.Width;
            var srcHeight = bmp.Height;
            if (width == srcWidth && height == srcHeight) return null; // 等倍は WPF が縮小器を通さないので、従来の経路に任せる
            var pixelFormat = bmp.PixelFormat;
            Guid wicFormat;
            int bytesPerPixel;
            switch (pixelFormat)
            {
                case PixelFormat.Format24bppRgb: wicFormat = GUID_WICPixelFormat24bppBGR; bytesPerPixel = 3; break;
                case PixelFormat.Format32bppRgb: wicFormat = GUID_WICPixelFormat32bppBGR; bytesPerPixel = 4; break;
                case PixelFormat.Format32bppArgb: wicFormat = GUID_WICPixelFormat32bppBGRA; bytesPerPixel = 4; break;
                case PixelFormat.Format8bppIndexed:
                    if (!keepGrayscale || !BitmapResizer.IsIdentityGrayscale(bmp)) return null;
                    wicFormat = GUID_WICPixelFormat8bppGray; bytesPerPixel = 1; break;
                default: return null;
            }

            IWICImagingFactory f;
            try
            {
                f = factory ?? (factory = (IWICImagingFactory)Activator.CreateInstance(Type.GetTypeFromCLSID(CLSID_WICImagingFactory, throwOnError: true)));
            }
            catch
            {
                unavailable = true;
                return null;
            }

            var srcData = bmp.LockBits(new Rectangle(0, 0, srcWidth, srcHeight), ImageLockMode.ReadOnly, pixelFormat);
            try
            {
                IWICBitmapScaler scaler = null;
                Bitmap result = null;
                try
                {
                    scaler = f.CreateBitmapScaler();
                    scaler.Initialize(new LockedBitsSource(srcData, wicFormat, bytesPerPixel), (uint)width, (uint)height, WICBitmapInterpolationModeFant);
                    result = new Bitmap(width, height, pixelFormat);
                    if (pixelFormat == PixelFormat.Format8bppIndexed)
                    {
                        var palette = result.Palette;
                        var entries = palette.Entries;
                        for (var i = 0; i < entries.Length; i++) entries[i] = Color.FromArgb(i, i, i);
                        result.Palette = palette;
                    }
                    var dstData = result.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, pixelFormat);
                    try
                    {
                        scaler.CopyPixels(IntPtr.Zero, (uint)dstData.Stride, checked((uint)((long)dstData.Stride * height)), dstData.Scan0);
                    }
                    finally
                    {
                        result.UnlockBits(dstData);
                    }
                    var r = result;
                    result = null;
                    return r;
                }
                catch (OutOfMemoryException)
                {
                    throw;
                }
                catch
                {
                    return null; // 従来の経路でやり直す
                }
                finally
                {
                    result?.Dispose();
                    // 縮小器が LockedBitsSource（ロック中の画素）を参照しているので、UnlockBits の前に放す
                    if (scaler != null) Marshal.ReleaseComObject(scaler);
                }
            }
            finally
            {
                bmp.UnlockBits(srcData);
            }
        }

        /// <summary>LockBits した画素を、コピーせずに WIC の画像として見せる。縮小器の CopyPixels の中から同じスレッドで呼ばれる</summary>
        [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
        private sealed class LockedBitsSource : IWICBitmapSource
        {
            private readonly IntPtr scan0;
            private readonly int stride, width, height, bytesPerPixel;
            private readonly Guid format;

            public LockedBitsSource(BitmapData data, Guid format, int bytesPerPixel)
            {
                scan0 = data.Scan0;
                stride = data.Stride;
                width = data.Width;
                height = data.Height;
                this.format = format;
                this.bytesPerPixel = bytesPerPixel;
            }

            public void GetSize(out uint w, out uint h) { w = (uint)width; h = (uint)height; }

            public void GetPixelFormat(out Guid f) { f = format; }

            public void GetResolution(out double dpiX, out double dpiY) { dpiX = 96; dpiY = 96; }

            public void CopyPalette(IntPtr palette) => throw new COMException(null, unchecked((int)0x88982F45)); // WINCODEC_ERR_PALETTEUNAVAILABLE

            public unsafe void CopyPixels(IntPtr prc, uint dstStride, uint bufferSize, IntPtr buffer)
            {
                var r = prc == IntPtr.Zero ? new WICRect { Width = width, Height = height } : *(WICRect*)prc;
                if (r.X < 0 || r.Y < 0 || r.Width < 0 || r.Height < 0 || r.X + r.Width > width || r.Y + r.Height > height || buffer == IntPtr.Zero)
                {
                    throw new ArgumentException(); // E_INVALIDARG
                }
                if (r.Width == 0 || r.Height == 0) return;
                long rowBytes = (long)r.Width * bytesPerPixel;
                if (dstStride < rowBytes || (long)dstStride * (r.Height - 1) + rowBytes > bufferSize) throw new ArgumentException();
                var src = (byte*)scan0 + (long)r.Y * stride + (long)r.X * bytesPerPixel;
                var dst = (byte*)buffer;
                for (var y = 0; y < r.Height; y++)
                {
                    Buffer.MemoryCopy(src, dst, rowBytes, rowBytes);
                    src += stride;
                    dst += dstStride;
                }
            }
        }
    }
}
