using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using System;

namespace TranslationAssistant.Converters;

public sealed class BoolToSelectionModeConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        var isTrue = value as bool? == true;

        var falseMode = ListViewSelectionMode.None;
        var trueMode = ListViewSelectionMode.Multiple;

        if (parameter is string param && !string.IsNullOrWhiteSpace(param))
        {
            var parts = param.Split(',');

            if (parts.Length == 2)
            {
                if (Enum.TryParse(parts[0].Trim(), true, out ListViewSelectionMode parsedFalse))
                {
                    falseMode = parsedFalse;
                }

                if (Enum.TryParse(parts[1].Trim(), true, out ListViewSelectionMode parsedTrue))
                {
                    trueMode = parsedTrue;
                }
            }
        }

        return isTrue ? trueMode : falseMode;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        if (value is not ListViewSelectionMode mode)
        {
            return false;
        }

        if (parameter is string param && !string.IsNullOrWhiteSpace(param))
        {
            var parts = param.Split(',');

            if (parts.Length == 2 &&
                Enum.TryParse(parts[1].Trim(), true, out ListViewSelectionMode trueMode))
            {
                return mode == trueMode;
            }
        }

        return mode == ListViewSelectionMode.Multiple;
    }
}