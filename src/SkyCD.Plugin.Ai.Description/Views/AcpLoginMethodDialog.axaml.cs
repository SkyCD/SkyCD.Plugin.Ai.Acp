using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using SkyCD.Plugin.Ai.Description.Models;
using SkyCD.UI.Components.Localization;
using SkyCD.UI.Localization;

namespace SkyCD.Plugin.Ai.Description.Views;

internal sealed partial class AcpLoginMethodDialog : Window
{
    private AcpAuthenticationMethod? selected;

    internal AcpLoginMethodDialog(string title, string prompt, IReadOnlyList<AcpAuthenticationMethod> methods)
    {
        InitializeComponent();
        Title = title;
        Choices.Label = prompt;
        Methods.ItemsSource = methods;
        ConfirmButton.Content = LocalizationService.Current.Get(UiKeys.Ok);
        CancelButton.Content = LocalizationService.Current.Get(UiKeys.Cancel);
    }

    private void SelectFirstMethod(object? sender, EventArgs e)
    {
        if (Methods.GetVisualDescendants().OfType<RadioButton>().FirstOrDefault() is { } first)
        {
            first.IsChecked = true;
            first.Focus();
        }
    }

    private void MethodChanged(object? sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton { IsChecked: true, DataContext: AcpAuthenticationMethod method })
            return;

        selected = method;
        Description.Text = method.Description;
        Description.IsVisible = !string.IsNullOrWhiteSpace(method.Description);
        ConfirmButton.IsEnabled = true;
    }

    private void Confirm(object? sender, RoutedEventArgs e) => Close(selected);

    private void Cancel(object? sender, RoutedEventArgs e) => Close();
}
