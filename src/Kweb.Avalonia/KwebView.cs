using System.Collections.Immutable;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Styling;
using Kweb.Dom;
using Kweb.Layout;
using Kweb.Paint;
using Kweb.Style.Media;

namespace Kweb.Avalonia;

/// <summary>Displays a <see cref="KwebDocument"/>: CSS layout and Skia painting owned by kweb.</summary>
public sealed class KwebView : Control
{
    /// <summary>Defines the <see cref="Document"/> property.</summary>
    public static readonly StyledProperty<KwebDocument?> DocumentProperty =
        AvaloniaProperty.Register<KwebView, KwebDocument?>(nameof(Document));

    private DisplayList? _list;
    private (Size Size, double Scale, ThemeVariant? Theme) _laidOut;
    private bool _dirty = true;

    /// <summary>Creates the view.</summary>
    public KwebView()
    {
        ClipToBounds = true;
        ActualThemeVariantChanged += (_, _) => Refresh();
    }

    /// <summary>The document to display.</summary>
    public KwebDocument? Document
    {
        get => GetValue(DocumentProperty);
        set => SetValue(DocumentProperty, value);
    }

    /// <summary>The layout of the last arrange pass.</summary>
    public LayoutTree? LayoutTree { get; private set; }

    /// <summary>The display list of the last arrange pass.</summary>
    public DisplayList? DisplayList => _list;

    /// <summary>The element at a point of the control.</summary>
    /// <param name="point">Point in device independent pixels.</param>
    /// <returns>The element, or null.</returns>
    public Element? HitTest(Point point) => _list?.HitTest((float)(point.X * _laidOut.Scale), (float)(point.Y * _laidOut.Scale));

    /// <inheritdoc/>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA2000", Justification = "Avalonia owns the custom draw operation and disposes it.")]
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_list is { } list)
        {
            context.Custom(new DrawOperation(list, new Rect(Bounds.Size), _laidOut.Scale));
        }
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);
        if (change.Property == DocumentProperty)
        {
            var (old, next) = change.GetOldAndNewValue<KwebDocument?>();
            if (old is not null)
            {
                old.Changed -= OnDocumentChanged;
            }

            if (next is not null)
            {
                next.Changed += OnDocumentChanged;
            }

            Refresh();
        }
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize) => new(
        double.IsFinite(availableSize.Width) ? availableSize.Width : 800,
        double.IsFinite(availableSize.Height) ? availableSize.Height : 600);

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        Update(finalSize);
        return finalSize;
    }

    private void OnDocumentChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        _dirty = true;
        InvalidateArrange();
        InvalidateVisual();
    }

    private void Update(Size size)
    {
        double scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        var key = (size, scale, ActualThemeVariant);
        if (!_dirty && key == _laidOut)
        {
            return;
        }

        _laidOut = key;
        _dirty = false;
        _list = null;
        LayoutTree = null;
        if (Document is not { } document)
        {
            return;
        }

        int width = (int)Math.Round(size.Width), height = (int)Math.Round(size.Height);
        document.Styles.SetMediaEnvironment(new MediaEnvironment
        {
            Width = width,
            Height = height,
            DeviceWidth = width,
            DeviceHeight = height,
            Resolution = scale,
            Scheme = ActualThemeVariant == ThemeVariant.Dark ? ColorScheme.Dark : ColorScheme.Light,
        });
        LayoutTree = new LayoutEngine(new LayoutOptions { TextShaper = Document.TextShaper }).Layout(document.Document, new Viewport(width, height), document.Styles);
        _list = DisplayListBuilder.Build(LayoutTree, scale);
        InvalidateVisual();
    }

    private sealed class DrawOperation(DisplayList list, Rect bounds, double scale) : ICustomDrawOperation
    {
        public Rect Bounds => bounds;

        public void Render(ImmediateDrawingContext context)
        {
            // Without the Skia backend there is no canvas; nothing can be drawn.
            if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature)
            {
                return;
            }

            using ISkiaSharpApiLease lease = feature.Lease();
            var canvas = lease.SkCanvas;
            int saved = canvas.Save();

            // The display list is in device pixels; the canvas unit here is a device independent pixel.
            canvas.Scale((float)(1 / scale));
            SkiaRasterizer.Draw(list, canvas);
            canvas.RestoreToCount(saved);
        }

        public bool HitTest(Point p) => bounds.Contains(p);

        public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);

        public override bool Equals(object? obj) => ReferenceEquals(this, obj);

        public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);

        public void Dispose()
        {
        }
    }
}
