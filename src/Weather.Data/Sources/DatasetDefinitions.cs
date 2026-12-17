using Weather.Domain;
using static Weather.Domain.VariableIds;

namespace Weather.Data.Sources;

/// <summary>Definicje obsługiwanych zbiorów: GFS, GEFS (NCEP) oraz IFS HRES i IFS ENS (ECMWF).</summary>
public static class DatasetDefinitions
{
    private static readonly Dictionary<string, NomadsParameter> NcepCommon = new()
    {
        [Temperature2m] = new("TMP", "2_m_above_ground", UnitConversion.KelvinToCelsius),
        [WindU10m] = new("UGRD", "10_m_above_ground", UnitConversion.Identity),
        [WindV10m] = new("VGRD", "10_m_above_ground", UnitConversion.Identity),
        [MeanSeaLevelPressure] = new("PRMSL", "mean_sea_level", UnitConversion.PascalToHectopascal),
        [Geopotential500] = new("HGT", "500_mb", UnitConversion.MetreToDecametre),
        [Temperature850] = new("TMP", "850_mb", UnitConversion.KelvinToCelsius),
    };

    private static readonly Dictionary<string, EcmwfParameter> EcmwfParameters = new()
    {
        [Temperature2m] = new("2t", "sfc", null, UnitConversion.KelvinToCelsius),
        [WindU10m] = new("10u", "sfc", null, UnitConversion.Identity),
        [WindV10m] = new("10v", "sfc", null, UnitConversion.Identity),
        [MeanSeaLevelPressure] = new("msl", "sfc", null, UnitConversion.PascalToHectopascal),
        [Geopotential500] = new("gh", "pl", "500", UnitConversion.MetreToDecametre),
        [Temperature850] = new("t", "pl", "850", UnitConversion.KelvinToCelsius),
        [TotalPrecipitation] = new("tp", "sfc", null, UnitConversion.MetreToMillimetre),
    };

    private static readonly StepSchedule EcmwfSteps = new((0, 144, 3), (150, 360, 6));

    public static NomadsDataset Gfs { get; } = CreateGfs();

    public static NomadsDataset Gefs { get; } = new(
        Info("gefs", "GEFS 0.5° (wiązka)", "NCEP GEFS", "NOAA NCEP", 0.5, [0, 6, 12, 18],
            new StepSchedule((0, 240, 3), (246, 384, 6)), Enumerable.Range(0, 31).ToArray(), NcepCommon.Keys),
        "filter_gefs_atmos_0p50a.pl",
        "/gefs.{date}/{cycle}/atmos/pgrb2ap5",
        "{member}.t{cycle}z.pgrb2a.0p50.f{step3}",
        "/pub/data/nccf/com/gens/prod/gefs.{date}/{cycle}/atmos/pgrb2ap5/{member}.t{cycle}z.pgrb2a.0p50.f{step3}.idx",
        member => member == 0 ? "gec00" : $"gep{member:00}",
        NcepCommon);

    public static EcmwfDataset IfsHres { get; } = new(
        Info("ifs", "ECMWF IFS HRES 0.25°", "ECMWF IFS", "ECMWF", 0.25, [0, 12], EcmwfSteps, [0],
            EcmwfParameters.Keys),
        "oper", "fc", EcmwfParameters);

    /// <summary>Dane otwarte ENS zawierają 50 członków zaburzonych (pf 1–50).</summary>
    public static EcmwfDataset IfsEns { get; } = new(
        Info("ens", "ECMWF IFS ENS 0.25° (wiązka)", "ECMWF IFS", "ECMWF", 0.25, [0, 12], EcmwfSteps,
            Enumerable.Range(1, 50).ToArray(), EcmwfParameters.Keys),
        "enfo", "ef", EcmwfParameters);

    private static NomadsDataset CreateGfs()
    {
        // APCP w GFS występuje dwukrotnie (od startu i za ostatnie 3/6 h) – wybieramy sumę od startu.
        var parameters = new Dictionary<string, NomadsParameter>(NcepCommon)
        {
            [TotalPrecipitation] = new("APCP", "surface", UnitConversion.Identity, m => m.StartStep == 0),
        };
        return new NomadsDataset(
            Info("gfs", "GFS 0.25°", "NCEP GFS", "NOAA NCEP", 0.25, [0, 6, 12, 18],
                new StepSchedule((0, 120, 1), (123, 384, 3)), [0], parameters.Keys),
            "filter_gfs_0p25.pl",
            "/gfs.{date}/{cycle}/atmos",
            "gfs.t{cycle}z.pgrb2.0p25.f{step3}",
            "/pub/data/nccf/com/gfs/prod/gfs.{date}/{cycle}/atmos/gfs.t{cycle}z.pgrb2.0p25.f{step3}.idx",
            _ => string.Empty,
            parameters);
    }

    private static DatasetInfo Info(string id, string name, string model, string provider, double resolution,
        int[] cycles, StepSchedule steps, int[] members, IEnumerable<string> variables) =>
        new(id, name, model, provider, resolution, cycles, steps, members, variables.ToHashSet());
}
