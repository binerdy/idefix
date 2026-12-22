using System.ComponentModel;
using Idefix.App.Services;
using Idefix.App.ViewModels;

namespace Idefix.App.Views;

public sealed partial class SplashView : UserControl
{
    public SplashView(SplashViewModel viewModel)
    {
        this.ViewModel = viewModel;
        this.InitializeComponent();
        this.ViewModel.PropertyChanged += this.OnViewModelChanged;
    }

    public SplashViewModel ViewModel { get; }

    public Task LeaveAsync()
    {
        this.ViewModel.PropertyChanged -= this.OnViewModelChanged;
        return Motion.AnimateAsync(this.Stage, "Opacity", to: 0, TimeSpan.FromMilliseconds(180));
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SplashViewModel.Progress))
        {
            _ = Motion.AnimateAsync(this.Bar, "Value", this.ViewModel.Progress, TimeSpan.FromMilliseconds(350));
        }
    }
}
