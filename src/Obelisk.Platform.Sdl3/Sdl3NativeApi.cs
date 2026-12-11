using Obelisk.Abstractions;
using Obelisk.Graphics2D;
using SDL3;

namespace Obelisk.Platform.Sdl3;

internal sealed partial class Sdl3NativeApi : ISdl3Api
{
    public static Sdl3NativeApi Instance { get; } = new();
    public ISdlAudioApi AudioApi { get; } = new SdlAudioApi();

    // Accessed only on the SDL owning thread. Resources are removed before device destruction.
    private readonly Dictionary<nint, CanvasRenderer> _renderers = [];

    private Sdl3NativeApi()
    {
    }

    public uint GetWindowId(nint window) => SDL.GetWindowID(window);

    public bool StartTextInput(nint window) => SDL.StartTextInput(window);
    public bool StopTextInput(nint window) => SDL.StopTextInput(window);

    public bool SetTextInputArea(nint window, int x, int y, int width, int height, int cursor)
    {
        var area = new SDL.Rect { X = x, Y = y, W = width, H = height };
        return SDL.SetTextInputArea(window, in area, cursor);
    }

    public bool InitializeVideo()
    {
        return SDL.Init(SDL.InitFlags.Video);
    }

    public nint CreateWindow(string title, int width, int height, bool resizable)
    {
        var flags = SDL.WindowFlags.HighPixelDensity | (resizable ? SDL.WindowFlags.Resizable : 0);
        return SDL.CreateWindow(title, width, height, flags);
    }

    public OutputSize GetOutputSize(nint window)
    {
        if (!SDL.GetWindowSizeInPixels(window, out var width, out var height)) throw new Sdl3Exception("Window pixel size", SDL.GetError());
        return new(width, height);
    }

    public bool InitializeShaderCompiler()
    {
        return ShaderCross.Init();
    }

    public nint CreateGpuDevice()
    {
        return SDL.CreateGPUDevice(ShaderCross.GetSPIRVShaderFormats(), debugMode: false, name: null);
    }

    public bool ClaimWindowForGpuDevice(nint device, nint window)
    {
        return SDL.ClaimWindowForGPUDevice(device, window);
    }

    public nint CreateCanvasPipeline(nint device, nint window)
        => CreateCanvasPipeline(device, window, 1);

    public nint CreateCanvasPipeline(nint device, nint window, int samples)
    {
        var renderer = new CanvasRenderer(device, SDL.GetGPUSwapchainTextureFormat(device, window), samples)
        { DisplayScaleProvider = () => SDL.GetWindowDisplayScale(window) };
        _renderers.Add(renderer.Pipeline, renderer);
        return renderer.Pipeline;
    }

    public Texture CreateTexture(nint device, RgbaImage image) =>
        _renderers.Values.Single(r => r.Device == device).CreateTexture(image);
    public IRenderDevice GetRenderDevice(nint device) => _renderers.Values.Single(r => r.Device == device);

    public bool RenderGpuFrame(nint device, nint window, nint pipeline, IReadOnlyList<RenderCommand2D> drawing)
    {
        var commands = SDL.AcquireGPUCommandBuffer(device);
        if (commands == 0) return false;
        var submitted = false;
        try
        {
            if (!SDL.WaitAndAcquireGPUSwapchainTexture(commands, window, out var target, out var width, out var height))
                return false;
            if (target != 0 && width > 0 && height > 0)
            {
                var renderer = _renderers[pipeline];
                if (_debugSnapshots.TryGetValue(pipeline, out var snapshot))
                {
                    if (snapshot is null || snapshot.Texture.Width != width || snapshot.Texture.Height != height)
                    {
                        snapshot?.Dispose();
                        snapshot = renderer.CreateRenderTarget((int)width, (int)height);
                        _debugSnapshots[pipeline] = snapshot;
                    }
                    if (!renderer.RecordSnapshot(commands, snapshot, drawing)) return false;
                    var canvas = new Canvas2D { Blend = BlendMode.Opaque };
                    canvas.DrawSprite(snapshot.Texture, new(0, 0, width, height));
                    drawing = canvas.Commands;
                }
                if (!renderer.Record(commands, target, width, height, drawing)) return false;
            }
            submitted = true; // SDL consumes the command buffer even if submission fails.
            return SDL.SubmitGPUCommandBuffer(commands);
        }
        finally
        {
            if (!submitted) SDL.CancelGPUCommandBuffer(commands);
        }
    }

