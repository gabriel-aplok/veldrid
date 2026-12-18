using System.Numerics;

namespace Veldrid.Windowing;

public readonly struct MouseState
{
    public int X { get; }
    public int Y { get; }
    public Vector2 Position => new Vector2(X, Y);

    private readonly bool _button0;
    private readonly bool _button1;
    private readonly bool _button2;
    private readonly bool _button3;
    private readonly bool _button4;
    private readonly bool _button5;
    private readonly bool _button6;
    private readonly bool _button7;
    private readonly bool _button8;
    private readonly bool _button9;
    private readonly bool _button10;
    private readonly bool _button11;
    private readonly bool _button12;

    internal MouseState(int x, int y, bool[] buttons)
    {
        X = x;
        Y = y;
        _button0 = buttons[0];
        _button1 = buttons[1];
        _button2 = buttons[2];
        _button3 = buttons[3];
        _button4 = buttons[4];
        _button5 = buttons[5];
        _button6 = buttons[6];
        _button7 = buttons[7];
        _button8 = buttons[8];
        _button9 = buttons[9];
        _button10 = buttons[10];
        _button11 = buttons[11];
        _button12 = buttons[12];
    }

    public bool IsButtonDown(MouseButton button)
    {
        return (uint)button switch
        {
            0 => _button0,
            1 => _button1,
            2 => _button2,
            3 => _button3,
            4 => _button4,
            5 => _button5,
            6 => _button6,
            7 => _button7,
            8 => _button8,
            9 => _button9,
            10 => _button10,
            11 => _button11,
            12 => _button12,
            _ => false
        };
    }
}
