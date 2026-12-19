using Raylib_cs;
using static Raylib_cs.Raylib;
using static RicochetPost.Sheets;

namespace RicochetPost;

internal sealed partial class StageView
{
    private void PaintYard()
    {
        // The shell is made of full cells, unlike the clipped stone in an installed map.
        // Paper the whole atlas once; only surviving wall spans are ever drawn.
        Array.Fill(hasStone, true);
        int width = ScreenSize.Width, height = ScreenSize.Height;
        var wood = new Color(77, 48, 72);
        var rim = new Color(119, 73, 84);
        var recess = new Color(34, 24, 49);
        var tray = new Color(53, 35, 59);
        var kraft = new Color(173, 107, 87);
        var random = new Random(82);
        DrawRectangle(0, 0, width, height, Ink);
        for (int y = 0; y < height; y += 40)
        for (int x = 0; x < width; x += 80)
        {
            DrawRectangle(x + 2, y, 76, 37, wood);
            DrawRectangle(x + 2, y, 76, 3, rim);
            DrawRectangle(x + 5, y + 5, 70, 25, recess);
            DrawRectangle(x + 8, y + 12, 64, 16, tray);
            // Uneven stacks of outgoing mail in the sorting pigeonholes.
            int count = random.Next(5);
            for (int i = 0; i < count; i++)
            {
                int left = x + random.Next(8, 21);
                int top = y + 25 - 5 * i;
                DrawRectangle(left, top, random.Next(35, 52), 4, i == count - 1 ? kraft : rim);
                DrawRectangle(left + 9, top, 5, 4, wood);
            }
            DrawRectangle(x + 5, y + 30, 70, 2, rim);
            DrawRectangle(x + 28, y + 30, 24, 8, recess);
            DrawRectangle(x + 30, y + 30, 20, 4, kraft);
        }

        // New walkable edges and buried steel use the same cut strip as the stone atlas.
        int trim = height + TrimHeight;
        for (int row = 0; row < TerrainGrid.Rows; row++)
        for (int band = 0; band < Lip; band++)
            DrawRectangle(0, trim + row * Lip + band, width, 1, Facing(band * FacingDepth / Lip));
        foreach (var ledge in Landing.All)
        {
            int y = trim + ledge.Y / TerrainGrid.Cell * Lip;
            DrawRectangle(ledge.X, y, ledge.Width, 1, Ink);
            DrawRectangle(ledge.X, y + 1, ledge.Width, 2, tray);
        }
    }
}
