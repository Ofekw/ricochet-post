using System.Runtime.InteropServices.JavaScript;
using static RicochetPost.Sheets;

namespace RicochetPost;

internal static partial class Program
{
    [JSImport("run", "game")]
    private static partial void Run(int width, int height,
        [JSMarshalAs<JSType.Function<JSType.Number, JSType.Boolean, JSType.Boolean, JSType.Boolean>>]
        Func<double, bool, bool, bool> frame,
        [JSMarshalAs<JSType.Function>] Action samplePlay);

    [JSImport("fullscreen", "game")]
    private static partial void Fullscreen(bool enabled);

    [JSImport("capture", "game")]
    private static partial void Capture();

    public static void Main()
    {
        var arena = Arena.CreateOriginal();
        var bank = JazzBank.CreateOriginal();
        var menu = new GameMenu(arena);
        var input = new MatchInput(menu);
        var audio = new MatchAudio(bank, menu);
        var view = new MatchView(arena, bank, menu);
        Run(Screen.Shared.Width, Screen.Shared.Height, (elapsed, focused, fullscreen) =>
        {
            float dt = Math.Min((float)elapsed, 0.1f);
            menu.Fullscreen = fullscreen;
            var couch = input.Update(dt, focused);
            if (menu.Muted != audio.Muted) audio.Muted = menu.Muted;
            if (menu.Fullscreen != fullscreen) Fullscreen(menu.Fullscreen);
            view.Draw(dt, couch, audio);
            if (input.Capture) Capture();
            return menu.Page == MenuPage.Play;
        }, input.SamplePlay);
    }
}
