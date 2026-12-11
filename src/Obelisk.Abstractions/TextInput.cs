namespace Obelisk.Abstractions;

/// <summary>Controls operating-system text entry on the game thread.</summary>
public interface ITextInput
{
    /// <summary>Enables Unicode text and IME composition events.</summary>
    void Start();

    /// <summary>Ends text input and discards any unfinished composition.</summary>
    void Stop();

    /// <summary>Positions suggestions using a rectangle in logical window coordinates and a horizontal caret offset.</summary>
    void SetArea(int x, int y, int width, int height, int cursorOffset = 0);
}

/// <summary>Represents the IME preedit text and selection in Unicode scalar values; -1 means unavailable.</summary>
public sealed class TextComposition(string text, int start, int length)
{
    /// <summary>Gets the uncommitted text.</summary>
    public string Text { get; } = text ?? throw new ArgumentNullException(nameof(text));
    /// <summary>Gets the composition caret or selection start.</summary>
    public int Start { get; } = start;
    /// <summary>Gets the selected length.</summary>
    public int Length { get; } = length;
}
