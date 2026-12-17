using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
using static RicochetPost.Sheets;

namespace RicochetPost;

public readonly record struct Couch(int FirstPad, int SecondPad)
{
    public static Couch Detect()
    {
        int first = -1;
        for (int i = 0; i < 4; i++)
        {
            if (!IsGamepadAvailable(i)) continue;
            if (first >= 0) return new(first, i);
            first = i;
        }
        // Keep the mouse available to P1 when there is only one controller.
        return new(-1, first);
    }

    public bool Pressed(GamepadButton button) =>
        (FirstPad >= 0 && IsGamepadButtonPressed(FirstPad, button)) ||
        (SecondPad >= 0 && IsGamepadButtonPressed(SecondPad, button));

    public Controls Read(Player player, Phase phase, Vector2 mouseWorld)
    {
        var keys = player.Seat;
        int slot = keys == Seat.One ? FirstPad : SecondPad;
        var pad = Pad.Standard;
        bool Held(GamepadButton button) => slot >= 0 && IsGamepadButtonDown(slot, button);
        float Axis(GamepadAxis axis) => slot >= 0 ? GetGamepadAxisMovement(slot, axis) : 0;

        float move = Axis(GamepadAxis.LeftX);
        if (Math.Abs(move) < pad.DeadZone) move = 0;
        if (IsKeyDown(keys.Left) || Held(GamepadButton.LeftFaceLeft)) move = -1;
        if (IsKeyDown(keys.Right) || Held(GamepadButton.LeftFaceRight)) move = 1;
        bool menu = phase is Phase.Select or Phase.Won;
        bool fire = IsKeyDown(keys.Fire) || Held(pad.Fire) || Held(pad.Trigger)
            || Axis(GamepadAxis.RightTrigger) > 0.5f || (menu && Held(pad.Jump));
        bool jump = IsKeyDown(keys.Jump) || (!menu && (Held(pad.Jump) || Held(pad.AltJump)));
        bool dash = !menu && (IsKeyDown(keys.Dash) || Held(pad.Dash) ||
            (keys.Mouse && IsMouseButtonDown(MouseButton.Right)));
        Vector2 aim = new(Axis(GamepadAxis.RightX), Axis(GamepadAxis.RightY));
        if (aim.LengthSquared() < pad.DeadZone * pad.DeadZone) aim = Vector2.Zero;
        if (IsKeyDown(keys.Up) || Held(GamepadButton.LeftFaceUp)) aim = new(move, -1);
        if (IsKeyDown(keys.Down) || Held(GamepadButton.LeftFaceDown)) aim = new(move, 1);
        if (!menu && keys.Mouse && IsMouseButtonDown(MouseButton.Left))
        {
            fire = true;
            aim = mouseWorld - player.Muzzle;
        }
        return new(move, aim, jump, fire, Held(pad.Back), dash);
    }
}
