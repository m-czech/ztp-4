using Microsoft.Extensions.Options;
using Weather.Data;
using Weather.Data.Caching;
using Weather.Data.Download;
using Weather.Data.Grib;
using Weather.Data.Services;
using Weather.Data.Sources;
using Weather.Domain;

namespace Weather.Tests;

public class SourceTests
{
    private static readonly DateTime Run = new(2026, 12, 17, 6, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Gfs_request_uses_gribfilter()
    {
        var source = new NomadsSource(DatasetDefinitions.Gfs, "https://nomads.test");
        var request = await source.CreateRequestAsync(new FieldKey("gfs", Run, 9, VariableIds.Temperature2m, 0), default);

        Assert.Equal(
            "https://nomads.test/cgi-bin/filter_gfs_0p25.pl?dir=%2Fgfs.20261217%2F06%2Fatmos" +
            "&file=gfs.t06z.pgrb2.0p25.f009&var_TMP=on&lev_2_m_above_ground=on",
            request.Url.ToString());
        Assert.Equal(UnitConversion.KelvinToCelsius, request.Conversion);
    }

    [Fact]
    public async Task Gefs_request_names_member_files()
    {
        var source = new NomadsSource(DatasetDefinitions.Gefs, "https://nomads.test");
        var control = await source.CreateRequestAsync(new FieldKey("gefs", Run, 12, VariableIds.WindU10m, 0), default);
        var member = await source.CreateRequestAsync(new FieldKey("gefs", Run, 12, VariableIds.WindU10m, 7), default);

        Assert.Contains("file=gec00.t06z.pgrb2a.0p50.f012", control.Url.ToString());
        Assert.Contains("file=gep07.t06z.pgrb2a.0p50.f012", member.Url.ToString());
        Assert.Equal("https://nomads.test/pub/data/nccf/com/gens/prod/gefs.20261217/06/atmos/pgrb2ap5/" +
                     "gep30.t06z.pgrb2a.0p50.f384.idx", source.GetRunCompletionMarker(Run).ToString());
    }

    [Fact]
    public async Task Gfs_precipitation_selects_accumulation_from_start()
    {
        var source = new NomadsSource(DatasetDefinitions.Gfs, "https://nomads.test");
        var request = await source.CreateRequestAsync(new FieldKey("gfs", Run, 9, VariableIds.TotalPrecipitation, 0), default);

        Assert.False(request.Selector!(new GribMessageInfo("tp", 0, 6, 9, 0)));
        Assert.True(request.Selector!(new GribMessageInfo("tp", 0, 0, 9, 0)));
    }

    [Fact]
    public async Task Ecmwf_ensemble_request_uses_index_byte_range()
    {
        var run = new DateTime(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc);
        var downloader = new FakeDownloader
        {
            Text =
            """
            {"type": "pf", "stream": "enfo", "step": "6", "levtype": "sfc", "number": "12", "param": "2t", "_offset": 100, "_length": 50}
            {"type": "pf", "stream": "enfo", "step": "6", "levtype": "pl", "levelist": "850", "number": "12", "param": "t", "_offset": 300, "_length": 70}
            {"type": "pf", "stream": "enfo", "step": "6", "levtype": "pl", "levelist": "500", "number": "12", "param": "t", "_offset": 200, "_length": 60}
            """,
        };
        var source = new EcmwfOpenDataSource(DatasetDefinitions.IfsEns, "https://ecmwf.test", downloader, Cache());

        var request = await source.CreateRequestAsync(new FieldKey("ens", run, 6, VariableIds.Temperature850, 12), default);

        Assert.Equal("https://ecmwf.test/20261217/00z/ifs/0p25/enfo/20261217000000-6h-enfo-ef.index",
            downloader.Requested.Single().ToString());
        Assert.Equal("https://ecmwf.test/20261217/00z/ifs/0p25/enfo/20261217000000-6h-enfo-ef.grib2",
            request.Url.ToString());
        Assert.Equal(new ByteRange(300, 70), request.Range);
        await Assert.ThrowsAsync<ForecastDataNotFoundException>(() =>
            source.CreateRequestAsync(new FieldKey("ens", run, 6, VariableIds.Temperature850, 13), default));
    }

    [Fact]
    public void Dataset_rejects_invalid_cycle_step_and_member()
    {
        var gfs = DatasetDefinitions.Gfs.Info;
        Assert.Throws<ArgumentException>(() => gfs.EnsureContains(Run.AddHours(1), 0, 0));
        Assert.Throws<ArgumentException>(() => gfs.EnsureContains(Run, 121, 0));
        Assert.Throws<ArgumentException>(() => DatasetDefinitions.IfsEns.Info.EnsureContains(Run.AddHours(-6), 0, 0));
        gfs.EnsureContains(Run, 123, 0);
    }

    [Fact]
    public async Task Provider_derives_wind_and_builds_ensemble_products()
    {
        var grid = new LatLonGrid(2, 1, 0, 0, 0, 1);
        var decoder = new FakeDecoder(grid);
        var provider = new ForecastFieldProvider(
            new SourceRegistry([new FakeSource()]), VariableCatalog.Default, new FakeDownloader(), decoder, Cache());
        var query = new FieldQuery("fake", Run, 0, VariableIds.WindSpeed10m);

        var wind = await provider.GetFieldAsync(query.ForMember(1));
        var mean = await new StatisticProduct(new EnsembleMean()).ResolveAsync(provider, query, default);

        // u = 3·członek, v = 4·członek  ⇒  |V| = 5·członek
        Assert.Equal(5f, wind[0, 0]);
        Assert.Equal(7.5f, mean[0, 0]); // średnia z 5 i 10
        Assert.Equal(4, decoder.Calls); // u i v dla dwóch członków, bez powtórzeń dzięki cache
    }

    private static CoalescingCache Cache() => new(Options.Create(new WeatherOptions()));

    private sealed class FakeDownloader : IGribDownloader
    {
        public string Text { get; init; } = "";

        public List<Uri> Requested { get; } = [];

        public Task<byte[]> DownloadAsync(Uri url, ByteRange? range, CancellationToken cancellationToken)
        {
            Requested.Add(url);
            return Task.FromResult(System.Text.Encoding.UTF8.GetBytes(Text.Length > 0 ? Text : url.ToString()));
        }

        public Task<bool> ExistsAsync(Uri url, CancellationToken cancellationToken) => Task.FromResult(true);
    }

    /// <summary>"Plik" to adres URL; dekoder zwraca u = 3·m albo v = 4·m dla członka m.</summary>
    private sealed class FakeDecoder(LatLonGrid grid) : IGribDecoder
    {
        public int Calls { get; private set; }

        public IReadOnlyList<DecodedField> Decode(byte[] data)
        {
            Calls++;
            var url = new Uri(System.Text.Encoding.UTF8.GetString(data).Trim());
            var query = System.Web.HttpUtility.ParseQueryString(url.Query);
            double factor = query["var"] == VariableIds.WindU10m ? 3 : 4;
            double value = factor * int.Parse(query["member"]!);
            return [new DecodedField(new GribMessageInfo(query["var"]!, 10, 0, 0, 0), grid, [value, value])];
        }
    }

    private sealed class FakeSource : IForecastSource
    {
        public DatasetInfo Info { get; } = new("fake", "Fake", "Fake", "Test", 1, [0, 6, 12, 18],
            new StepSchedule((0, 6, 6)), [1, 2], new HashSet<string> { VariableIds.WindU10m, VariableIds.WindV10m });

        public Uri GetRunCompletionMarker(DateTime run) => new("https://fake.test/marker");

        public Task<GribRequest> CreateRequestAsync(FieldKey key, CancellationToken cancellationToken) =>
            Task.FromResult(new GribRequest(
                new Uri($"https://fake.test/?var={key.VariableId}&member={key.Member}"), null, UnitConversion.Identity));
    }
}
