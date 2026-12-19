using static Raylib_cs.Raylib;
using static RicochetPost.Sheets;

namespace RicochetPost;

internal sealed class MatchInput(GameMenu menu)
{
    private readonly MenuInput navigation = new();
    public bool Capture { get; private set; }

    public Couch Update(float dt, bool focused)
    {
        var game = menu.Match;
        var keys = Hotkey.Shared;
        bool solo = game.Opponent != null && menu.Page is MenuPage.Play or MenuPage.Fighters or MenuPage.Pause;
        var couch = Couch.Detect(solo);
        if (!focused) menu.Pause();
        else
        {
            var buttons = menu.FilterFire(Couch.FireDown());
            if (IsKeyPressed(keys.Fullscreen)) menu.Fullscreen = !menu.Fullscreen;
            if (IsKeyPressed(keys.Mute)) menu.Muted = !menu.Muted;
            if (menu.Items.Count > 0)
            {
                navigation.Read(menu, couch);
            }
            else if (IsKeyPressed(keys.Pause) || (menu.Page == MenuPage.Play && couch.Pressed(Pad.Standard.Start))
                || (menu.Page == MenuPage.Fighters && (IsKeyPressed(keys.Lobby) ||
                    (couch.Pressed(Pad.Standard.Back) && !game.One.Ready && (solo || !game.Two.Ready)))))
            {
                menu.Navigate(MenuKey.Back);
            }
            else
            {
                var mouse = StageView.MouseWorld(GetMousePosition(), MatchView.Viewport);
                var first = couch.Read(game.One, game.Phase, mouse, buttons, solo);
                var second = solo ? default : couch.Read(game.Two, game.Phase, mouse, buttons);
                if (menu.Page == MenuPage.Fighters) menu.Tick(first, second);
                else menu.PlayFrame(dt, first, second);
            }
        }
        Capture = focused && menu.Page == MenuPage.Play && game.Phase == Phase.Fight && IsKeyPressed(keys.Capture);
        return couch;
    }
}
