using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace AsaServerControl.Core;

/// <summary>Windows DPAPI, current-user scope. No external NuGet dependency.</summary>
public static class WindowsPasswordProtector
{
    private const uint CryptProtectUiForbidden = 0x1;

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int Length;
        public IntPtr Data;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(ref DataBlob input, string? description,
        IntPtr entropy, IntPtr reserved, IntPtr prompt, uint flags, out DataBlob output);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(ref DataBlob input, IntPtr description,
        IntPtr entropy, IntPtr reserved, IntPtr prompt, uint flags, out DataBlob output);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern IntPtr LocalFree(IntPtr data);

    public static string Protect(string password)
    {
        if (string.IsNullOrEmpty(password)) return "";
        byte[] clear = Encoding.UTF8.GetBytes(password);
        try
        {
            byte[] cipher = Transform(clear, protect: true);
            try { return Convert.ToBase64String(cipher); }
            finally { CryptographicOperations.ZeroMemory(cipher); }
        }
        finally { CryptographicOperations.ZeroMemory(clear); }
    }

    public static string Unprotect(string encoded)
    {
        if (string.IsNullOrEmpty(encoded)) return "";
        byte[] cipher = Convert.FromBase64String(encoded);
        try
        {
            byte[] clear = Transform(cipher, protect: false);
            try { return Encoding.UTF8.GetString(clear); }
            finally { CryptographicOperations.ZeroMemory(clear); }
        }
        finally { CryptographicOperations.ZeroMemory(cipher); }
    }

    private static byte[] Transform(byte[] bytes, bool protect)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Remembered passwords use Windows DPAPI.");
        if (bytes.Length is < 1 or > 65536)
            throw new ArgumentException("Invalid password data length.");

        GCHandle pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        DataBlob output = default;
        try
        {
            var input = new DataBlob { Length = bytes.Length, Data = pinned.AddrOfPinnedObject() };
            // Deliberately omit CRYPTPROTECT_LOCAL_MACHINE: encryption belongs
            // to the current user, not all users on the machine.
            bool ok = protect
                ? CryptProtectData(ref input, "ASARCON RCON password", IntPtr.Zero,
                    IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out output)
                : CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero,
                    IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out output);
            if (!ok) throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows could not protect or restore the RCON password.");
            if (output.Length is < 1 or > 1024 * 1024 || output.Data == IntPtr.Zero)
                throw new CryptographicException("Invalid Windows DPAPI output.");
            byte[] result = new byte[output.Length];
            Marshal.Copy(output.Data, result, 0, output.Length);
            return result;
        }
        finally
        {
            if (output.Data != IntPtr.Zero)
            {
                // Clear native output, including any decrypted password, before freeing.
                try
                {
                    if (output.Length is > 0 and <= 1024 * 1024)
                        Marshal.Copy(new byte[output.Length], 0, output.Data, output.Length);
                }
                finally { _ = LocalFree(output.Data); }
            }
            pinned.Free();
        }
    }
}
