using Microsoft.Extensions.DependencyInjection;
using ProjectV.Modules.Weather;
using ProjectV.ModuleSdk;

await ModuleApp.RunAsync(args, services => services
    .AddSingleton(TimeProvider.System)
    .AddSingleton(new HttpClient { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 1024 * 1024 })
    .AddSingleton<OpenMeteo>());
