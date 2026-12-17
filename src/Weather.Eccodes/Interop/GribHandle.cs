using Microsoft.Win32.SafeHandles;

namespace Weather.Eccodes.Interop;

/// <summary>Uchwyt <c>codes_handle*</c> zwalniany przez <c>codes_handle_delete</c>.</summary>
internal sealed class GribHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    public GribHandle() : base(ownsHandle: true)
    {
    }

    protected override bool ReleaseHandle() => NativeMethods.codes_handle_delete(handle) == 0;
}
