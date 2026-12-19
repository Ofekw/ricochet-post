using System.Numerics;
using System.Runtime.InteropServices.JavaScript;

namespace Raylib_cs;

public enum KeyboardKey
{
    A, B, C, D, E, F, G, H, I, J, K, L, M, N, O, P, Q, R, S, T, U, V, W, X, Y, Z,
    Left, Right, Up, Down, Space, Enter, LeftShift, RightShift, RightControl, Slash, Escape, Backspace, F8, F11
}

// The browser's standard gamepad layout, including the digital views of the triggers.
public enum GamepadButton
{
    RightFaceDown, RightFaceRight, RightFaceLeft, RightFaceUp, LeftTrigger1, RightTrigger1,
    LeftTrigger2, RightTrigger2, MiddleRight = 9, LeftFaceUp = 12, LeftFaceDown, LeftFaceLeft, LeftFaceRight
}

internal enum GamepadAxis { LeftX, LeftY, RightX, RightY, RightTrigger }
internal enum MouseButton { Left = 1, Right = 2 }

internal static partial class Raylib
{
    [JSImport("input.key", "game")]
    private static partial bool Key(string name, bool pressed);
    public static bool IsKeyDown(KeyboardKey key) => Key(key.ToString(), false);
    public static bool IsKeyPressed(KeyboardKey key) => Key(key.ToString(), true);

    [JSImport("input.character", "game")]
    public static partial int GetCharPressed();

    [JSImport("input.button", "game")]
    private static partial bool Button(int mask, bool pressed);
    public static bool IsMouseButtonDown(MouseButton button) => Button((int)button, false);
    public static bool IsMouseButtonPressed(MouseButton button) => Button((int)button, true);

    [JSImport("input.pointer", "game")]
    private static partial float Pointer(int axis, bool delta);
    public static Vector2 GetMousePosition() => new(Pointer(0, false), Pointer(1, false));
    public static Vector2 GetMouseDelta() => new(Pointer(0, true), Pointer(1, true));

    [JSImport("input.wheel", "game")]
    public static partial float GetMouseWheelMove();

    [JSImport("input.time", "game")]
    public static partial double GetTime();

    [JSImport("input.pad", "game")]
    public static partial bool IsGamepadAvailable(int index);
    [JSImport("input.padButton", "game")]
    private static partial bool PadButton(int index, int button, bool pressed);
    public static bool IsGamepadButtonDown(int index, GamepadButton button) => PadButton(index, (int)button, false);
    public static bool IsGamepadButtonPressed(int index, GamepadButton button) => PadButton(index, (int)button, true);

    [JSImport("input.axis", "game")]
    private static partial float Axis(int index, int axis);
    public static float GetGamepadAxisMovement(int index, GamepadAxis axis) => Axis(index, (int)axis);
}
