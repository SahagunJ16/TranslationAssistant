using System;
using System.Runtime.Versioning;

namespace TranslationAssistant.Application.Abstractions;

public enum NavigationModes
{
    Replace,
    DrillIn
}

public interface INavigationService
{
    void Navigate(Type pageType, NavigationModes mode = NavigationModes.Replace, object? parameter = null);
    void NavigateBack();
    bool CanGoBack { get; }
}
