using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;

namespace ProjectV.Modules.Discord;

/// <summary>Encrypts with the key that Windows keeps for the account of the user, so a copy of the file is useless elsewhere.</summary>
[SupportedOSPlatform("windows")]
internal static class WindowsLock
{
    private const int NoWindow = 1; // CRYPTPROTECT_UI_FORBIDDEN

    public static byte[] Close(byte[] open) => Run(open, static (ref Blob from, out Blob to) => CryptProtectData(ref from, null, 0, 0, 0, NoWindow, out to));

    public static byte[] Open(byte[] closed) => Run(closed, static (ref Blob from, out Blob to) => CryptUnprotectData(ref from, 0, 0, 0, 0, NoWindow, out to));

    private delegate bool Work(ref Blob from, out Blob to);

    private static byte[] Run(byte[] bytes, Work work)
    {
        var pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        try
        {
            var from = new Blob { Size = bytes.Length, Data = pinned.AddrOfPinnedObject() };
            if (!work(ref from, out var to))
                throw new CryptographicException(Marshal.GetLastPInvokeError());
            try
            {
                var result = new byte[to.Size];
                Marshal.Copy(to.Data, result, 0, to.Size);
                return result;
            }
            finally
            {
                LocalFree(to.Data);
            }
        }
        finally
        {
            pinned.Free();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Blob
    {
        public int Size;
        public nint Data;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(ref Blob from, string? description, nint entropy, nint reserved, nint prompt, int flags, out Blob to);

    [DllImport("crypt32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(ref Blob from, nint description, nint entropy, nint reserved, nint prompt, int flags, out Blob to);

    [DllImport("kernel32.dll")]
    private static extern nint LocalFree(nint memory);
}
