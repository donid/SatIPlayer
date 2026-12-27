using System.Globalization;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Options;
using Radzen;
using SatIpRecordingScheduler.Components;
using SatIpRecordingScheduler.Options;
using SatIpRecordingScheduler.Services;

public partial class Program
{
	private static void Main(string[] args)
	{
		// Use the executable's folder as content root, so wwwroot and appsettings.json are found
		// no matter which working directory the app is started from (e.g. single-file publish, systemd).
		WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
		{
			Args = args,
			ContentRootPath = AppContext.BaseDirectory,
		});

		builder.Host.UseSystemd();

		builder.Services.Configure<SchedulerOptions>(builder.Configuration);
		builder.Services.AddSingleton(sp => new ChannelMappingService(sp.GetRequiredService<IOptions<SchedulerOptions>>().Value.SatIpChannelMapping));
		builder.Services.AddSingleton<RecordingParamsRepository>();
		builder.Services.AddSingleton<RecordingHelperRunner>();

		builder.Services.AddRadzenComponents();
		builder.Services.AddRazorComponents()
			.AddInteractiveServerComponents();

		WebApplication app = builder.Build();

		if (!app.Environment.IsDevelopment())
		{
			app.UseExceptionHandler("/Error", createScopeForErrors: true);
		}

		string cultureName = builder.Configuration[nameof(SchedulerOptions.Culture)] ?? "de-DE";
		CultureInfo culture = CultureInfo.GetCultureInfo(cultureName);
		app.UseRequestLocalization(new RequestLocalizationOptions
		{
			DefaultRequestCulture = new RequestCulture(culture),
			SupportedCultures = [culture],
			SupportedUICultures = [culture],
		});

		app.UseAntiforgery();
		app.MapStaticAssets();
		app.MapRazorComponents<App>()
			.AddInteractiveServerRenderMode();

		app.Run();
	}
}
