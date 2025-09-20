using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor.Services;
using BlazorStateMgmtExp.Client.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.Services.AddMudServices();

builder.Services.AddSingleton<ErrorReportingService>();
builder.Services.AddSingleton<AppStateService>();
builder.Services.AddSingleton<StateErrorIntegrationService>();

var app = builder.Build();

// Force initialization of StateErrorIntegrationService to wire up error handling
app.Services.GetRequiredService<StateErrorIntegrationService>();

await app.RunAsync();
