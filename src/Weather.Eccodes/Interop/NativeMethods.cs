using System.Runtime.InteropServices;

namespace Weather.Eccodes.Interop;

/// <summary>
/// Deklaracje P/Invoke dla API C biblioteki ecCodes (eccodes.h).
/// Nazwa "eccodes" jest rozwiązywana do libeccodes.so (Linux) lub eccodes.dll (Windows).
/// Typ C <c>long</c> ma 32 bity na Windows i 64 bity na Linuksie, stąd <see cref="CLong"/>.
/// </summary>
internal static unsafe partial class NativeMethods
{
    internal const string Library = "eccodes";

    [LibraryImport(Library)]
    internal static partial CLong codes_get_api_version();

    [LibraryImport(Library)]
    internal static partial byte* codes_get_error_message(int code);

    [LibraryImport(Library)]
    internal static partial GribHandle codes_handle_new_from_message_copy(nint context, byte* data, nuint length);

    [LibraryImport(Library)]
    internal static partial int codes_handle_delete(nint handle);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int codes_is_defined(GribHandle handle, string key);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int codes_get_long(GribHandle handle, string key, out CLong value);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int codes_get_double(GribHandle handle, string key, out double value);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int codes_get_length(GribHandle handle, string key, out nuint length);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int codes_get_string(GribHandle handle, string key, byte* buffer, ref nuint length);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int codes_get_size(GribHandle handle, string key, out nuint size);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int codes_get_double_array(GribHandle handle, string key, double* values, ref nuint length);
}
