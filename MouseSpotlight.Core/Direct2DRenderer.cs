using System;
using System.Runtime.InteropServices;
using Vortice.Direct2D1;
using Vortice.DXGI;
using Vortice.Mathematics;
using MouseSpotlight.Core.Native;

namespace MouseSpotlight.Core;

public class Direct2DRenderer : IDisposable
{
    private readonly int _width;
    private readonly int _height;
    private ID2D1Factory? _factory;
    private ID2D1RenderTarget? _renderTarget;
    private ID2D1Layer? _layer;
    private IntPtr _dib;
    private IntPtr _hdcMem;
    private IntPtr _bits;
    private IntPtr _oldBitmap;
    private bool _disposed;

    public int SpotlightRadius { get; set; } = 150;
    public int FeatherWidth { get; set; } = 50;
    public float DimOpacity { get; set; } = 0.85f;

    public Direct2DRenderer(int width, int height)
    {
        _width = width;
        _height = height;
        Initialize();
    }

    private void Initialize()
    {
        try
        {
            _factory = D2D1.CreateFactory<ID2D1Factory>();

            var hdcScreen = IntPtr.Zero;
            _hdcMem = Gdi32.CreateCompatibleDC(hdcScreen);
            if (_hdcMem == IntPtr.Zero)
            {
                Logger.LogError("CreateCompatibleDC failed", Marshal.GetLastWin32Error());
                throw new InvalidOperationException("Failed to create compatible DC");
            }

            var bmi = new Gdi32.BITMAPINFO
            {
                bmiHeader = new Gdi32.BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf<Gdi32.BITMAPINFOHEADER>(),
                    biWidth = _width,
                    biHeight = -_height,
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = Gdi32.BI_RGB
                }
            };

            _dib = Gdi32.CreateDIBSection(_hdcMem, ref bmi, Gdi32.DIB_RGB_COLORS, out _bits, IntPtr.Zero, 0);
            if (_dib == IntPtr.Zero)
            {
                Logger.LogError("CreateDIBSection failed", Marshal.GetLastWin32Error());
                throw new InvalidOperationException("Failed to create DIB section");
            }

            _oldBitmap = Gdi32.SelectObject(_hdcMem, _dib);

            var renderTargetProperties = new RenderTargetProperties
            {
                Type = RenderTargetType.Default,
                PixelFormat = new Vortice.DCommon.PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied),
                DpiX = 96,
                DpiY = 96
            };

            _renderTarget = _factory.CreateDCRenderTarget(renderTargetProperties);
            _renderTarget.BindDC(_hdcMem, new Vortice.RawRect(0, 0, _width, _height));
            
            _layer = _renderTarget.CreateLayer(null);
        }
        catch (Exception ex)
        {
            Logger.Log($"D2D Initialization error: {ex.Message}");
            throw;
        }
    }

    public void Render(int cursorX, int cursorY, out IntPtr hdcSrc)
    {
        if (_disposed || _renderTarget == null)
        {
            hdcSrc = IntPtr.Zero;
            return;
        }

        try
        {
            _renderTarget.BeginDraw();
            _renderTarget.AntialiasMode = AntialiasMode.PerPrimitive;

            var opacityBrush = CreateOpacityMaskBrush(cursorX, cursorY);
            
            var layerParams = new LayerParameters
            {
                ContentBounds = new Vortice.RawRectF(0, 0, _width, _height),
                GeometricMask = null,
                MaskAntialiasMode = AntialiasMode.PerPrimitive,
                MaskTransform = System.Numerics.Matrix3x2.Identity,
                Opacity = 1.0f,
                OpacityBrush = opacityBrush,
                LayerOptions = LayerOptions.None
            };

            _renderTarget.PushLayer(layerParams, _layer);
            _renderTarget.Clear(new Color4(0, 0, 0, DimOpacity));
            _renderTarget.PopLayer();

            opacityBrush.Dispose();

            _renderTarget.EndDraw();
            hdcSrc = _hdcMem;
        }
        catch (Exception ex)
        {
            Logger.Log($"Render error: {ex.Message}");
            hdcSrc = IntPtr.Zero;
        }
    }

    private ID2D1RadialGradientBrush CreateOpacityMaskBrush(int centerX, int centerY)
    {
        var outerRadius = SpotlightRadius + FeatherWidth;
        var innerRatio = (float)SpotlightRadius / outerRadius;

        var stops = new GradientStop[]
        {
            new() { Position = 0.0f, Color = new Color4(1, 1, 1, 0) },
            new() { Position = innerRatio, Color = new Color4(1, 1, 1, 0) },
            new() { Position = 1.0f, Color = new Color4(1, 1, 1, 1) }
        };

        var gradientStops = _renderTarget!.CreateGradientStopCollection(stops, Gamma.Linear, ExtendMode.Clamp);
        
        var properties = new RadialGradientBrushProperties
        {
            Center = new System.Numerics.Vector2(centerX, centerY),
            GradientOriginOffset = System.Numerics.Vector2.Zero,
            RadiusX = outerRadius,
            RadiusY = outerRadius
        };

        var brush = _renderTarget.CreateRadialGradientBrush(properties, gradientStops);
        gradientStops.Dispose();
        
        return brush;
    }

    public void Dispose()
    {
        if (_disposed) return;

        _layer?.Dispose();
        _renderTarget?.Dispose();
        _factory?.Dispose();

        if (_oldBitmap != IntPtr.Zero)
        {
            Gdi32.SelectObject(_hdcMem, _oldBitmap);
            _oldBitmap = IntPtr.Zero;
        }

        if (_dib != IntPtr.Zero)
        {
            Gdi32.DeleteObject(_dib);
            _dib = IntPtr.Zero;
        }

        if (_hdcMem != IntPtr.Zero)
        {
            Gdi32.DeleteDC(_hdcMem);
            _hdcMem = IntPtr.Zero;
        }

        _disposed = true;
        GC.SuppressFinalize(this);
    }
}
