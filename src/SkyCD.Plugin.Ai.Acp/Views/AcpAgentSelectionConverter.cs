using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data.Converters;
using SkyCD.Plugin.Ai.Acp.Models;

namespace SkyCD.Plugin.Ai.Acp.Views;

public sealed class AcpAgentSelectionConverter : IMultiValueConverter
{
    public object Convert(IList<object?> values, System.Type targetType, object? parameter, CultureInfo culture)
        => values.Count == 2 && values[0] is AcpAgentChoice { IsInstalled: true } agent && Equals(agent, values[1]);
}
