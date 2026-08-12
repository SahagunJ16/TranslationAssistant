using System;
using System.Collections.Generic;
using Microsoft.UI.Xaml;

namespace TranslationAssistant.Services;

public interface IHeaderService
{
    IReadOnlyList<string>? Breadcrumbs { get; }
    
    event EventHandler? HeaderChanged;

    void UpdateHeader(IReadOnlyList<string>? breadcrumbs);
}
