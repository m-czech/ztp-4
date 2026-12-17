using System.Text;
using Weather.Eccodes.Interop;

namespace Weather.Eccodes;

/// <summary>Pojedynczy komunikat GRIB (edycja 1 lub 2) z dostępem do kluczy ecCodes.</summary>
public sealed class GribMessage : IDisposable
{
    private readonly GribHandle _handle;

    private GribMessage(GribHandle handle) => _handle = handle;

    /// <summary>Tworzy komunikat z kopii bajtów jednego komunikatu GRIB.</summary>
    public static unsafe GribMessage FromBytes(ReadOnlySpan<byte> message)
    {
        GribHandle handle;
        fixed (byte* data = message)
        {
            handle = NativeMethods.codes_handle_new_from_message_copy(0, data, (nuint)message.Length);
        }

        if (handle.IsInvalid)
        {
            handle.Dispose();
            throw new GribException("ecCodes nie rozpoznał komunikatu GRIB.");
        }

        return new GribMessage(handle);
    }

    public bool IsDefined(string key) => NativeMethods.codes_is_defined(_handle, key) != 0;

    public long GetLong(string key)
    {
        GribException.ThrowIfError(NativeMethods.codes_get_long(_handle, key, out var value), key);
        return value.Value;
    }

    public double GetDouble(string key)
    {
        GribException.ThrowIfError(NativeMethods.codes_get_double(_handle, key, out var value), key);
        return value;
    }

    public unsafe string GetString(string key)
    {
        GribException.ThrowIfError(NativeMethods.codes_get_length(_handle, key, out var length), key);
        var buffer = new byte[(int)length + 1];
        fixed (byte* p = buffer)
        {
            nuint size = (nuint)buffer.Length;
            GribException.ThrowIfError(NativeMethods.codes_get_string(_handle, key, p, ref size), key);
        }

        var text = buffer.AsSpan();
        int end = text.IndexOf((byte)0);
        return Encoding.UTF8.GetString(end < 0 ? text : text[..end]);
    }

    public unsafe double[] GetDoubleArray(string key)
    {
        GribException.ThrowIfError(NativeMethods.codes_get_size(_handle, key, out var size), key);
        var values = new double[(int)size];
        fixed (double* p = values)
        {
            nuint length = size;
            GribException.ThrowIfError(NativeMethods.codes_get_double_array(_handle, key, p, ref length), key);
        }

        return values;
    }

    public void Dispose() => _handle.Dispose();
}
