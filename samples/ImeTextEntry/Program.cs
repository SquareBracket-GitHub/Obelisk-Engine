using System.Globalization;
using System.Numerics;
using Obelisk.Abstractions;
using Obelisk.Graphics2D;
using Obelisk.Plugins.Text;
using Obelisk.Vanilla;

if (args.Length != 1)
{
    Console.Error.WriteLine("Pass a font file that contains Korean glyphs.");
    return 2;
}

using var face = FontFace.LoadFile(args[0]);
return ObeliskApp.Run(new NameEntry(face), new AppOptions { Title = "Obelisk IME · Korean name entry", Width = NameEntry.Width, Height = NameEntry.Height, Resizable = false });

internal sealed class NameEntry(FontFace face) : IGame
{
    internal const int Width = 640;
    internal const int Height = 240;

    private DynamicFont? _font;
    private ITextInput? _input;
    private string _name = "";
    private string _composition = "";

    public void Initialize(InitializeContext context)
    {
        _input = context.TextInput ?? throw new NotSupportedException("Platform text input is unavailable.");
        _font = new DynamicFont(context.Textures, face);
        _input.SetArea(24, 72, 592, 40);
        _input.Start();
    }

    public void Update(UpdateContext context)
    {
        var input = context.Input;
        foreach (var text in input.CommittedText) _name += text;
        if (_composition.Length == 0 && input.Composition is null && input.CommittedText.Count == 0 &&
            input.Keyboard.WasPressed(Key.Backspace) && _name.Length > 0)
            _name = _name[..StringInfo.ParseCombiningCharacters(_name)[^1]];
        if (input.Keyboard.WasPressed(Key.Escape) && _composition.Length == 0 && input.Composition is null)
            _input!.Stop();
        if (input.Keyboard.WasPressed(Key.Tab)) _input!.Start();
        _composition = input.Composition?.Text ?? "";
    }

    public void Render(RenderContext context)
    {
        // SDL positions IME candidates in logical window units; Canvas uses drawable pixels.
        var scale = MathF.Min(context.OutputSize.Width / (float)Width,
            context.OutputSize.Height / (float)Height);
        if (scale <= 0) return;

        _font!.Draw(context, "이름 입력 / Name entry", new Vector2(24, 20) * scale, 24, dpiScale: scale);
        context.Canvas.FillRectangle(new RectangleF(24 * scale, 72 * scale, 592 * scale, 40 * scale),
            new ColorRgba(0.15f, 0.15f, 0.2f));
        var preview = _composition.Length == 0 ? _name : $"{_name}[{_composition}]";
        _font.Draw(context, preview, new Vector2(32, 77) * scale, 24, dpiScale: scale);
        _font.Draw(context, "Tab: start editing. Escape: end editing, then close.", new Vector2(24, 136) * scale, 16, dpiScale: scale);
    }

    public void Shutdown(ShutdownContext context) => _font?.Dispose();
}
