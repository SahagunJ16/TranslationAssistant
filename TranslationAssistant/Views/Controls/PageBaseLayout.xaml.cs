using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Foundation;
using Windows.Foundation.Collections;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using TranslationAssistant.ViewModels;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace TranslationAssistant.Views.Controls;

public sealed partial class PageBaseLayout : UserControl
{
    public PageBaseLayout()
    {
        InitializeComponent();
        UpdateHeaderSubVisibility();
        UpdateFooterVisibility();
    }

    public UIElement? HeaderLeft
    {
        get => (UIElement?)GetValue(HeaderLeftProperty);
        set => SetValue(HeaderLeftProperty, value);
    }

    public static readonly DependencyProperty HeaderLeftProperty =
        DependencyProperty.Register(
            nameof(HeaderLeft),
            typeof(UIElement),
            typeof(PageBaseLayout),
            new PropertyMetadata(null));

    public UIElement? HeaderRight
    {
        get => (UIElement?)GetValue(HeaderRightProperty);
        set => SetValue(HeaderRightProperty, value);
    }

    public static readonly DependencyProperty HeaderRightProperty =
        DependencyProperty.Register(
            nameof(HeaderRight),
            typeof(UIElement),
            typeof(PageBaseLayout),
            new PropertyMetadata(null));

    public UIElement? HeaderSub
    {
        get => (UIElement?)GetValue(HeaderSubProperty);
        set => SetValue(HeaderSubProperty, value);
    }

    public static readonly DependencyProperty HeaderSubProperty =
        DependencyProperty.Register(
            nameof(HeaderSub),
            typeof(UIElement),
            typeof(PageBaseLayout),
            new PropertyMetadata(null, OnHeaderSubChanged));

    public UIElement? Body
    {
        get => (UIElement?)GetValue(BodyProperty);
        set => SetValue(BodyProperty, value);
    }

    public static readonly DependencyProperty BodyProperty =
        DependencyProperty.Register(
            nameof(Body),
            typeof(UIElement),
            typeof(PageBaseLayout),
            new PropertyMetadata(null));

    public UIElement? Footer
    {
        get => (UIElement?)GetValue(FooterProperty);
        set => SetValue(FooterProperty, value);
    }

    public static readonly DependencyProperty FooterProperty =
        DependencyProperty.Register(
            nameof(Footer),
            typeof(UIElement),
            typeof(PageBaseLayout),
            new PropertyMetadata(null, OnFooterChanged));

    private static void OnHeaderSubChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is PageBaseLayout control)
        {
            control.UpdateHeaderSubVisibility();
        }
    }

    private static void OnFooterChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is PageBaseLayout control)
        {
            control.UpdateFooterVisibility();
        }
    }

    private void UpdateFooterVisibility()
    {
        if (FooterContainer is null)
            return;

        FooterContainer.Visibility = Footer is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void UpdateHeaderSubVisibility()
    {
        if (HeaderSubContainer is null)
            return;

        HeaderSubContainer.Visibility = HeaderSub is null
            ? Visibility.Collapsed
            : Visibility.Visible;
    }
}
