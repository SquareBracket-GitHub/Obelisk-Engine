namespace Obelisk.Abstractions;

/// <summary>Immutable keyboard and mouse state captured for one game-loop frame.</summary>
public sealed class InputSnapshot
{
    /// <summary>Gets an immutable snapshot with no keys/buttons down and mouse position zero.</summary>
    public static InputSnapshot Empty { get; } = new(
        new KeyboardSnapshot([], [], []),
        new MouseSnapshot(0, 0, [], [], []));

    /// <summary>Borrows nonnull immutable keyboard and mouse snapshots.</summary>
    public InputSnapshot(KeyboardSnapshot keyboard, MouseSnapshot mouse)
        : this(keyboard, mouse, [], null) { }

    /// <summary>Copies the committed text events and stores the current composition.</summary>
    public InputSnapshot(KeyboardSnapshot keyboard, MouseSnapshot mouse,
        IEnumerable<string> committedText, TextComposition? composition)
    {
        ArgumentNullException.ThrowIfNull(keyboard);
        ArgumentNullException.ThrowIfNull(mouse);
        Keyboard = keyboard;
        Mouse = mouse;
        CommittedText = Array.AsReadOnly(committedText.ToArray());
        Composition = composition;
    }

    /// <summary>Gets this frame's keyboard snapshot.</summary>
    public KeyboardSnapshot Keyboard { get; }
    /// <summary>Gets this frame's mouse snapshot.</summary>
    public MouseSnapshot Mouse { get; }
    /// <summary>Gets committed Unicode text events in arrival order for this frame.</summary>
    public IReadOnlyList<string> CommittedText { get; }
    /// <summary>Gets the current uncommitted IME composition, if any.</summary>
    public TextComposition? Composition { get; }
}

/// <summary>Stores independent copies of held, newly pressed and newly released keys for one frame.</summary>
public sealed class KeyboardSnapshot
{
    private readonly HashSet<Key> _down;
    private readonly HashSet<Key> _pressed;
    private readonly HashSet<Key> _released;

    /// <summary>Copies the three supplied key collections; edge states last one frame.</summary>
    public KeyboardSnapshot(IEnumerable<Key> down, IEnumerable<Key> pressed, IEnumerable<Key> released)
    {
        _down = new HashSet<Key>(down);
        _pressed = new HashSet<Key>(pressed);
        _released = new HashSet<Key>(released);
    }

    /// <summary>Tests whether the key or mouse button is held in this snapshot.</summary>
    public bool IsDown(Key key) => _down.Contains(key);
    /// <summary>Tests whether a down edge was captured in this frame, excluding key repeat.</summary>
    public bool WasPressed(Key key) => _pressed.Contains(key);
    /// <summary>Tests whether an up edge was captured in this frame, including focus-loss release.</summary>
    public bool WasReleased(Key key) => _released.Contains(key);
}

/// <summary>Stores output-space mouse position and copied button states for one frame.</summary>
public sealed class MouseSnapshot
{
    private readonly HashSet<MouseButton> _down;
    private readonly HashSet<MouseButton> _pressed;
    private readonly HashSet<MouseButton> _released;

    /// <summary>Copies button states and stores the supplied output-space mouse position.</summary>
    public MouseSnapshot(float x, float y, IEnumerable<MouseButton> down,
        IEnumerable<MouseButton> pressed, IEnumerable<MouseButton> released)
        : this(x, y, down, pressed, released, 0, 0) { }

    /// <summary>Copies mouse states and finite horizontal/vertical wheel deltas accumulated this frame.</summary>
    public MouseSnapshot(float x, float y, IEnumerable<MouseButton> down,
        IEnumerable<MouseButton> pressed, IEnumerable<MouseButton> released, float wheelX, float wheelY)
    {
        if (!float.IsFinite(wheelX) || !float.IsFinite(wheelY)) throw new ArgumentOutOfRangeException(nameof(wheelX));
        X = x;
        Y = y;
        WheelX = wheelX;
        WheelY = wheelY;
        _down = new HashSet<MouseButton>(down);
        _pressed = new HashSet<MouseButton>(pressed);
        _released = new HashSet<MouseButton>(released);
    }

