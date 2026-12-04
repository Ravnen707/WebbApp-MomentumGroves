using MomentumGroves.Data;

namespace MomentumGroves.Configuration;

internal static class ApplicationStartupExtension
{
    /// <summary>
    /// Initializes the configured PostgreSQL schema before the web host starts.
    /// </summary>
    /// <param name="app">The application whose database is initialized.</param>
    internal static void InitializeApplicationDatabase(this WebApplication app)
    {
        app.Services.GetRequiredService<PersonalDatabase>().InitializePostgres();
    }

    /// <summary>
    /// Registers the browser launch for interactive web startup.
    /// </summary>
    /// <param name="app">The application whose startup event opens the browser.</param>
    internal static void OpenBrowserOnStartup(this WebApplication app)
    {
        if (!app.Environment.IsEnvironment("Testing"))
        {
            app.Lifetime.ApplicationStarted.Register(() =>
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "http://localhost:5000",
                    UseShellExecute = true
                });
            });
        }
    }
}
