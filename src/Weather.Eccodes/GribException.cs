namespace Weather.Eccodes;

/// <summary>Błąd zgłoszony przez bibliotekę ecCodes.</summary>
public sealed class GribException(string message, int? errorCode = null) : Exception(message)
{
    public int? ErrorCode { get; } = errorCode;

    internal static void ThrowIfError(int code, string key)
    {
        if (code != 0)
        {
            throw new GribException($"ecCodes, klucz '{key}': {EccodesLibrary.ErrorMessage(code)}", code);
        }
    }
}
