using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Kilnmark.Api.Repositories;
using Kilnmark.Api.Services;

namespace Kilnmark.Api.Tests;

public sealed class KilnmarkApiFactory : WebApplicationFactory<Program>
{
    public InMemoryKilnStore Store { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            Remove<InMemoryKilnStore>(services);
            Remove<IKilnStore>(services);
            Remove<KilnService>(services);

            services.AddSingleton(Store);
            services.AddSingleton<IKilnStore>(Store);
            services.AddSingleton<KilnService>();
        });
    }

    private static void Remove<T>(IServiceCollection services)
    {
        var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(T));
        if (descriptor is not null)
        {
            services.Remove(descriptor);
        }
    }
}
