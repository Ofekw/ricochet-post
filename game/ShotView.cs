using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
using static RicochetPost.Sheets;
using static RicochetPost.StageView;

namespace RicochetPost;

internal sealed partial class MatchView
{
    private readonly record struct Flight(Vector2 At, Vector2 Tail, Player Owner, int Banks, float Turned);
    private readonly record struct ContactStroke(Vector2 Back, Vector2 Heading, Color Tint);
    private Dictionary<Shot, Flight> flights = [], previousFlights = [];
    private readonly List<(Vector2 At, Vector2 Axis, Color Tint, float Born)> crossings = [];

    private ContactStroke Contact(Vector2 position, Player target, bool returned)
    {
        // Impact fires before removal, but after a parry has reversed the velocity and changed owner.
        for (int i = game.Shots.Count - 1; i >= 0; i--)
        {
            var shot = game.Shots[i];
            if (shot.Position != position || (shot.Owner == target) != returned) continue;
            if (returned && !shot.Returned) continue;
            var at = World(position);
            var stroke = default(ContactStroke);
            if (flights.TryGetValue(shot, out var last) && last.Banks == shot.Bounces && last.Owner != target)
            {
                var back = Arena.Delta(at, last.Tail);
                if (back.LengthSquared() > 96 * 96) back = Vector2.Normalize(back) * 96;
                stroke = new(back, Vector2.Zero, GetColor(last.Owner.Seat.Tint));
                if (shot.Wrapped) TrackCrossing(last.At, at, stroke.Tint);
            }
            if (!returned) return stroke;
            flights[shot] = new(at, at, target, shot.Bounces, shot.Age);
            var heading = shot.Velocity.LengthSquared() > 0 ? Vector2.Normalize(shot.Velocity) : Vector2.Zero;
            return stroke with { Heading = heading };
        }
        return default;
    }

    private static void ContactTail(Vector2 at, ContactStroke stroke, float t)
    {
        float fade = Math.Max(0, 1 - t / 0.65f);
        if (fade == 0) return;
        var start = at + stroke.Back * (0.5f + 0.5f * fade);
        var end = at;
        if (stroke.Heading != Vector2.Zero)
        {
            // Fold the old stripe alongside the outgoing one; meet at the actual turn.
            var offset = new Vector2(-stroke.Heading.Y, stroke.Heading.X) * 10;
            start += offset;
            end += offset + stroke.Heading * 8;
            DrawLineEx(end, at, 7, Fade(Gold, fade));
        }
        var middle = Vector2.Lerp(start, end, 0.38f);
        DrawLineEx(start, middle, 8, Fade(Ink, fade));
        DrawLineEx(start, middle, 5, Fade(stroke.Tint, fade * 0.75f));
        DrawLineEx(middle, end, 12, Fade(Ink, fade));
        DrawLineEx(middle, end, 8, Fade(stroke.Tint, MathF.Sqrt(fade)));
    }

