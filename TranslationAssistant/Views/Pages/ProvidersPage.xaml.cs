using System.Collections.Generic;
using Microsoft.UI.Xaml.Controls;
using TranslationAssistant.Application.Abstractions;
using TranslationAssistant.ViewModels;

namespace TranslationAssistant.Views.Pages;

public sealed partial class ProvidersPage : Page
{
    public ProvidersViewModel ViewModel { get; }

    public ProvidersPage()
    {
        ViewModel = (App.Current as App)!.Host.Services.GetService(typeof(ProvidersViewModel)) as ProvidersViewModel
            ?? throw new System.InvalidOperationException("ProvidersViewModel not found in DI Container.");

        InitializeComponent();
    }
}
