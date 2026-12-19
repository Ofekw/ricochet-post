using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
using static RicochetPost.Sheets;

namespace RicochetPost;

[Flags]
public enum FireButton { None = 0, KeyOne = 1, KeyTwo = 2, Mouse = 4 }

public readonly partial record struct SeatRow
{
    // Holding P2's dash while P1 aims up must not close the tab with Ctrl+W.
    internal KeyboardKey DashKey => OperatingSystem.IsBrowser() && Dash == KeyboardKey.RightControl
        ? KeyboardKey.Slash : Dash;
}

public readonly record struct Couch(int FirstPad, int SecondPad)
{
    public static Couch Detect(bool solo = false)
    {
        int first = -1;
        for (int i = 0; i < 4; i++)
        {
            if (!IsGamepadAvailable(i)) continue;
            if (solo) return new(i, -1);
            if (first >= 0) return new(first, i);
            first = i;
        }
        // Keep the mouse available to P1 when there is only one controller.
        return new(-1, first);
    }

    internal static bool Pressed(int slot, GamepadButton button) => slot >= 0 && IsGamepadButtonPressed(slot, button);
    public bool Pressed(GamepadButton button) => Pressed(FirstPad, button) || Pressed(SecondPad, button);

    public MenuKey? Direction()
    {
        var nav = Navigation.Couch;
        if (IsKeyDown(Seat.One.Up) || IsKeyDown(Seat.Two.Up)) return MenuKey.Up;
        if (IsKeyDown(Seat.One.Down) || IsKeyDown(Seat.Two.Down)) return MenuKey.Down;
        if (IsKeyDown(Seat.One.Left) || IsKeyDown(Seat.Two.Left)) return MenuKey.Left;
        if (IsKeyDown(Seat.One.Right) || IsKeyDown(Seat.Two.Right)) return MenuKey.Right;
        MenuKey? OnPad(int pad)
        {
            if (pad < 0) return null;
            float x = GetGamepadAxisMovement(pad, GamepadAxis.LeftX);
            float y = GetGamepadAxisMovement(pad, GamepadAxis.LeftY);
            if (IsGamepadButtonDown(pad, GamepadButton.LeftFaceUp) || y < -nav.Threshold) return MenuKey.Up;
            if (IsGamepadButtonDown(pad, GamepadButton.LeftFaceDown) || y > nav.Threshold) return MenuKey.Down;
            if (IsGamepadButtonDown(pad, GamepadButton.LeftFaceLeft) || x < -nav.Threshold) return MenuKey.Left;
            if (IsGamepadButtonDown(pad, GamepadButton.LeftFaceRight) || x > nav.Threshold) return MenuKey.Right;
            return null;
        }
        return OnPad(FirstPad) ?? OnPad(SecondPad);
    }

    internal static FireButton FireKeys(bool one, bool two) =>
        (one ? FireButton.KeyOne : 0) | (two ? FireButton.KeyTwo : 0);

    public static FireButton FireDown() =>
        FireKeys(IsKeyDown(Seat.One.Fire), IsKeyDown(Seat.Two.Fire)) |
        (IsMouseButtonDown(MouseButton.Left) ? FireButton.Mouse : 0);

    public Controls Read(Player player, Phase phase, Vector2 mouseWorld, FireButton buttons, bool solo = false)
    {
        var keys = player.Seat;
        int slot = keys == Seat.One ? FirstPad : SecondPad;
        var pad = Pad.Standard;
        bool Held(GamepadButton button) => slot >= 0 && IsGamepadButtonDown(slot, button);
        bool Tap(GamepadButton button) => Pressed(slot, button);
        float Axis(GamepadAxis axis) => slot >= 0 ? GetGamepadAxisMovement(slot, axis) : 0;

        float move = Axis(GamepadAxis.LeftX);
        if (Math.Abs(move) < pad.DeadZone) move = 0;
        if (IsKeyDown(keys.Left) || Held(GamepadButton.LeftFaceLeft)) move = -1;
        if (IsKeyDown(keys.Right) || Held(GamepadButton.LeftFaceRight)) move = 1;
        if (phase == Phase.Select)
        {
            if (solo && IsKeyDown(Seat.Two.Left)) move = -1;
            if (solo && IsKeyDown(Seat.Two.Right)) move = 1;
            bool ready = IsKeyPressed(keys.Fire) || (solo && IsKeyPressed(Seat.Two.Fire))
                || Tap(pad.Jump) || Tap(pad.Fire) || Tap(pad.Trigger);
            return new(move, Fire: ready, Back: Tap(pad.Back) || IsKeyPressed(keys.Jump));
        }
        bool fire = (buttons & (keys == Seat.One ? FireButton.KeyOne : FireButton.KeyTwo)) != 0
            || Held(pad.Fire) || Held(pad.Trigger)
            || Axis(GamepadAxis.RightTrigger) > 0.5f;
        bool jump = IsKeyDown(keys.Jump) || Held(pad.Jump) || Held(pad.AltJump);
        bool dash = IsKeyDown(keys.DashKey) || Held(pad.Dash) || (keys.Mouse && IsMouseButtonDown(MouseButton.Right));
        Vector2 aim = new(Axis(GamepadAxis.RightX), Axis(GamepadAxis.RightY));
        if (aim.LengthSquared() < pad.DeadZone * pad.DeadZone) aim = Vector2.Zero;
        if (IsKeyDown(keys.Up) || Held(GamepadButton.LeftFaceUp)) aim = new(move, -1);
        if (IsKeyDown(keys.Down) || Held(GamepadButton.LeftFaceDown)) aim = new(move, 1);
        if (keys.Mouse && (buttons & FireButton.Mouse) != 0)
        {
            fire = true;
            aim = mouseWorld - player.Muzzle;
        }
        return new(move, aim, jump, fire, Held(pad.Back), dash);
    }
}

