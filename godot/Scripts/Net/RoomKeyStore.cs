using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Kunio.Client.Net;

/// <summary>Windows DPAPI, current user, no interactive prompts and no machine-wide fallback.</summary>
internal static class RoomKeyStore
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Blob
    {
        public int Length;
        public IntPtr Data;
    }

    private const int NoPrompt = 1;

    [DllImport("crypt32.dll", ExactSpelling = true)]
    private static extern bool CryptProtectData(ref Blob input, IntPtr description, IntPtr entropy,
        IntPtr reserved, IntPtr prompt, int flags, out Blob output);

    [DllImport("crypt32.dll", ExactSpelling = true)]
    private static extern bool CryptUnprotectData(ref Blob input, IntPtr description, IntPtr entropy,
        IntPtr reserved, IntPtr prompt, int flags, out Blob output);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern IntPtr LocalFree(IntPtr pointer);

    internal static string? Protect(string key) => Transform(key, true);
    internal static string? Unprotect(string encoded) => Transform(encoded, false);

    private static string? Transform(string text, bool protect)
    {
        if (!OperatingSystem.IsWindows() || text.Length > 16384) return null;
        byte[] source;
        try { source = protect ? Encoding.UTF8.GetBytes(text) : Convert.FromBase64String(text); }
        catch (FormatException) { return null; }

        var pin = GCHandle.Alloc(source, GCHandleType.Pinned);
        var input = new Blob { Length = source.Length, Data = pin.AddrOfPinnedObject() };
        Blob output = default;
        try
        {
            bool ok = protect
                ? CryptProtectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, NoPrompt, out output)
                : CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, NoPrompt, out output);
            if (!ok) return null;
            byte[] result = new byte[output.Length];
            try
            {
                Marshal.Copy(output.Data, result, 0, result.Length);
                return protect ? Convert.ToBase64String(result) : Encoding.UTF8.GetString(result);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(result);
                Marshal.Copy(result, 0, output.Data, result.Length);
            }
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { return null; }
        finally
        {
            if (output.Data != IntPtr.Zero) LocalFree(output.Data);
            CryptographicOperations.ZeroMemory(source);
            pin.Free();
        }
    }
}