    /// <summary>Gets the mouse's horizontal output-space coordinate.</summary>
    public float X { get; }
    /// <summary>Gets the mouse's vertical output-space coordinate.</summary>
    public float Y { get; }
    /// <summary>Gets this frame's horizontal scroll amount; positive is right. Not a pixel distance.</summary>
    public float WheelX { get; }
    /// <summary>Gets this frame's vertical scroll amount; positive is away from the user. Not a pixel distance.</summary>
    public float WheelY { get; }
    /// <summary>Tests whether the key or mouse button is held in this snapshot.</summary>
    public bool IsDown(MouseButton button) => _down.Contains(button);
    /// <summary>Tests whether a down edge was captured in this frame, excluding key repeat.</summary>
    public bool WasPressed(MouseButton button) => _pressed.Contains(button);
    /// <summary>Tests whether an up edge was captured in this frame, including focus-loss release.</summary>
    public bool WasReleased(MouseButton button) => _released.Contains(button);
}

/// <summary>Identifies the keyboard keys mapped by the engine, without native key codes.</summary>
public enum Key
{
    /// <summary>The A key.</summary>
    A,
    /// <summary>The B key.</summary>
    B,
    /// <summary>The C key.</summary>
    C,
    /// <summary>The D key.</summary>
    D,
    /// <summary>The E key.</summary>
    E,
    /// <summary>The F key.</summary>
    F,
    /// <summary>The G key.</summary>
    G,
    /// <summary>The H key.</summary>
    H,
    /// <summary>The I key.</summary>
    I,
    /// <summary>The J key.</summary>
    J,
    /// <summary>The K key.</summary>
    K,
    /// <summary>The L key.</summary>
    L,
    /// <summary>The M key.</summary>
    M,
    /// <summary>The N key.</summary>
    N,
    /// <summary>The O key.</summary>
    O,
    /// <summary>The P key.</summary>
    P,
    /// <summary>The Q key.</summary>
    Q,
    /// <summary>The R key.</summary>
    R,
    /// <summary>The S key.</summary>
    S,
    /// <summary>The T key.</summary>
    T,
    /// <summary>The U key.</summary>
    U,
    /// <summary>The V key.</summary>
    V,
    /// <summary>The W key.</summary>
    W,
    /// <summary>The X key.</summary>
    X,
    /// <summary>The Y key.</summary>
    Y,
    /// <summary>The Z key.</summary>
    Z,
    /// <summary>The digit 0 key.</summary>
    Alpha0,
    /// <summary>The digit 1 key.</summary>
    Alpha1,
    /// <summary>The digit 2 key.</summary>
    Alpha2,
    /// <summary>The digit 3 key.</summary>
    Alpha3,
    /// <summary>The digit 4 key.</summary>
    Alpha4,
    /// <summary>The digit 5 key.</summary>
    Alpha5,
    /// <summary>The digit 6 key.</summary>
    Alpha6,
    /// <summary>The digit 7 key.</summary>
    Alpha7,
    /// <summary>The digit 8 key.</summary>
    Alpha8,
    /// <summary>The digit 9 key.</summary>
    Alpha9,
    /// <summary>The Left key.</summary>
    Left,
    /// <summary>The Right key.</summary>
    Right,
    /// <summary>The Up key.</summary>
    Up,
    /// <summary>The Down key.</summary>
    Down,
    /// <summary>The Space key.</summary>
    Space,
    /// <summary>The Enter key.</summary>
    Enter,
    /// <summary>The Escape key.</summary>
    Escape,
    /// <summary>The Tab key.</summary>
    Tab,
    /// <summary>The Backspace key.</summary>
    Backspace,
    /// <summary>The LeftShift key.</summary>
    LeftShift,
    /// <summary>The RightShift key.</summary>
    RightShift,
    /// <summary>The LeftControl key.</summary>
    LeftControl,
    /// <summary>The RightControl key.</summary>
    RightControl,
    /// <summary>The LeftAlt key.</summary>
    LeftAlt,
    /// <summary>The RightAlt key.</summary>
    RightAlt,
    /// <summary>The F1 function key.</summary>
    F1,
    /// <summary>The F2 function key.</summary>
    F2,
    /// <summary>The F3 function key.</summary>
    F3,
    /// <summary>The F4 function key.</summary>
    F4,
    /// <summary>The F5 function key.</summary>
    F5,
    /// <summary>The F6 function key.</summary>
    F6,
    /// <summary>The F7 function key.</summary>
    F7,
    /// <summary>The F8 function key.</summary>
    F8,
    /// <summary>The F9 function key.</summary>
    F9,
    /// <summary>The F10 function key.</summary>
    F10,
    /// <summary>The F11 function key.</summary>
    F11,
    /// <summary>The F12 function key.</summary>
    F12,
    /// <summary>The F13 function key.</summary>
    F13,
    /// <summary>The F14 function key.</summary>
    F14,
    /// <summary>The F15 function key.</summary>
    F15,
    /// <summary>The F16 function key.</summary>
    F16,
    /// <summary>The F17 function key.</summary>
    F17,
    /// <summary>The F18 function key.</summary>
    F18,
    /// <summary>The F19 function key.</summary>
    F19,
    /// <summary>The F20 function key.</summary>
    F20,
    /// <summary>The F21 function key.</summary>
    F21,
    /// <summary>The F22 function key.</summary>
    F22,
    /// <summary>The F23 function key.</summary>
    F23,
    /// <summary>The F24 function key.</summary>
    F24,
    /// <summary>The numeric keypad 0 key.</summary>
    Keypad0,
    /// <summary>The numeric keypad 1 key.</summary>
    Keypad1,
    /// <summary>The numeric keypad 2 key.</summary>
    Keypad2,
    /// <summary>The numeric keypad 3 key.</summary>
    Keypad3,
    /// <summary>The numeric keypad 4 key.</summary>
    Keypad4,
    /// <summary>The numeric keypad 5 key.</summary>
    Keypad5,
    /// <summary>The numeric keypad 6 key.</summary>
    Keypad6,
    /// <summary>The numeric keypad 7 key.</summary>
    Keypad7,
    /// <summary>The numeric keypad 8 key.</summary>
    Keypad8,
    /// <summary>The numeric keypad 9 key.</summary>
    Keypad9,
    /// <summary>The numeric keypad add key.</summary>
    KeypadAdd,
    /// <summary>The numeric keypad subtract key.</summary>
    KeypadSubtract,
    /// <summary>The numeric keypad multiply key.</summary>
    KeypadMultiply,
    /// <summary>The numeric keypad divide key.</summary>
    KeypadDivide,
    /// <summary>The numeric keypad decimal key.</summary>
    KeypadDecimal,
    /// <summary>The numeric keypad enter key.</summary>
    KeypadEnter,
    /// <summary>The numeric keypad equals key.</summary>
    KeypadEquals,
    /// <summary>The numeric keypad comma key.</summary>
    KeypadComma,
    /// <summary>The leftbracket punctuation key.</summary>
    LeftBracket,
    /// <summary>The rightbracket punctuation key.</summary>
    RightBracket,
    /// <summary>The backslash punctuation key.</summary>
    Backslash,
    /// <summary>The semicolon punctuation key.</summary>
    Semicolon,
    /// <summary>The apostrophe punctuation key.</summary>
    Apostrophe,
    /// <summary>The comma punctuation key.</summary>
    Comma,
    /// <summary>The period punctuation key.</summary>
    Period,
    /// <summary>The slash punctuation key.</summary>
    Slash,
    /// <summary>The minus punctuation key.</summary>
    Minus,
    /// <summary>The equals punctuation key.</summary>
    Equals,
    /// <summary>The grave punctuation key.</summary>
    Grave,
}

/// <summary>Identifies mapped mouse buttons without exposing platform values.</summary>
public enum MouseButton
{
    /// <summary>The Left mouse button.</summary>
    Left,
    /// <summary>The Middle mouse button.</summary>
    Middle,
    /// <summary>The Right mouse button.</summary>
    Right,
    /// <summary>The X1 mouse button.</summary>
    X1,
    /// <summary>The X2 mouse button.</summary>
    X2,
}
