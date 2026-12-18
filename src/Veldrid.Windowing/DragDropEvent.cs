namespace Veldrid.Windowing;

public readonly struct DragDropEvent
{
    public string File { get; }

    public DragDropEvent(string file)
    {
        File = file;
    }
}