    public bool TryPollEvent(out Sdl3PlatformEvent platformEvent)
    {
        if (!SDL.PollEvent(out var nativeEvent))
        {
            platformEvent = new Sdl3PlatformEvent(Sdl3EventType.Other);
            return false;
        }

        var eventType = (SDL.EventType)nativeEvent.Type;
        var windowId = eventType == SDL.EventType.MouseMotion ? nativeEvent.Motion.WindowID : nativeEvent.Button.WindowID;
        var mx = eventType == SDL.EventType.MouseMotion ? nativeEvent.Motion.X : nativeEvent.Button.X;
        var my = eventType == SDL.EventType.MouseMotion ? nativeEvent.Motion.Y : nativeEvent.Button.Y;
        if (eventType is SDL.EventType.MouseMotion or SDL.EventType.MouseButtonDown or SDL.EventType.MouseButtonUp)
        {
            var window = SDL.GetWindowFromID(windowId);
            if (window != 0 && SDL.GetWindowSize(window, out var logicalWidth, out var logicalHeight) && logicalWidth > 0 && logicalHeight > 0)
            {
                var pixels = GetOutputSize(window);
                mx *= (float)pixels.Width / logicalWidth;
                my *= (float)pixels.Height / logicalHeight;
            }
        }
        var output = eventType is SDL.EventType.WindowResized or SDL.EventType.WindowPixelSizeChanged
            ? GetOutputSize(SDL.GetWindowFromID(nativeEvent.Window.WindowID)) : default;
        platformEvent = eventType switch
        {
            SDL.EventType.TextEditing => new(Sdl3EventType.TextEditing,
                Text: System.Runtime.InteropServices.Marshal.PtrToStringUTF8(nativeEvent.Edit.Text),
                CompositionStart: nativeEvent.Edit.Start, CompositionLength: nativeEvent.Edit.Length,
                WindowId: nativeEvent.Edit.WindowID),
            SDL.EventType.TextInput => new(Sdl3EventType.TextInput,
                Text: System.Runtime.InteropServices.Marshal.PtrToStringUTF8(nativeEvent.Text.Text),
                WindowId: nativeEvent.Text.WindowID),
            SDL.EventType.WindowFocusLost => new(Sdl3EventType.FocusLost, WindowId: nativeEvent.Window.WindowID),
            SDL.EventType.Quit => new(Sdl3EventType.QuitRequested),
            SDL.EventType.WindowMinimized => new(Sdl3EventType.WindowMinimized),
            SDL.EventType.WindowRestored or SDL.EventType.WindowMaximized => new(Sdl3EventType.WindowRestored),
            SDL.EventType.KeyDown => new(Sdl3EventType.KeyDown, MapKey(nativeEvent.Key.Key)),
            SDL.EventType.KeyUp => new(Sdl3EventType.KeyUp, MapKey(nativeEvent.Key.Key)),
            SDL.EventType.MouseWheel => new(Sdl3EventType.MouseWheel,
                WheelX: nativeEvent.Wheel.X * (nativeEvent.Wheel.Direction == SDL.MouseWheelDirection.Flipped ? -1 : 1),
                WheelY: nativeEvent.Wheel.Y * (nativeEvent.Wheel.Direction == SDL.MouseWheelDirection.Flipped ? -1 : 1)),
            SDL.EventType.MouseMotion => new(
                Sdl3EventType.MouseMoved,
                MouseX: mx,
                MouseY: my),
            SDL.EventType.MouseButtonDown => new(
                Sdl3EventType.MouseButtonDown,
                MouseButton: MapMouseButton(nativeEvent.Button.Button),
                MouseX: mx,
                MouseY: my),
            SDL.EventType.MouseButtonUp => new(
                Sdl3EventType.MouseButtonUp,
                MouseButton: MapMouseButton(nativeEvent.Button.Button),
                MouseX: mx,
                MouseY: my),
            SDL.EventType.WindowResized or SDL.EventType.WindowPixelSizeChanged => new(
                Sdl3EventType.WindowResized,
                Width: output.Width,
                Height: output.Height),
            _ => new(Sdl3EventType.Other),
        };

        return true;
    }

