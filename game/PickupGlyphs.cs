using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace RicochetPost;

internal sealed partial class MatchView
{
    // Single-ink marks on a 20-unit grid. The caller owns the plate and any timer ring.
    private static void PickupGlyph(string id, Vector2 center, float radius, Color tint)
    {
        float u = radius / 10;
        Vector2 P(float x, float y) => center + new Vector2(x, y) * u;
        void Stroke(float x, float y, float endX, float endY, float width) =>
            DrawLineEx(P(x, y), P(endX, endY), width * u, tint);
        void Dot(float x, float y, float r) => DrawCircleV(P(x, y), r * u, tint);

        switch (id)
        {
            case "Ammo":
                Stroke(-8, -3, -2, 6, 3.5f);
                Dot(-2, 6, 1.75f);
                Stroke(-2, 6, 2, 0, 3.5f);
                Dot(5, -5, 3);
                break;
            case "Shield":
                DrawTriangle(P(-8, -5), P(8, -5), P(0, -9), tint);
                Stroke(-8, -1.5f, 8, -1.5f, 7);
                DrawTriangle(P(-8, 2), P(0, 10), P(8, 2), tint);
                break;
            case "Fork":
                Stroke(0, 9, 0, -9, 3.5f);
                Stroke(0, 4, -8, -4, 3.5f);
                Stroke(0, 4, 8, -4, 3.5f);
                break;
            case "Rime":
                for (int i = 0; i < 6; i++)
                {
                    var (y, x) = MathF.SinCos(MathF.PI * i / 3);
                    var ray = new Vector2(x, y);
                    DrawLineEx(center, center + radius * ray, 2.7f * u, tint);
                    Chevron(center + 4 * u * ray, -ray, 3.5f * u, tint);
                }
                break;
            case "Hound":
                DrawRing(center, 5 * u, 7.5f * u, 0, 360, 24, tint);
                Dot(0, 0, 2.5f);
                for (int d = -1; d <= 1; d += 2)
                {
                    Stroke(5 * d, 0, 10 * d, 0, 3);
                    Stroke(0, 5 * d, 0, 10 * d, 3);
                }
                break;
            case "Furnace":
                DrawCircleSector(P(0, 2), 7 * u, 0, 180, 16, tint);
                DrawTriangle(P(-7, 2), P(4, 2), P(-2, -10), tint);
                DrawTriangle(P(0, 2), P(7, 2), P(6, -5), tint);
                break;
            case "Spray":
                for (int d = -1; d <= 1; d++)
                {
                    int x = d == 0 ? 7 : 2;
                    Stroke(x - 9, d * 6, x, d * 6, 3);
                    Dot(x, d * 6, 2);
                }
                break;
            case "Drill":
                Stroke(-7, -4, 7, -7, 3.5f);
                Stroke(-5, 1, 5, -1, 3.5f);
                DrawTriangle(P(-4, 5), P(0, 10), P(4, 3), tint);
                break;
            case "Fuse":
                Dot(-2, 2, 6.5f);
                Stroke(-1, -3, 0, -6, 4);
                Stroke(0, -6, 5, -6, 2);
                Dot(5, -6, 2.5f);
                break;
            case "Cluster":
                Dot(0, -6.5f, 3);
                Dot(-7, -1, 2.7f);
                Dot(7, -1, 2.7f);
                Dot(-4, 6, 2.7f);
                Dot(4, 6, 2.7f);
                break;
            case "Relay":
                Chevron(P(-0.5f, 0), Vector2.UnitX, 6.5f * u, tint);
                Chevron(P(7.5f, 0), Vector2.UnitX, 6.5f * u, tint);
                break;
            case "Rush":
                DrawTriangle(P(-7, 1), P(3, 1), P(4, -10), tint);
                DrawTriangle(P(7, -1), P(-3, -1), P(-4, 10), tint);
                break;
            case "Patch":
                Stroke(-9, 0, 9, 0, 6);
                Stroke(0, -9, 0, 9, 6);
                break;
            case "Vest":
                Stroke(-5, -8, -5, 0, 4);
                Stroke(5, -8, 5, 0, 4);
                Stroke(-7, -0.5f, 7, -0.5f, 6);
                Stroke(-6, 6, 6, 6, 3.5f);
                break;
            case "Veil":
                DrawCircleSector(P(0, -2), 7 * u, 180, 360, 16, tint);
                for (int d = -1; d <= 1; d++) Stroke(5.5f * d, -2, 5.5f * d, 8, 3);
                Stroke(-7, 3, 7, 3, 3);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(id), id, "No pickup mark for this reward.");
        }
    }
}
