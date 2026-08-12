using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Microsoft.UI.Xaml;
using System;
using TranslationAssistant.Application.Abstractions;
using TranslationAssistant.Application.Services;
using TranslationAssistant.Core.Interfaces;
using TranslationAssistant.Infrastructure.CaptionCapture;
using TranslationAssistant.Infrastructure.Configuration;
using TranslationAssistant.Infrastructure.Diagnostics;
using TranslationAssistant.Infrastructure.Persistence;
using TranslationAssistant.Infrastructure.Providers;
using TranslationAssistant.Navigation;
using TranslationAssistant.Services;
using TranslationAssistant.ViewModels;
using System.Threading.Tasks;

namespace TranslationAssistant
{
    public partial class App : Microsoft.UI.Xaml.Application
    {
        public IHost Host { get; }
        private Window? _window;

        /// <summary>
        /// Public accessor for the main application window, used by pages that need window handle interop (e.g. FileSavePicker).
        /// </summary>
        public Window? MainAppWindow => _window;

        public App()
        {
            InitializeComponent();

            Host = Microsoft.Extensions.Hosting.Host.CreateDefaultBuilder()
                .ConfigureLogging(logging =>
                {
                    logging.ClearProviders();
                    logging.AddDebug(); // Temporary basic logging
                })
                .ConfigureServices((context, services) =>
                {
                    // Core / Infrastructure Services
                    services.AddSingleton<IDiagnosticsService, DiagnosticsService>();
                    services.AddSingleton<IConfigurationService, FileConfigurationService>();
                    
                    services.AddDbContext<AppDbContext>(options =>
                    {
                        var dbPath = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TranslationAssistant", "app.db");
                        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(dbPath)!);
                        options.UseSqlite($"Data Source={dbPath}");
                    });
                    
                    services.AddSingleton<ISessionService, SessionService>();
                    services.AddSingleton<IHistoryService, HistoryService>();

                    // Phase 4 Services
                    services.AddSingleton<ITextNormalizer, TextNormalizer>();
                    services.AddSingleton<ITranslationProvider, OpenAiTranslationProvider>();
                    services.AddSingleton<ITranslationPipeline, TranslationPipeline>();
                    services.AddSingleton<ICaptionCaptureService, WindowsLiveCaptionsCaptureService>();

                    // App services
                    services.AddSingleton<INavigationService, NavigationService>();
                    services.AddSingleton<OverlayViewModel>();
                    services.AddSingleton<IOverlayService, OverlayService>();
                    services.AddSingleton<IHeaderService, HeaderService>();
                    services.AddSingleton<INotificationService, NotificationService>();
                    
                    // ViewModels
                    services.AddTransient<ShellViewModel>();
                    services.AddTransient<HomeViewModel>();
                    services.AddTransient<LiveViewModel>();
                    services.AddTransient<ProvidersViewModel>();
                    services.AddSingleton<SettingsViewModel>();
                    services.AddSingleton<HistoryViewModel>();
                    services.AddTransient<DiagnosticsViewModel>();
                    
                    // Windows
                    services.AddSingleton<MainWindow>();
                })
                .Build();
                
            // Ensure DB is created and migrations are applied
            using var scope = Host.Services.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            try
            {
                dbContext.Database.Migrate();
            }
            catch (Microsoft.Data.Sqlite.SqliteException ex) when (ex.SqliteErrorCode == 1 || ex.Message.Contains("already exists"))
            {
                // Legacy EnsureCreated database detected (no Migrations History).
                // Wipe the incompatible schema and safely recreate it.
                dbContext.Database.EnsureDeleted();
                dbContext.Database.Migrate();
            }

            // Connect pipeline events to overlay
            var pipeline = Host.Services.GetRequiredService<ITranslationPipeline>() as TranslationPipeline;
            var overlay = Host.Services.GetRequiredService<IOverlayService>();
            if (pipeline != null)
            {
                pipeline.TranslationCompleted += (_, text) => overlay.UpdateTranslation(pipeline.ActiveOriginalText, text);
            }
        }

        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            // Initialize session based on user preference (must complete before window activates)
            InitializeSessionAsync().GetAwaiter().GetResult();

            LaunchLiveCaptionsIfConfigured();

            _window = Host.Services.GetRequiredService<MainWindow>();
            _window.Activate();
        }

        /// <summary>
        /// Starts Windows Live Captions when the user has opted in. The capture service only attaches to an
        /// already-running instance, so without this the user has to press Win+Ctrl+L before every session.
        /// </summary>
        private void LaunchLiveCaptionsIfConfigured()
        {
            var configService = Host.Services.GetRequiredService<IConfigurationService>();
            var diagnostics = Host.Services.GetRequiredService<IDiagnosticsService>();

            if (!configService.GetValue("AutoLaunchLiveCaptions", false))
                return;

            try
            {
                if (System.Diagnostics.Process.GetProcessesByName("LiveCaptions").Length > 0)
                    return;

                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "LiveCaptions",
                    UseShellExecute = true
                });
                diagnostics.LogInformation("Launched Windows Live Captions.");
            }
            catch (Exception ex)
            {
                // Live Captions is unavailable on some Windows builds; the capture service will warn the user.
                diagnostics.LogWarning($"Could not auto-launch Live Captions: {ex.Message}");
            }
        }

        private async Task InitializeSessionAsync()
        {
            try
            {
                var sessionService = Host.Services.GetRequiredService<ISessionService>();
                var configService = Host.Services.GetRequiredService<IConfigurationService>();

                var launchBehavior = configService.GetValue("SessionLaunchBehavior", 0); // Default: Resume

                if (launchBehavior == 0) // Resume last session
                {
                    try
                    {
                        await sessionService.GetOrCreateCurrentSessionAsync();
                    }
                    catch (InvalidOperationException)
                    {
                        // No session exists for brand new user - that's OK, they'll create one via UI
                        System.Diagnostics.Debug.WriteLine("No session to resume. User must create first session.");
                    }
                }
                else if (launchBehavior == 1) // Create new session
                {
                    // Check if the latest session is empty and delete it to prevent accumulation
                    var lastSession = await sessionService.GetLastActiveSessionAsync();
                    if (lastSession != null && !await sessionService.SessionHasHistoryAsync(lastSession.Id))
                    {
                        await sessionService.DeleteSessionAsync(lastSession.Id);
                    }
                    await sessionService.CreateNewSessionAsync();
                }
                else if (launchBehavior == 3) // Home Page
                {
                    // No session initialization - user will select/create from Home page
                    System.Diagnostics.Debug.WriteLine("Home Page mode - no session initialized on startup.");
                }
                // else launchBehavior == 2 (Prompt user) - LiveViewModel will handle this on page load
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Session initialization failed: {ex.Message}");
                // Continue app launch - UI will handle no-session state
            }
        }
    }
}
