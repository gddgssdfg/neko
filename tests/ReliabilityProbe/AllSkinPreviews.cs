using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DesktopPet.App.Core;
using DesktopPet.App.Renderer;
using DesktopPet.Core;

internal static partial class Program
{
    private static void CaptureAllSkins(string output)
    {
        Directory.CreateDirectory(output);
        var inventory = new List<object>();
        foreach (var skin in SkinRegistry.Scan(Paths.Assets))
        {
            var atlas = SpriteAtlas.InspectFolder(skin.Directory);
            var folder = Path.Combine(output, skin.Id);
            Directory.CreateDirectory(folder);
            var clips = new List<object>();
            foreach (var state in atlas.States.Values)
            {
                var renderer = new PetRenderer(atlas) { Scale = 4 };
                var animator = Field<FrameAnimator>(renderer, "_animator");
                var cycle = state.Fps == 0 ? 1 : state.FrameDurations.Count > 0
                    ? state.FrameDurations.Sum() : state.Frames.Length / state.Fps;
                animator.Loop = true;
                animator.SetState(state, restart: true);
                if (state.Name == "walk") renderer.SetWalkDirection(1);
                var sampleCount = Math.Max(1, (int)Math.Ceiling(cycle / .04));
                var duration = TimeSpan.FromSeconds(sampleCount * .04);
                if (state.TypingRestFrame.HasValue) renderer.SetTypingActive(duration + TimeSpan.FromSeconds(1));
                SavePreview(folder, state.Name, renderer, atlas.PixelArt, sampleCount);
                clips.Add(new { name = state.Name, frames = state.Frames.Length, fps = state.Fps, cycle, samples = sampleCount });
            }
            var routes = new List<object>();
            foreach (var route in atlas.Transitions)
            {
                var from = Enum.Parse<PetState>(route.From, true);
                var to = Enum.Parse<PetState>(route.To, true);
                var renderer = new PetRenderer(atlas) { Scale = 4 };
                renderer.Play(from);
                var bridge = atlas.States[route.Via];
                var length = bridge.FrameDurations.Count > 0 ? bridge.FrameDurations.Sum() : bridge.Frames.Length / bridge.Fps;
                var samples = 30 + (int)Math.Ceiling(length / .04);
                var name = $"route-{route.From}-{route.To}";
                SavePreview(folder, name, renderer, atlas.PixelArt, samples, index =>
                {
                    if (index == 12)
                    {
                        renderer.Play(to);
                        Require(renderer.IsTransitioning, $"route did not start: {skin.Id}/{name}");
                    }
                });
                routes.Add(new { name, route.From, route.Via, route.To, samples });
            }
            inventory.Add(new { id = skin.Id, title = skin.DisplayName, clips, routes });
            Console.WriteLine($"{skin.Id}: {clips.Count} actions and {routes.Count} routes");
        }
        File.WriteAllText(Path.Combine(output, "inventory.json"), JsonSerializer.Serialize(inventory, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void SavePreview(string folder, string name, PetRenderer renderer, bool pixelArt, int samples, Action<int>? onFrame = null)
    {
        var encoder = new GifBitmapEncoder();
        for (var index = 0; index < samples; index++)
        {
            onFrame?.Invoke(index);
            var visual = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual, pixelArt ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(Brushes.DimGray, null, new Rect(0, 0, 144, 144));
                dc.PushTransform(new TranslateTransform(8, 8));
                renderer.Draw(dc);
                dc.Pop();
            }
            var bitmap = new RenderTargetBitmap(144, 144, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            var palette = new BitmapPalette(bitmap, 256);
            encoder.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(bitmap, PixelFormats.Indexed8, palette, 0)));
            renderer.Tick(TimeSpan.FromMilliseconds(40));
        }
        SaveTimedCharacterGif(encoder, Path.Combine(folder, name + ".gif"), samples, 4);
    }
}
