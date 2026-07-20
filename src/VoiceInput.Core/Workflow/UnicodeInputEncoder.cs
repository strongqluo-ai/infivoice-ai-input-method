namespace VoiceInput.Core.Workflow;

public readonly record struct UnicodeKeyStroke(ushort Utf16CodeUnit, bool IsKeyUp, ushort VirtualKey = 0);

public static class UnicodeInputEncoder
{
    public static IReadOnlyList<UnicodeKeyStroke> Encode(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var strokes = new List<UnicodeKeyStroke>(text.Length * 2);
        for (var index = 0; index < text.Length; index++)
        {
            var codeUnit = text[index];
            if (codeUnit == '\r' && index + 1 < text.Length && text[index + 1] == '\n') continue;
            if (codeUnit == '\r' || codeUnit == '\n')
            {
                const ushort enter = 0x0D;
                strokes.Add(new UnicodeKeyStroke(0, IsKeyUp: false, enter));
                strokes.Add(new UnicodeKeyStroke(0, IsKeyUp: true, enter));
            }
            else
            {
                strokes.Add(new UnicodeKeyStroke(codeUnit, IsKeyUp: false));
                strokes.Add(new UnicodeKeyStroke(codeUnit, IsKeyUp: true));
            }
        }

        return strokes;
    }
}
