<#
  Tester-Miniature.ps1 <fichier ou dossier> [sortie.png] [taille]

  Demande au cache de miniatures de Windows (le même que l'Explorateur) de RÉGÉNÉRER la miniature
  d'un fichier .stl / .3mf, puis l'enregistre en PNG à côté de ce script.
  Avec un dossier : régénère les miniatures de tous les .stl / .3mf qu'il contient (sans PNG),
  utile quand l'Explorateur affiche encore d'anciennes vignettes.
#>
param([Parameter(Mandatory = $true)][string]$Chemin, [string]$Sortie, [int]$Taille = 256)
$ErrorActionPreference = 'Stop'
$Chemin = (Resolve-Path -LiteralPath $Chemin).Path
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
public static class ShellThumb
{
    [ComImport, Guid("091162a4-bc96-411f-aae8-c5122cd03363"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISharedBitmap
    {
        [PreserveSig] int GetSharedBitmap(out IntPtr phbm);
        [PreserveSig] int GetSize(out long size);
        [PreserveSig] int GetFormat(out int alpha);
        [PreserveSig] int InitializeBitmap(IntPtr hbm, int alpha);
        [PreserveSig] int Detach(out IntPtr phbm);
    }
    [ComImport, Guid("F676C15D-596A-4ce2-8234-33996F445DB1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IThumbnailCache
    {
        [PreserveSig] int GetThumbnail(IntPtr pShellItem, uint cxy, int flags, out ISharedBitmap bmp, IntPtr outFlags, IntPtr id);
        [PreserveSig] int GetThumbnailByID(IntPtr id, uint cxy, out ISharedBitmap bmp, IntPtr outFlags);
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHCreateItemFromParsingName(string path, IntPtr pbc, [MarshalAs(UnmanagedType.LPStruct)] Guid riid, out IntPtr ppv);

    [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int bmType, bmWidth, bmHeight, bmWidthBytes; public short bmPlanes, bmBitsPixel; public IntPtr bmBits; }
    [StructLayout(LayoutKind.Sequential)] struct BITMAPINFOHEADER { public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant; }
    [StructLayout(LayoutKind.Sequential)] struct DIBSECTION { public BITMAP dsBm; public BITMAPINFOHEADER dsBmih; public uint b0, b1, b2; public IntPtr dshSection; public uint dsOffset; }
    [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int c, ref DIBSECTION d);
    [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr hdc, IntPtr hbm, uint start, uint lines, [Out] int[] bits, ref BITMAPINFOHEADER bi, uint usage);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);

    const int WTS_FORCEEXTRACTION = 0x4;
    static readonly Guid CLSID_LocalThumbnailCache = new Guid("50EF4544-AC9F-4A8E-B21B-8A26180DB13F");
    static readonly Guid IID_IShellItem = new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe");

    /// <summary>Régénère la miniature (force l'extraction) ; enregistre un PNG si png != null.</summary>
    public static string Refresh(string file, string png, int size)
    {
        IntPtr item;
        int hr = SHCreateItemFromParsingName(file, IntPtr.Zero, IID_IShellItem, out item);
        if (hr != 0) return "ECHEC : fichier introuvable pour le shell (0x" + hr.ToString("X8") + ")";
        var cache = (IThumbnailCache)Activator.CreateInstance(Type.GetTypeFromCLSID(CLSID_LocalThumbnailCache));
        IntPtr flags = Marshal.AllocCoTaskMem(4), id = Marshal.AllocCoTaskMem(16);
        try
        {
            ISharedBitmap sb;
            hr = cache.GetThumbnail(item, (uint)size, WTS_FORCEEXTRACTION, out sb, flags, id);
            if (hr != 0 || sb == null) return "ECHEC : aucune miniature (HRESULT 0x" + hr.ToString("X8") + ")";
            if (png == null) return "OK";
            IntPtr hbm; sb.GetSharedBitmap(out hbm);
            var ds = new DIBSECTION();
            GetObject(hbm, Marshal.SizeOf(typeof(DIBSECTION)), ref ds);
            int w = ds.dsBm.bmWidth, h = Math.Abs(ds.dsBm.bmHeight);
            // GDI convertit lui-même vers une image « haut en bas » 32 bits : l'orientation est donc exacte
            var bi = new BITMAPINFOHEADER();
            bi.biSize = Marshal.SizeOf(typeof(BITMAPINFOHEADER)); bi.biWidth = w; bi.biHeight = -h; bi.biPlanes = 1; bi.biBitCount = 32;
            var px = new int[w * h];
            IntPtr dc = GetDC(IntPtr.Zero);
            int lines = GetDIBits(dc, hbm, 0, (uint)h, px, ref bi, 0);
            ReleaseDC(IntPtr.Zero, dc);
            if (lines != h) return "ECHEC : lecture de l'image impossible";
            var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(px, 0, bd.Scan0, px.Length);
            bmp.UnlockBits(bd);
            bmp.Save(png, ImageFormat.Png);
            return "OK : " + bmp.Width + "x" + bmp.Height + " -> " + png;
        }
        finally { Marshal.FreeCoTaskMem(flags); Marshal.FreeCoTaskMem(id); Marshal.Release(item); }
    }
}
'@
if (Test-Path -LiteralPath $Chemin -PathType Container) {
    $n = 0
    Get-ChildItem -LiteralPath $Chemin -File | Where-Object { $_.Extension -in '.stl', '.3mf' } | ForEach-Object {
        $r = [ShellThumb]::Refresh($_.FullName, $null, $Taille)
        if ($r -ne 'OK') { Write-Host "$($_.Name) : $r" } else { $n++ }
    }
    Write-Host "$n miniature(s) régénérée(s) dans $Chemin"
} else {
    if (-not $Sortie) { $Sortie = Join-Path $PSScriptRoot ('miniature-' + [IO.Path]::GetFileNameWithoutExtension($Chemin) + '.png') }
    [ShellThumb]::Refresh($Chemin, $Sortie, $Taille)
}
