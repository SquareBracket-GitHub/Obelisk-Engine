using Obelisk.Abstractions;
using Obelisk.Graphics2D;

namespace Obelisk.Platform.Sdl3;

internal interface ISdl3Api
{
    ISdlAudioApi? AudioApi => null;
    bool InitializeVideo();

    nint CreateWindow(string title, int width, int height, bool resizable);
    uint GetWindowId(nint window) => 0;
    OutputSize GetOutputSize(nint window) => default;

    bool InitializeShaderCompiler();

    nint CreateGpuDevice();

    bool ClaimWindowForGpuDevice(nint device, nint window);

    nint CreateCanvasPipeline(nint device, nint window);
    nint CreateCanvasPipeline(nint device, nint window, int samples) => CreateCanvasPipeline(device, window);
    IRenderDevice GetRenderDevice(nint device) => throw new NotSupportedException();

    bool RenderGpuFrame(
        nint device,
        nint window,
        nint pipeline,
        IReadOnlyList<RenderCommand2D> rectangles);

    Texture CreateTexture(nint device, RgbaImage image) => throw new NotSupportedException();

    void EnableDebugCapture(nint pipeline) => throw new NotSupportedException("Debug capture is unavailable.");
    byte[] CaptureScreenshot(nint pipeline) => throw new NotSupportedException("Debug capture is unavailable.");

    bool TryPollEvent(out Sdl3PlatformEvent platformEvent);

    bool StartTextInput(nint window) => throw new NotSupportedException();
    bool StopTextInput(nint window) => throw new NotSupportedException();
    bool SetTextInputArea(nint window, int x, int y, int width, int height, int cursor) => throw new NotSupportedException();

    void DestroyWindow(nint window);

    void ReleaseGpuPipeline(nint device, nint pipeline);

    void ReleaseWindowFromGpuDevice(nint device, nint window);

    void DestroyGpuDevice(nint device);

    void QuitShaderCompiler();

    void Quit();

    string GetError();
}

internal readonly record struct Sdl3PlatformEvent(
    Sdl3EventType Type,
    Key? Key = null,
    MouseButton? MouseButton = null,
    float MouseX = 0,
    float MouseY = 0,
    int Width = 0,
    int Height = 0,
    float WheelX = 0,
    float WheelY = 0,
    string? Text = null,
    int CompositionStart = -1,
    int CompositionLength = -1,
    uint WindowId = 0);

internal enum Sdl3EventType
{
    Other,
    TextEditing,
    TextInput,
    FocusLost,
    QuitRequested,
    KeyDown,
    KeyUp,
    MouseMoved,
    MouseWheel,
    MouseButtonDown,
    MouseButtonUp,
    WindowResized,
    WindowMinimized,
    WindowRestored,
}
