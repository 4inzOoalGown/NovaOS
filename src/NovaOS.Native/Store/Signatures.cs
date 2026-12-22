using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace NovaOS.Native.Store;

public enum SignatureState { Valid, Missing, Invalid, Unknown }

public readonly record struct Signature(SignatureState State, string? Signer = null);

// Eingebettete Signatur eines Programms, ohne Internetabfrage
public static class Signatures
{
    private const uint NoInterface = 2, FileChoice = 1, Verify = 1, Close = 2, CacheOnly = 0x1000;

    [StructLayout(LayoutKind.Sequential)]
    private struct FileInfo
    {
        public uint Size;
        public nint Path, File, Subject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrustData
    {
        public uint Size;
        public nint Policy, Client;
        public uint Interface, Revocation, Choice;
        public nint File;
        public uint Action;
        public nint State, Url;
        public uint Flags, Context;
        public nint Settings;
    }

    public static unsafe Signature Check(string path)
    {
        if (!System.IO.File.Exists(path))
            return new Signature(SignatureState.Unknown);
        var name = Marshal.StringToHGlobalUni(path);
        try
        {
            var file = new FileInfo { Size = (uint)sizeof(FileInfo), Path = name };
            var data = new TrustData { Size = (uint)sizeof(TrustData), Interface = NoInterface, Choice = FileChoice, File = (nint)(&file), Action = Verify, Flags = CacheOnly };
            var policy = new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
            var result = WinVerifyTrust(-1, policy, ref data);
            var signer = result == 0 ? Signer(data.State) : null;
            data.Action = Close;
            WinVerifyTrust(-1, policy, ref data);
            return (uint)result switch
            {
                0 => new Signature(SignatureState.Valid, signer),
                0x800B0100 or 0x800B0001 or 0x800B0003 => new Signature(SignatureState.Missing),
                0x80092026 or 0x80070005 or 0x80070020 => new Signature(SignatureState.Unknown),
                _ => new Signature(SignatureState.Invalid),
            };
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException)
        {
            return new Signature(SignatureState.Unknown);
        }
        finally
        {
            Marshal.FreeHGlobal(name);
        }
    }

    private static string? Signer(nint state)
    {
        if (WTHelperProvDataFromStateData(state) is var provider and not 0 && WTHelperGetProvSignerFromChain(provider, 0, false, 0) is var signer and not 0
            && WTHelperGetProvCertFromChain(signer, 0) is var entry and not 0 && Marshal.ReadIntPtr(entry, nint.Size) is var context and not 0)
            try
            {
                using var certificate = new X509Certificate2(context);
                return certificate.GetNameInfo(X509NameType.SimpleName, false);
            }
            catch (CryptographicException)
            {
            }
        return null;
    }

    [DllImport("wintrust.dll")] private static extern int WinVerifyTrust(nint window, in Guid action, ref TrustData data);
    [DllImport("wintrust.dll")] private static extern nint WTHelperProvDataFromStateData(nint state);
    [DllImport("wintrust.dll")] private static extern nint WTHelperGetProvSignerFromChain(nint provider, uint index, bool counter, uint counterIndex);
    [DllImport("wintrust.dll")] private static extern nint WTHelperGetProvCertFromChain(nint signer, uint index);
}
