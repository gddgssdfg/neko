using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DesktopPet.App.Renderer;
using DesktopPet.Sdk;

namespace DesktopPet.App.Windows;

internal sealed class SkinSocketMaskWindow : Window
{
    public SkinSocketMaskWindow(string folder, SpriteAtlas atlas, SpriteState state, int frame, Vector anchor)
    {
        var key = state.EyeLayer!;
        var eye = atlas.GetEye(key)!;
        if ((long)eye.PixelWidth * eye.PixelHeight > 4_000_000)
            throw new InvalidOperationException("眼层过大，请先缩小源素材。");
        var path = Path.Combine(folder, SpriteAtlas.SocketMaskFileName(key));
        var original = File.Exists(path) ? File.ReadAllBytes(path) : null;
        var canvas = new MaskCanvas(state.Frames[frame].Bitmap, eye, atlas.GetSocketMask(key), anchor, atlas.PixelArt);
        Title = "编辑眼眶遮罩";
        Width = 540;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        NekoDesign.Apply(this);

        var panel = new StackPanel { Margin = new Thickness(20) };
        panel.Children.Add(PluginUi.Text("绿色区域是瞳孔可见范围。同一眼层的动作共享这张遮罩。", sub: true));
        panel.Children.Add(canvas);
        var controls = new WrapPanel();
        var size = new ComboBox { ItemsSource = new[] { 1, 3, 5, 9, 17 }, SelectedItem = 3, MinWidth = 64 };
        size.SelectionChanged += (_, _) => canvas.BrushSize = size.SelectedItem is int value ? value : 3;
        controls.Children.Add(PluginUi.Text("笔刷直径（源像素）"));
        controls.Children.Add(size);
        var erase = new CheckBox { Content = "橡皮", Margin = new Thickness(12, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        erase.Checked += (_, _) => canvas.Erase = true;
        erase.Unchecked += (_, _) => canvas.Erase = false;
        controls.Children.Add(erase);
        var reset = PluginUi.Button("还原草稿");
        reset.Click += (_, _) => canvas.Reset();
        controls.Children.Add(reset);
        panel.Children.Add(controls);
        var status = PluginUi.Text("", sub: true);
        status.TextWrapping = TextWrapping.Wrap;
        var save = PluginUi.Button("保存遮罩");
        save.Margin = new Thickness(0, 12, 0, 8);
        save.Click += (_, _) =>
        {
            try
            {
                SaveMask(path, original, canvas.Mask);
                DialogResult = true;
            }
            catch (Exception error) { status.Text = error.Message; }
        };
        panel.Children.Add(save);
        panel.Children.Add(status);
        Content = panel;
    }

    internal static void SaveMask(string path, byte[]? original, BitmapSource mask)
    {
        if (SpriteAtlas.AlphaBBox(mask).IsEmpty) throw new InvalidOperationException("请至少画出一个可见区域。");
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(mask));
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                encoder.Save(stream);
            if (original is null) File.Move(temporary, path);
            else
            {
                if (!File.ReadAllBytes(path).AsSpan().SequenceEqual(original))
                    throw new IOException("遮罩文件已被修改。请重新载入后再编辑。");
                var backup = Path.Combine(Core.Paths.Data, "host", "skin-backups", Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(backup);
                File.Replace(temporary, path, Path.Combine(backup, Path.GetFileName(path)));
            }
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    private sealed class MaskCanvas : FrameworkElement
    {
        private readonly BitmapSource _body, _eye;
        private readonly Vector _anchor;
        private readonly int _width, _height, _stride;
        private readonly byte[] _initial, _pixels;
        private Point? _last;
        public WriteableBitmap Mask { get; }
        public int BrushSize { get; set; } = 3;
        public bool Erase { get; set; }

        public MaskCanvas(BitmapSource body, BitmapSource eye, BitmapSource? socket, Vector anchor, bool pixelArt)
        {
            Height = 340;
            _body = body; _eye = eye; _anchor = anchor;
            _width = eye.PixelWidth; _height = eye.PixelHeight; _stride = _width * 4;
            _initial = new byte[checked(_stride * _height)];
            var seed = socket is not null && socket.PixelWidth == _width && socket.PixelHeight == _height ? socket : eye;
            new FormatConvertedBitmap(seed, PixelFormats.Bgra32, null, 0).CopyPixels(_initial, _stride, 0);
            for (var i = 0; i < _initial.Length; i += 4)
                _initial[i] = _initial[i + 1] = _initial[i + 2] = 255;
            _pixels = new byte[_initial.Length];
            Mask = new WriteableBitmap(_width, _height, 96, 96, PixelFormats.Bgra32, null);
            RenderOptions.SetBitmapScalingMode(this, pixelArt ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
            Reset();
        }

        private double Zoom => Math.Min(ActualWidth / _width, ActualHeight / _height);
        private Point Origin => new((ActualWidth - _width * Zoom) / 2, (ActualHeight - _height * Zoom) / 2);
        public void Reset() { _initial.CopyTo(_pixels, 0); DrawMask(); }

        private void DrawMask()
        {
            Mask.WritePixels(new Int32Rect(0, 0, _width, _height), _pixels, _stride, 0);
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Brushes.DimGray, null, new Rect(RenderSize));
            if (Zoom <= 0) return;
            var size = new Size(_width * Zoom, _height * Zoom);
            dc.DrawImage(_body, new Rect(Origin, size));
            var eyeRect = new Rect(Origin + _anchor * Zoom, size);
            dc.DrawImage(_eye, eyeRect);
            dc.PushOpacityMask(new ImageBrush(Mask) { Stretch = Stretch.Fill, ViewportUnits = BrushMappingMode.Absolute, Viewport = eyeRect });
            dc.DrawRectangle(Brushes.SpringGreen, null, eyeRect);
            dc.Pop();
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            if (Zoom <= 0 || !CaptureMouse()) return;
            Paint(e.GetPosition(this));
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed) Paint(e.GetPosition(this));
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();
        protected override void OnLostMouseCapture(MouseEventArgs e) { _last = null; base.OnLostMouseCapture(e); }

        private void Paint(Point position)
        {
            var point = (Point)((position - Origin) / Zoom - _anchor);
            if (point.X < 0 || point.Y < 0 || point.X >= _width || point.Y >= _height) { _last = null; return; }
            var start = _last ?? point;
            var distance = point - start;
            var steps = Math.Max(1, (int)Math.Ceiling(distance.Length));
            var radius = BrushSize / 2;
            for (var step = 0; step <= steps; step++)
            {
                var center = start + distance * ((double)step / steps);
                var cx = (int)center.X; var cy = (int)center.Y;
                for (var y = Math.Max(0, cy - radius); y <= Math.Min(_height - 1, cy + radius); y++)
                for (var x = Math.Max(0, cx - radius); x <= Math.Min(_width - 1, cx + radius); x++)
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= radius * radius)
                        _pixels[y * _stride + x * 4 + 3] = Erase ? (byte)0 : (byte)255;
            }
            _last = point;
            DrawMask();
        }
    }
}
