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
                    
                    // ViewModels
                    services.AddTransient<ShellViewModel>();
                    services.AddTransient<LiveViewModel>();
                    services.AddTransient<ProvidersViewModel>();
                    services.AddTransient<SettingsViewModel>();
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
                pipeline.TranslationCompleted += (_, text) => overlay.UpdateTranslation(text);
            }
        }

        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            _window = Host.Services.GetRequiredService<MainWindow>();
            _window.Activate();
        }
    }
}
