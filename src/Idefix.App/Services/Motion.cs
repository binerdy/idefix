using Microsoft.UI.Xaml.Media.Animation;
using Windows.UI.ViewManagement;

namespace Idefix.App.Services;

public static class Motion
{
    public static bool IsEnabled => new UISettings().AnimationsEnabled || Environment.GetEnvironmentVariable("IDEFIX_FORCE_ANIMATIONS") == "1";

    public static Task AnimateAsync(DependencyObject target, string property, double to, TimeSpan duration)
    {
        var animation = new DoubleAnimation
        {
            To = to,
            Duration = IsEnabled ? duration : TimeSpan.Zero,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            EnableDependentAnimation = true,
        };
        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, property);
        var done = new TaskCompletionSource();
        var storyboard = new Storyboard { Children = { animation } };
        storyboard.Completed += (_, _) => done.TrySetResult();
        storyboard.Begin();
        return done.Task;
    }
}