    public void DestroyWindow(nint window)
    {
        SDL.DestroyWindow(window);
    }

    public void ReleaseGpuPipeline(nint device, nint pipeline)
    {
        if (_debugSnapshots.Remove(pipeline, out var snapshot)) snapshot?.Dispose();
        if (_renderers.Remove(pipeline, out var renderer)) renderer.Dispose();
    }

    public void ReleaseWindowFromGpuDevice(nint device, nint window)
    {
        SDL.ReleaseWindowFromGPUDevice(device, window);
    }

    public void DestroyGpuDevice(nint device)
    {
        SDL.WaitForGPUIdle(device);
        SDL.DestroyGPUDevice(device);
    }

    public void QuitShaderCompiler()
    {
        ShaderCross.Quit();
    }

    public void Quit()
    {
        SDL.Quit();
    }

    public string GetError()
    {
        return SDL.GetError();
    }

    internal static nint CompileShader(
        nint device,
        string source,
        ShaderCross.ShaderStage stage, uint uniformBuffers = 0)
    {
        var bytecode = ShaderCross.CompileSPIRVFromHLSL(
            source,
            "main",
            stage,
            out var bytecodeSize,
            includeDir: null!,
            props: 0);

        if (bytecode == 0)
        {
            return 0;
        }

        try
        {
            var resources = new ShaderCross.GraphicsShaderResourceInfo
            {
                NumUniformBuffers = uniformBuffers,
                NumSamplers = stage == ShaderCross.ShaderStage.Fragment ? 1U : 0U,
            };
            return ShaderCross.CompileGraphicsShaderFromSPIRV(
                device,
                bytecode,
                bytecodeSize,
                "main",
                stage,
                in resources,
                infoProps: 0,
                shaderProps: 0);
        }
        finally
        {
            SDL.Free(bytecode);
        }
    }

