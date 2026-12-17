using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Weather.Data.Caching;
using Weather.Data.Download;
using Weather.Data.Grib;
using Weather.Data.Services;
using Weather.Data.Sources;
using Weather.Domain;

namespace Weather.Data;

public static class DependencyInjection
{
    public static IServiceCollection AddWeatherData(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<WeatherOptions>(configuration.GetSection(WeatherOptions.Section));
        services.AddHttpClient(CachingHttpDownloader.HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromMinutes(5);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("pogoda-ztp/1.0");
        });

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(VariableCatalog.Default);
        services.AddSingleton<CoalescingCache>();
        services.AddSingleton<IGribDownloader, CachingHttpDownloader>();
        services.AddSingleton<IGribDecoder, EccodesGribDecoder>();

        services.AddSingleton<IForecastSource>(sp => new NomadsSource(DatasetDefinitions.Gfs, Options(sp).NomadsBaseUrl));
        services.AddSingleton<IForecastSource>(sp => new NomadsSource(DatasetDefinitions.Gefs, Options(sp).NomadsBaseUrl));
        services.AddSingleton<IForecastSource>(sp => Ecmwf(sp, DatasetDefinitions.IfsHres));
        services.AddSingleton<IForecastSource>(sp => Ecmwf(sp, DatasetDefinitions.IfsEns));
        services.AddSingleton<SourceRegistry>();

        services.AddSingleton<IFieldProvider, ForecastFieldProvider>();
        services.AddSingleton<RunCatalog>();
        services.AddSingleton<ForecastService>();
        services.AddHostedService<CacheJanitor>();
        return services;
    }

    private static WeatherOptions Options(IServiceProvider sp) => sp.GetRequiredService<IOptions<WeatherOptions>>().Value;

    private static EcmwfOpenDataSource Ecmwf(IServiceProvider sp, EcmwfDataset dataset) =>
        new(dataset, Options(sp).EcmwfBaseUrl, sp.GetRequiredService<IGribDownloader>(),
            sp.GetRequiredService<CoalescingCache>());
}