public sealed class MenuInput
{
    private static readonly MenuKey[] prompts = Enum.GetValues<MenuKey>();
    private MenuKey? held;
    private double repeatAt;

    public static bool Point(GameMenu menu, Vector2 point, bool click)
    {
        bool Inside(Rectangle area) => point.X >= area.X && point.X < area.X + area.Width
            && point.Y >= area.Y && point.Y < area.Y + area.Height;
        if (menu.Items.Count == 0) return false;
        bool wheelOpen = menu.Page == MenuPage.Rules && menu.Selected.Dial == Dial.Loadout;
        // The path from the loadout row to the wheel can cross other rules.
        if (wheelOpen && !click) return false;
        if (click)
        {
            if (wheelOpen)
            {
                int selected = (int)menu.Settings[Dial.Loadout];
                for (int i = 0; i < MenuLayout.LoadoutCount; i++)
                {
                    var (choice, at, radius) = MenuLayout.LoadoutMark(selected, i);
                    if (Vector2.DistanceSquared(point, at) > radius * radius) continue;
                    menu.SelectLoadout(choice);
                    return true;
                }
            }
            for (int d = -1; d <= 1; d += 2)
            {
                var (bounds, target) = MenuLayout.ScrollButton(menu, d > 0);
                if (!Inside(bounds)) continue;
                menu.Focus(target, click: true);
                return true;
            }
            foreach (var key in prompts)
            {
                if (!Inside(MenuLayout.Prompt(menu, key))) continue;
                menu.Navigate(key, fire: FireButton.Mouse);
                return true;
            }
        }
        for (int i = 0; i < menu.Items.Count; i++)
        {
            var row = MenuLayout.Row(menu, i);
            bool postcard = click && menu.Page == MenuPage.Home && menu.Items[i].Choice == Choice.Layout
                && Inside(MenuLayout.Postcard);
            if (!postcard && !Inside(row)) continue;
            menu.Focus(i);
            if (!click) return false;
            var action = menu.Selected.Adjustable && Inside(MenuLayout.Arrow(menu, row, false)) ? MenuKey.Left
                : menu.Selected.Adjustable && Inside(MenuLayout.Arrow(menu, row, true)) ? MenuKey.Right
                : MenuKey.Accept;
            if (menu.Page == MenuPage.Rules && action == MenuKey.Accept) return true;
            menu.Navigate(action, fire: FireButton.Mouse);
            return true;
        }
        return false;
    }

    public void Read(GameMenu menu, Couch couch)
    {
        var nav = Navigation.Couch;
        var pad = Pad.Standard;
        bool backOne = Couch.Pressed(couch.FirstPad, pad.Back) || IsMouseButtonPressed(MouseButton.Right);
        bool backTwo = Couch.Pressed(couch.SecondPad, pad.Back);
        if (IsKeyPressed(Hotkey.Shared.Pause) || IsKeyPressed(Hotkey.Shared.Lobby) || backOne || backTwo
            || (menu.Page == MenuPage.Pause && couch.Pressed(pad.Start)))
        {
            menu.Navigate(MenuKey.Back, new(Dash: backOne), new(Dash: backTwo));
            return;
        }
        var fire = Couch.FireKeys(IsKeyPressed(Seat.One.Fire), IsKeyPressed(Seat.Two.Fire));
        var one = new Controls(Jump: Couch.Pressed(couch.FirstPad, pad.Jump));
        var two = new Controls(Jump: Couch.Pressed(couch.SecondPad, pad.Jump));
        if (fire != 0 || one.Jump || two.Jump)
        {
            menu.Navigate(MenuKey.Accept, one, two, fire);
            return;
        }
        if (IsKeyPressed(nav.Shuffle) || couch.Pressed(nav.PadShuffle))
        {
            if (menu.SecondaryKey is { } secondary) menu.Navigate(secondary);
            return;
        }
        if (menu.Page == MenuPage.Map)
        {
            for (int ch = GetCharPressed(); ch > 0; ch = GetCharPressed())
                if (ch is >= '0' and <= '9') menu.TypeDigit(ch - '0');
        }

        bool click = IsMouseButtonPressed(MouseButton.Left);
        if (click || GetMouseDelta() != Vector2.Zero)
        {
            var mouse = StageView.MouseWorld(GetMousePosition(), MatchView.Viewport) - Arena.Origin;
            if (Point(menu, mouse, click)) return;
        }
        float wheel = GetMouseWheelMove();
        if (wheel != 0) menu.Navigate(wheel > 0 ? MenuKey.Up : MenuKey.Down);
        var direction = couch.Direction();
        if (direction is { } keyDown && (direction != held || GetTime() >= repeatAt))
        {
            menu.Navigate(keyDown);
            repeatAt = GetTime() + (direction == held ? nav.Repeat : nav.InitialDelay);
        }
        held = direction;
    }
}
