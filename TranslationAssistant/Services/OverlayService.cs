using System;
using Microsoft.UI.Dispatching;
using TranslationAssistant.Application.Abstractions;
using TranslationAssistant.ViewModels;

namespace TranslationAssistant.Services;

/// <summary>
/// Concrete implementation of IOverlayService.
/// Manages the lifecycle of the OverlayWindow and pushes translated text into it.
/// Lives in the Presentation layer because it controls a UI element.
/// </summary>
public sealed class OverlayService : IOverlayService
{
    private readonly OverlayViewModel _viewModel;
    private readonly DispatcherQueue _dispatcherQueue;
    private OverlayWindow? _overlayWindow;

    public bool IsVisible => _overlayWindow != null;

    public event EventHandler? CloseRequested;

    public OverlayService(OverlayViewModel viewModel)
    {
        _viewModel = viewModel;
        _dispatcherQueue = DispatcherQueue.GetForCurrentThread();
    }

    public void Show()
    {
        if (_overlayWindow != null) return;

        _dispatcherQueue.TryEnqueue(() =>
        {
            _overlayWindow = new OverlayWindow(_viewModel);
            _overlayWindow.Closed += OnOverlayClosed;
            _overlayWindow.Activate();
        });
    }

    public void Hide()
    {
        _dispatcherQueue.TryEnqueue(() =>
        {
            if (_overlayWindow != null)
            {
                _overlayWindow.Closed -= OnOverlayClosed;
                _overlayWindow.Close();
                _overlayWindow = null;
            }
        });
    }

    public void UpdateTranslation(string originalText, string translatedText)
    {
        _dispatcherQueue.TryEnqueue(() =>
        {
            _viewModel.OriginalText = originalText;
            _viewModel.TranslatedText = translatedText;
        });
    }

    private void OnOverlayClosed(object sender, Microsoft.UI.Xaml.WindowEventArgs args)
    {
        _overlayWindow = null;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }
}
