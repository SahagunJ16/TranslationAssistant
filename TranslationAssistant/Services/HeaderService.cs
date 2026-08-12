using System;
using System.Collections.Generic;
using Microsoft.UI.Xaml;

namespace TranslationAssistant.Services;

public class HeaderService : IHeaderService
{
    public IReadOnlyList<string>? Breadcrumbs { get; private set; }

    public event EventHandler? HeaderChanged;

    public void UpdateHeader(IReadOnlyList<string>? breadcrumbs)
    {
        Breadcrumbs = breadcrumbs;
        HeaderChanged?.Invoke(this, EventArgs.Empty);
    }
}
