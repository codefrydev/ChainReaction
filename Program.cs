using ChainReaction;
using ChainReaction.Model;
using ChainReaction.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<AdPolicy>();
builder.Services.AddScoped<AdService>();
builder.Services.AddScoped<ProgressService>();
builder.Services.AddScoped<GameSession>();

var host = builder.Build();

// Load saved settings and progress before the first page is drawn.
var progress = host.Services.GetRequiredService<ProgressService>();
await progress.LoadAsync();
host.Services.GetRequiredService<AdPolicy>().AdsOff = progress.Data.AdsOff;
await host.Services.GetRequiredService<AdService>().InitAsync(Config.Dhwani);

await host.RunAsync();
