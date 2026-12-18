namespace Veldrid.Windowing;

public readonly struct TextEditingEvent
{
    public string Text { get; }
    public int Start { get; }
    public int Length { get; }

    public TextEditingEvent(string text, int start, int length)
    {
        Text = text;
        Start = start;
        Length = length;
    }
}
