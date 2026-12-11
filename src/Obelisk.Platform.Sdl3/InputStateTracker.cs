using Obelisk.Abstractions;

namespace Obelisk.Platform.Sdl3;

internal sealed class InputStateTracker
{
    private readonly HashSet<Key> _keysDown = [];
    private readonly HashSet<Key> _keysPressed = [];
    private readonly HashSet<Key> _keysReleased = [];
    private readonly HashSet<MouseButton> _mouseButtonsDown = [];
    private readonly HashSet<MouseButton> _mouseButtonsPressed = [];
    private readonly HashSet<MouseButton> _mouseButtonsReleased = [];
    private readonly List<string> _committedText = [];
    private TextComposition? _composition;
    private float _mouseX;
    private float _mouseY;
    private float _wheelX;
    private float _wheelY;

    public void BeginFrame()
    {
        _committedText.Clear();
        _wheelX = _wheelY = 0;
        _keysPressed.Clear();
        _keysReleased.Clear();
        _mouseButtonsPressed.Clear();
        _mouseButtonsReleased.Clear();
    }

    public void Apply(Sdl3PlatformEvent platformEvent)
    {
        switch (platformEvent.Type)
        {
            case Sdl3EventType.TextInput:
                if (platformEvent.Text is { Length: > 0 } text) _committedText.Add(text);
                _composition = null;
                break;
            case Sdl3EventType.TextEditing:
                _composition = platformEvent.Text is { Length: > 0 } editing
                    ? new TextComposition(editing, platformEvent.CompositionStart, platformEvent.CompositionLength)
                    : null;
                break;
            case Sdl3EventType.MouseWheel:
                if (!float.IsFinite(platformEvent.WheelX) || !float.IsFinite(platformEvent.WheelY))
                    throw new InvalidDataException("Mouse wheel deltas must be finite.");
                _wheelX += platformEvent.WheelX;
                _wheelY += platformEvent.WheelY;
                break;
            case Sdl3EventType.KeyDown when platformEvent.Key is { } key:
                if (_keysDown.Add(key)) _keysPressed.Add(key);
                break;
            case Sdl3EventType.KeyUp when platformEvent.Key is { } key:
                if (_keysDown.Remove(key)) _keysReleased.Add(key);
                break;
            case Sdl3EventType.MouseMoved:
                SetMousePosition(platformEvent);
                break;
            case Sdl3EventType.MouseButtonDown when platformEvent.MouseButton is { } button:
                SetMousePosition(platformEvent);
                if (_mouseButtonsDown.Add(button)) _mouseButtonsPressed.Add(button);
                break;
            case Sdl3EventType.MouseButtonUp when platformEvent.MouseButton is { } button:
                SetMousePosition(platformEvent);
                if (_mouseButtonsDown.Remove(button)) _mouseButtonsReleased.Add(button);
                break;
        }
    }

    public void ClearComposition() => _composition = null;

    public InputSnapshot Capture() => new(
        new KeyboardSnapshot(_keysDown, _keysPressed, _keysReleased),
        new MouseSnapshot(_mouseX, _mouseY, _mouseButtonsDown,
            _mouseButtonsPressed, _mouseButtonsReleased, _wheelX, _wheelY),
        _committedText, _composition);

    private void SetMousePosition(Sdl3PlatformEvent platformEvent)
    {
        _mouseX = platformEvent.MouseX;
        _mouseY = platformEvent.MouseY;
    }
}