    private static void Muzzle(Vector2 origin, Vector2 aim, Color tint, float kick)
    {
        var side = new Vector2(-aim.Y, aim.X);
        var at = origin + aim * 36;
        if (kick <= 0.28f)
        {
            DrawLineEx(at, at + aim * 13, 8, Ink);
            DrawLineEx(at, at + aim * 13, 4, tint);
            return;
        }
        float thrust = (kick - 0.28f) / 0.72f;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var ray = side * sign;
            var start = at + ray * 4;
            var end = at + ray * (9 + thrust * 12) + aim * (14 - thrust * 11);
            DrawLineEx(start, end, 8 * thrust, tint);
            DrawLineEx(start, Vector2.Lerp(start, end, 0.68f), 5 * thrust, Paper);
        }
    }

    private void ShotTrails()
    {
        (flights, previousFlights) = (previousFlights, flights);
        flights.Clear();
        Span<Vector2> copies = stackalloc Vector2[4];
        for (int i = 0; i < game.Shots.Count; i++)
        {
            var shot = game.Shots[i];
            var at = World(shot.Position);
            var tint = GetColor(shot.Owner.Seat.Tint);
            bool known = previousFlights.TryGetValue(shot, out var last);
            var from = known ? last.At : World(shot.Owner.Muzzle);
            if (shot.Wrapped) TrackCrossing(from, at, shot.Returned ? Gold : tint);

            // Start a fresh stroke on a turn; never draw back through the bank or the defender.
            bool turn = known ? last.Owner != shot.Owner || last.Banks != shot.Bounces
                : shot.Returned || shot.Bounces > 0;
            float turned = turn ? shot.Age : last.Turned;
            float length = Math.Min(shot.Velocity.Length() * Math.Min(0.084f, shot.Age - turned), 90);
            var axis = length > 0 ? Vector2.Normalize(shot.Velocity) : Vector2.Zero;
            flights[shot] = new(at, at - axis * length, shot.Owner, shot.Bounces, turned);
            if (length <= 10) continue;
            var side = new Vector2(-axis.Y, axis.X);
            foreach (var p in Copies(at, length + 12, copies))
            {
                var tail = p - axis * length;
                DrawTriangle(tail - axis * 8, p + side * 11, p - side * 11, Ink);
                if (shot.Returned)
                    DrawTriangle(tail - axis * 5, p + side * 10, p - side * 10, Gold);
                DrawTriangle(tail, p + side * 8, p - side * 8, tint);
                if (shot.Owner.Seat == Seat.Two)
                    DrawLineEx(tail, p, 2.5f, Ink);
            }
        }
        DrawCrossings();
    }

    private void TrackCrossing(Vector2 from, Vector2 to, Color tint)
    {
        var distance = Vector2.Abs(to - from);
        if (distance.X <= Size.Width / 2 && distance.Y <= Size.Height / 2) return;
        var travel = Arena.Delta(from, to);
        // Intersect the short, unwrapped segment with each edge, including corner crossings.
        if (distance.X > Size.Width / 2 && travel.X != 0)
        {
            float t = ((travel.X > 0 ? Size.Width : 0) - from.X) / travel.X;
            float y = (from.Y + t * travel.Y + Size.Height) % Size.Height;
            crossings.Add((new(0, y), Vector2.UnitX, tint, clock));
        }
        if (distance.Y > Size.Height / 2 && travel.Y != 0)
        {
            float t = ((travel.Y > 0 ? Size.Height : 0) - from.Y) / travel.Y;
            float x = (from.X + t * travel.X + Size.Width) % Size.Width;
            crossings.Add((new(x, 0), Vector2.UnitY, tint, clock));
        }
    }

    private void DrawCrossings()
    {
        const float duration = 0.17f;
        for (int i = crossings.Count - 1; i >= 0; i--)
        {
            var (at, axis, tint, born) = crossings[i];
            float t = (clock - born) / duration;
            if (t >= 1)
            {
                crossings.RemoveAt(i);
                continue;
            }
            var along = new Vector2(-axis.Y, axis.X);
            for (int edge = 0; edge <= 1; edge++)
            {
                var inward = edge == 0 ? axis : -axis;
                var center = at + axis * Arena.Size * edge + inward * 4;
                for (int d = -1; d <= 1; d += 2)
                {
                    var start = center + along * (d * (13 + t * 13));
                    var end = start + along * (d * 13) + inward * (16 * (1 - t));
                    DrawLineEx(start, end, 11, Fade(Ink, 1 - t));
                    DrawLineEx(start, end, 7, Fade(tint, 1 - t * t));
                }
            }
        }
    }

    private void ShotHeads()
    {
        Span<Vector2> copies = stackalloc Vector2[4];
        for (int i = 0; i < game.Shots.Count; i++)
        {
            var shot = game.Shots[i];
            var tint = GetColor(shot.Owner.Seat.Tint);
            var axis = shot.Velocity.LengthSquared() > 0 ? Vector2.Normalize(shot.Velocity) : shot.Owner.Aim;
            float size = 1 + (shot.Weapon.Radius - 5) * 0.045f;
            foreach (var at in Copies(World(shot.Position), 40, copies))
            {
                if (shot.Weapon.Id == Weapon.Bouncer.Id)
                    BankBall(at, shot.Weapon.Radius + 8, shot.Age * 10, tint, shot.Returned);
                else
                    AirMail(at, axis * size, tint, shot.Returned);
            }
        }
    }

    private static void AirMail(Vector2 at, Vector2 axis, Color tint, bool returned)
    {
        var side = new Vector2(-axis.Y, axis.X);
        var tip = at + axis * 23;
        var back = at - axis * 20;
        DrawTriangle(tip, back - side * 17, back + axis * 7, Ink);
        DrawTriangle(tip, back + axis * 7, back + side * 17, Ink);
        tip = at + axis * 14;
        back = at - axis * 14;
        DrawTriangle(tip, back - side * 11, back + axis * 4, returned ? Gold : Paper);
        DrawTriangle(tip, back + axis * 4, back + side * 11, tint);
        DrawLineEx(back + axis * 3, tip, 2, Ink);
        if (returned)
        {
            var fold = at - axis * 20;
            DrawLineEx(fold - side * 12, fold + axis * 5, 5, Gold);
            DrawLineEx(fold + side * 12, fold + axis * 5, 5, Gold);
        }
    }

    private static void BankBall(Vector2 at, float radius, float angle, Color tint, bool returned)
    {
        var stripe = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
        DrawCircleV(at, radius + 3, Ink);
        DrawCircleV(at, radius, tint);
        DrawLineEx(at - stripe, at + stripe, 6, Ink);
        DrawCircleV(at, radius * 0.42f, returned ? Gold : Paper);
        if (returned) DrawRing(at, radius, radius + 3, 0, 360, 24, Gold);
    }
}
