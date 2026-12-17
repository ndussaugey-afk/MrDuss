// Gestionnaire de miniatures Windows (IThumbnailProvider) pour .stl et .3mf.
// Utilisé par l'Explorateur et par Directory Opus (qui passe par les miniatures du shell Windows).
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using Mesh3D;

[assembly: System.Reflection.AssemblyTitle("Miniatures 3D (STL / 3MF)")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: ComVisible(false)]

namespace Thumbnails3D
{
    [ComImport, Guid("b824b49d-22ac-4161-ac8a-9916e8fa3f7f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IInitializeWithStream
    {
        void Initialize(IStream pstream, uint grfMode);
    }

    [ComImport, Guid("e357fccd-a995-4576-b01f-234630154e96"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IThumbnailProvider
    {
        void GetThumbnail(uint cx, out IntPtr phbmp, out uint pdwAlpha);
    }

    [ComVisible(true)]
    [Guid("5C3B9E2A-7D41-4F7B-9A3E-3D6F1B2C8A91")]
    [ClassInterface(ClassInterfaceType.None)]
    [ProgId("Thumbnails3D.ThumbnailProvider")]
    public sealed class ThumbnailProvider : IInitializeWithStream, IThumbnailProvider
    {
        const long MaxBytes = 600L * 1024 * 1024;   // au-delà, on n'essaie pas (fichiers énormes)
        byte[] _data;

        public void Initialize(IStream pstream, uint grfMode)
        {
            try
            {
                var ms = new MemoryStream();
                var buf = new byte[1 << 16];
                IntPtr pRead = Marshal.AllocCoTaskMem(4);
                try
                {
                    while (true)
                    {
                        pstream.Read(buf, buf.Length, pRead);
                        int read = Marshal.ReadInt32(pRead);
                        if (read <= 0) break;
                        ms.Write(buf, 0, read);
                        if (ms.Length > MaxBytes) { ms = null; break; }
                    }
                }
                finally { Marshal.FreeCoTaskMem(pRead); }
                _data = ms != null ? ms.ToArray() : null;
            }
            finally
            {
                Marshal.ReleaseComObject(pstream);
            }
        }

        public void GetThumbnail(uint cx, out IntPtr phbmp, out uint pdwAlpha)
        {
            phbmp = IntPtr.Zero;
            pdwAlpha = 2; // WTSAT_ARGB
            if (_data == null || _data.Length == 0) throw new COMException("Aucune donnée", unchecked((int)0x80004005));
            int size = (int)Math.Max(16, Math.Min(cx, 1024u));
            bool isZip = _data.Length > 4 && _data[0] == 0x50 && _data[1] == 0x4B;
            int[] pix = SoftRenderer.Thumbnail(_data, isZip ? ".3mf" : ".stl", size, true);
            _data = null;
            phbmp = CreateArgbBitmap(pix, size, size);
            if (phbmp == IntPtr.Zero) throw new COMException("Création de l'image impossible", unchecked((int)0x80004005));
        }

        // ------------------------------------------------------------ HBITMAP 32 bits (DIB section haut-bas)
        [StructLayout(LayoutKind.Sequential)]
        struct BITMAPINFOHEADER
        {
            public int biSize, biWidth, biHeight;
            public short biPlanes, biBitCount;
            public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
        }

        [DllImport("gdi32.dll", SetLastError = true)]
        static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER pbmi, uint usage, out IntPtr ppvBits, IntPtr hSection, uint offset);

        static IntPtr CreateArgbBitmap(int[] pix, int w, int h)
        {
            var bi = new BITMAPINFOHEADER();
            bi.biSize = Marshal.SizeOf(typeof(BITMAPINFOHEADER));
            bi.biWidth = w; bi.biHeight = -h; bi.biPlanes = 1; bi.biBitCount = 32; bi.biCompression = 0;
            IntPtr bits;
            IntPtr hbmp = CreateDIBSection(IntPtr.Zero, ref bi, 0, out bits, IntPtr.Zero, 0);
            if (hbmp == IntPtr.Zero || bits == IntPtr.Zero) return IntPtr.Zero;
            Marshal.Copy(pix, 0, bits, w * h);
            return hbmp;
        }
    }
}
