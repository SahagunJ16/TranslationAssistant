using System;

namespace TranslationAssistant.Application.Abstractions;

/// <summary>
/// Abstraction for the floating translation overlay window.
/// The overlay passively displays the latest translation result.
/// It does NOT own any business logic.
/// </summary>
public interface IOverlayService
{
    void Show();
    void Hide();
    bool IsVisible { get; }
    void UpdateTranslation(string originalText, string translatedText);

    /// <summary>Raised when the overlay requests to be closed by the user.</summary>
    event EventHandler? CloseRequested;
}
