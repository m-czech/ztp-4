using System.Reflection;
using System.Runtime.InteropServices;
using Weather.Eccodes.Interop;

namespace Weather.Eccodes;

/// <summary>Ładowanie natywnej biblioteki ecCodes i informacje o niej.</summary>
public static class EccodesLibrary
{
    private static string? _libraryPath;
    private static int _resolverInstalled;

    /// <summary>
    /// Wskazuje konkretny plik biblioteki (np. C:\eccodes\bin\eccodes.dll).
    /// Bez wywołania biblioteka jest szukana standardowo (PATH / LD_LIBRARY_PATH).
    /// </summary>
    public static void Configure(string? libraryPath)
    {
        _libraryPath = string.IsNullOrWhiteSpace(libraryPath) ? null : Path.GetFullPath(libraryPath);
        if (Interlocked.Exchange(ref _resolverInstalled, 1) == 0)
        {
            NativeLibrary.SetDllImportResolver(typeof(EccodesLibrary).Assembly, Resolve);
        }
    }

    /// <summary>Wersja API ecCodes, np. "2.50.0".</summary>
    public static string Version
    {
        get
        {
            long v = NativeMethods.codes_get_api_version().Value;
            return $"{v / 10000}.{v / 100 % 100}.{v % 100}";
        }
    }

    public static bool TryGetVersion(out string version, out string? error)
    {
        try
        {
            version = Version;
            error = null;
            return true;
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            version = string.Empty;
            error = e.Message;
            return false;
        }
    }

    internal static unsafe string ErrorMessage(int code) =>
        Marshal.PtrToStringUTF8((nint)NativeMethods.codes_get_error_message(code)) ?? $"kod {code}";

    private static nint Resolve(string name, Assembly assembly, DllImportSearchPath? searchPath) =>
        name == NativeMethods.Library && _libraryPath is not null ? NativeLibrary.Load(_libraryPath) : 0;
}