    internal static Key? MapKey(SDL.Keycode keycode)
    {
        if (keycode is >= SDL.Keycode.A and <= SDL.Keycode.Z)
        {
            return Key.A + (int)(keycode - SDL.Keycode.A);
        }

        return keycode switch
        {
            SDL.Keycode.Alpha0 => Key.Alpha0,
            SDL.Keycode.Alpha1 => Key.Alpha1,
            SDL.Keycode.Alpha2 => Key.Alpha2,
            SDL.Keycode.Alpha3 => Key.Alpha3,
            SDL.Keycode.Alpha4 => Key.Alpha4,
            SDL.Keycode.Alpha5 => Key.Alpha5,
            SDL.Keycode.Alpha6 => Key.Alpha6,
            SDL.Keycode.Alpha7 => Key.Alpha7,
            SDL.Keycode.Alpha8 => Key.Alpha8,
            SDL.Keycode.Alpha9 => Key.Alpha9,
            SDL.Keycode.Left => Key.Left,
            SDL.Keycode.Right => Key.Right,
            SDL.Keycode.Up => Key.Up,
            SDL.Keycode.Down => Key.Down,
            SDL.Keycode.Space => Key.Space,
            SDL.Keycode.Return => Key.Enter,
            SDL.Keycode.Escape => Key.Escape,
            SDL.Keycode.Tab => Key.Tab,
            SDL.Keycode.Backspace => Key.Backspace,
            SDL.Keycode.LShift => Key.LeftShift,
            SDL.Keycode.RShift => Key.RightShift,
            SDL.Keycode.LCtrl => Key.LeftControl,
            SDL.Keycode.RCtrl => Key.RightControl,
            SDL.Keycode.LAlt => Key.LeftAlt,
            SDL.Keycode.RAlt => Key.RightAlt,
            SDL.Keycode.F1 => Key.F1,
            SDL.Keycode.F2 => Key.F2,
            SDL.Keycode.F3 => Key.F3,
            SDL.Keycode.F4 => Key.F4,
            SDL.Keycode.F5 => Key.F5,
            SDL.Keycode.F6 => Key.F6,
            SDL.Keycode.F7 => Key.F7,
            SDL.Keycode.F8 => Key.F8,
            SDL.Keycode.F9 => Key.F9,
            SDL.Keycode.F10 => Key.F10,
            SDL.Keycode.F11 => Key.F11,
            SDL.Keycode.F12 => Key.F12,
            SDL.Keycode.F13 => Key.F13,
            SDL.Keycode.F14 => Key.F14,
            SDL.Keycode.F15 => Key.F15,
            SDL.Keycode.F16 => Key.F16,
            SDL.Keycode.F17 => Key.F17,
            SDL.Keycode.F18 => Key.F18,
            SDL.Keycode.F19 => Key.F19,
            SDL.Keycode.F20 => Key.F20,
            SDL.Keycode.F21 => Key.F21,
            SDL.Keycode.F22 => Key.F22,
            SDL.Keycode.F23 => Key.F23,
            SDL.Keycode.F24 => Key.F24,
            SDL.Keycode.Kp0 => Key.Keypad0,
            SDL.Keycode.Kp1 => Key.Keypad1,
            SDL.Keycode.Kp2 => Key.Keypad2,
            SDL.Keycode.Kp3 => Key.Keypad3,
            SDL.Keycode.Kp4 => Key.Keypad4,
            SDL.Keycode.Kp5 => Key.Keypad5,
            SDL.Keycode.Kp6 => Key.Keypad6,
            SDL.Keycode.Kp7 => Key.Keypad7,
            SDL.Keycode.Kp8 => Key.Keypad8,
            SDL.Keycode.Kp9 => Key.Keypad9,
            SDL.Keycode.KpPlus => Key.KeypadAdd,
            SDL.Keycode.KpMinus => Key.KeypadSubtract,
            SDL.Keycode.KpMultiply => Key.KeypadMultiply,
            SDL.Keycode.KpDivide => Key.KeypadDivide,
            SDL.Keycode.KpPeriod => Key.KeypadDecimal,
            SDL.Keycode.KpEnter => Key.KeypadEnter,
            SDL.Keycode.KpEquals => Key.KeypadEquals,
            SDL.Keycode.KpComma => Key.KeypadComma,
            SDL.Keycode.LeftBracket => Key.LeftBracket,
            SDL.Keycode.RightBracket => Key.RightBracket,
            SDL.Keycode.Backslash => Key.Backslash,
            SDL.Keycode.Semicolon => Key.Semicolon,
            SDL.Keycode.Apostrophe => Key.Apostrophe,
            SDL.Keycode.Comma => Key.Comma,
            SDL.Keycode.Period => Key.Period,
            SDL.Keycode.Slash => Key.Slash,
            SDL.Keycode.Minus => Key.Minus,
            SDL.Keycode.Equals => Key.Equals,
            SDL.Keycode.Grave => Key.Grave,
            _ => null,
        };
    }

    private static MouseButton? MapMouseButton(byte button) => button switch
    {
        1 => MouseButton.Left,
        2 => MouseButton.Middle,
        3 => MouseButton.Right,
        4 => MouseButton.X1,
        5 => MouseButton.X2,
        _ => null,
    };
}
