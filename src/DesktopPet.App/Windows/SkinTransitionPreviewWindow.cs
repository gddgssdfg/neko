using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DesktopPet.App.Core;
using DesktopPet.App.Renderer;
using DesktopPet.Core;
using DesktopPet.Sdk;

namespace DesktopPet.App.Windows;

internal sealed class SkinTransitionPreviewWindow : Window
{
    private sealed record Route(SkinTransition Transition)
    {
        public override string ToString() => $"{Transition.From} → {Transition.Via} → {Transition.To}";
    }

    public SkinTransitionPreviewWindow(SpriteAtlas atlas)
    {
        Title = "动作过渡预览";
        Width = 480;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        NekoDesign.Apply(this);

        var renderer = new PetRenderer(atlas) { Scale = 4 };
        var surface = new DrawingVisualHost(renderer) { HorizontalAlignment = HorizontalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(surface, atlas.PixelArt ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
        var routes = atlas.Transitions.Select(transition => new Route(transition)).ToArray();
        var picker = new ComboBox { ItemsSource = routes, Margin = new Thickness(0, 0, 0, 12) };
        var replay = PluginUi.Button("重播");
        var panel = new StackPanel { Margin = new Thickness(20) };
        panel.Children.Add(picker);
        panel.Children.Add(new Border { Child = surface, Padding = new Thickness(0, 18, 0, 18) });
        panel.Children.Add(replay);
        Content = panel;

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        var clock = Stopwatch.StartNew();
        long previous = 0;
        double elapsed = 0;
        double targetHold = 0;
        var requested = false;
        var target = PetState.Idle;
        void Restart()
        {
            if (picker.SelectedItem is not Route route ||
                !Enum.TryParse<PetState>(route.Transition.From, true, out var source) ||
                !Enum.TryParse(route.Transition.To, true, out target)) return;
            renderer.SetAtlas(atlas);
            renderer.Play(source);
            previous = clock.ElapsedTicks;
            elapsed = targetHold = 0;
            requested = false;
            if (IsLoaded && IsVisible && WindowState != WindowState.Minimized) timer.Start();
        }

        timer.Tick += (_, _) =>
        {
            var now = clock.ElapsedTicks;
            var delta = Math.Min((double)(now - previous) / Stopwatch.Frequency, .1);
            previous = now;
            elapsed += delta;
            if (!requested && elapsed >= .6)
            {
                renderer.Play(target);
                requested = true;
            }
            renderer.Tick(TimeSpan.FromSeconds(delta));
            if (requested && !renderer.IsTransitioning)
            {
                targetHold += delta;
                if (targetHold >= 1) timer.Stop();
            }
        };
        replay.Click += (_, _) => Restart();
        picker.SelectionChanged += (_, _) => Restart();
        picker.SelectedIndex = 0;
        Loaded += (_, _) => Restart();
        StateChanged += (_, _) =>
        {
            if (WindowState == WindowState.Minimized) timer.Stop();
            else Restart();
        };
        Closed += (_, _) => timer.Stop();
    }
}
