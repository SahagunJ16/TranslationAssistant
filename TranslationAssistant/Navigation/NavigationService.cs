using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using System;
using TranslationAssistant.Application.Abstractions;

namespace TranslationAssistant.Navigation;

public sealed class NavigationService : INavigationService
{
    private Frame? _frame;

    public void Initialize(Frame frame)
    {
        _frame = frame;
    }

    public void Navigate(Type pageType, NavigationModes navigationMode = NavigationModes.Replace, object? parameter = null)
    {
        _frame?.Navigate(pageType, parameter, CreateTransition(navigationMode));
    }

    public void NavigateBack()
    {
        if (_frame?.CanGoBack == true)
        {
            _frame.GoBack();
        }
    }

    private static NavigationTransitionInfo CreateTransition(NavigationModes mode)
    {
        return mode switch
        {
            NavigationModes.Replace => new EntranceNavigationTransitionInfo(),

            NavigationModes.DrillIn => new SlideNavigationTransitionInfo
            {
                Effect = SlideNavigationTransitionEffect.FromRight
            },

            _ => new EntranceNavigationTransitionInfo()
        };
    }

    public bool CanGoBack => _frame?.CanGoBack ?? false;
}
