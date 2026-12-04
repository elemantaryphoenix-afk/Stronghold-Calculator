using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using StrongholdTracker.Web;
using StrongholdTracker.Web.Components;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<MainPage>("#app");
builder.Services.AddScoped<BrowserServices>();

await builder.Build().RunAsync();
