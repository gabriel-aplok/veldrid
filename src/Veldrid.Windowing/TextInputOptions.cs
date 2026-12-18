namespace Veldrid.Windowing;

public sealed record TextInputOptions
{
    public TextInputType Type { get; init; } = TextInputType.Text;
    public bool Multiline { get; init; }
    public bool AutoCorrect { get; init; } = true;
    public int? MaxLength { get; init; }
    public string? Title { get; init; }
    public string? Placeholder { get; init; }
}
