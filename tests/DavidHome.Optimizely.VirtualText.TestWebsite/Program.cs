namespace DavidHome.Optimizely.VirtualText.TestWebsite;

public class Program
{
    public static async Task Main(string[] args)
    {
        using var host = CreateHostBuilder(args).Build();
        await host.StartAsync();
        if (host.Services.GetRequiredService<IHostEnvironment>().IsEnvironment(BrowserFixture.EnvironmentName))
        {
            await BrowserFixture.SeedAsync(host.Services);
        }
        await host.WaitForShutdownAsync();
    }

    public static IHostBuilder CreateHostBuilder(string[] args) =>
        Host.CreateDefaultBuilder(args)
            .ConfigureCmsDefaults()
            .ConfigureAppConfiguration((context, config) =>
            {
                if (!context.HostingEnvironment.IsEnvironment(BrowserFixture.EnvironmentName))
                {
                    config.AddUserSecrets<Program>();
                }
            })
            .ConfigureWebHostDefaults(webBuilder => webBuilder.UseStartup<Startup>());
}
