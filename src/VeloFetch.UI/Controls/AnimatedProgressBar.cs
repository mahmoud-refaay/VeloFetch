using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace VeloFetch.UI.Controls;

public class AnimatedProgressBar : System.Windows.Controls.ProgressBar
{
    private bool _hasAcceptedInitialValue;

    public static readonly DependencyProperty AnimatedRatioProperty =
        DependencyProperty.Register(
            nameof(AnimatedRatio),
            typeof(double),
            typeof(AnimatedProgressBar),
            new PropertyMetadata(0.0));

    public double AnimatedRatio
    {
        get => (double)GetValue(AnimatedRatioProperty);
        private set => SetValue(AnimatedRatioProperty, value);
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        if (e.Property == ValueProperty &&
            e.NewValue is double newValue)
        {
            if (!_hasAcceptedInitialValue || !IsLoaded)
            {
                SetCurrentValue(AnimatedRatioProperty, CalculateRatio(newValue));
                _hasAcceptedInitialValue = true;
            }
            else
            {
                AnimateRatio(newValue);
            }
        }

        base.OnPropertyChanged(e);
    }

    protected override void OnInitialized(EventArgs e)
    {
        base.OnInitialized(e);
        AnimatedRatio = CalculateRatio(Value);
        _hasAcceptedInitialValue = true;
    }

    private void AnimateRatio(double value)
    {
        var target = CalculateRatio(value);
        if (Math.Abs(AnimatedRatio - target) <= 0.001)
        {
            AnimatedRatio = target;
            return;
        }

        BeginAnimation(
                AnimatedRatioProperty,
                new DoubleAnimation(AnimatedRatio, target, TimeSpan.FromMilliseconds(360))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
    }

    private double CalculateRatio(double value)
    {
        if (Maximum <= Minimum)
        {
            return 0;
        }

        var ratio = (value - Minimum) / (Maximum - Minimum);
        return Math.Clamp(ratio, 0, 1);
    }
}
