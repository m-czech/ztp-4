namespace Weather.Domain;

/// <summary>Pole bez wskazania członka wiązki: zbiór, start, krok, zmienna.</summary>
public sealed record FieldQuery(string DatasetId, DateTime Run, int Step, string VariableId)
{
    public DateTime ValidTime => Run.AddHours(Step);

    public FieldKey ForMember(int member) => new(DatasetId, Run, Step, VariableId, member);
}

/// <summary>Jednoznaczny identyfikator pojedynczego pola (konkretny członek wiązki).</summary>
public sealed record FieldKey(string DatasetId, DateTime Run, int Step, string VariableId, int Member)
{
    public FieldKey WithVariable(string variableId) => this with { VariableId = variableId };
}

/// <summary>Dostęp do pól prognostycznych – implementowany w warstwie danych.</summary>
public interface IFieldProvider
{
    Task<GridField> GetFieldAsync(FieldKey key, CancellationToken cancellationToken = default);

    Task<Ensemble> GetEnsembleAsync(FieldQuery query, CancellationToken cancellationToken = default);
}

/// <summary>Żądane dane prognostyczne nie istnieją (nieznany zbiór, zmienna albo brak pliku u dostawcy).</summary>
public sealed class ForecastDataNotFoundException(string message, Exception? inner = null) : Exception(message, inner);
