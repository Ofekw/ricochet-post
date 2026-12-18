using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
using static RicochetPost.Sheets;
using static RicochetPost.StageView;

namespace RicochetPost;

internal sealed partial class MatchView
{
    private readonly record struct Flight(Vector2 At, Vector2 Tail, Player Owner, int Banks, float Turned, bool Recalling);
    private readonly record struct ContactStroke(Vector2 Back, Vector2 Heading, Color Tint);
    private Dictionary<Shot, Flight> flights = [], previousFlights = [];
    private (int One, int Two) fuseSide;
    private readonly List<(Vector2 At, Vector2 Axis, Color Tint, float Born)> crossings = [];

    private float BlastRadius(Vector2 position, Player owner)
    {
        // A detonating charge emits Chip at its center just before it leaves the shot list.
        for (int i = game.Shots.Count - 1; i >= 0; i--)
        {
            var shot = game.Shots[i];
            if (shot.Armed && shot.Owner == owner && shot.Position == position && shot.Age >= Shot.FuseDelay)
                return shot.Weapon.Crater;
        }
        return 0;
    }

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
            if (flights.TryGetValue(shot, out var last) && last.Banks == shot.Bounces && last.Owner != target
                && (returned || last.Recalling == shot.Recalling))
            {
                var back = Arena.Delta(at, last.Tail);
                if (back.LengthSquared() > 96 * 96) back = Vector2.Normalize(back) * 96;
                stroke = new(back, Vector2.Zero, GetColor(last.Owner.Seat.Tint));
                if (shot.Wrapped) TrackCrossing(last.At, at, stroke.Tint);
            }
            if (!returned) return stroke;
            flights[shot] = new(at, at, target, shot.Bounces, shot.Age, shot.Recalling);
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

    private void ContactLanes()
    {
        static bool Near(Player player, Shot shot) => (player.HitTime > 0 || player.Dashing)
            && Arena.Delta(player.Position, shot.Position).LengthSquared() < 88 * 88;

        Span<Vector2> copies = stackalloc Vector2[4];
        foreach (var (shot, flight) in flights)
        {
            if (shot.Weapon.Id != nameof(Weapon.Blaster) || (!Near(game.One, shot) && !Near(game.Two, shot))) continue;
            var back = flight.Tail - flight.At;
            float length = back.Length();
            if (length == 0) continue;
            // Only the unturned, straight first leg leads all the way back to the muzzle.
            float reach = !shot.Returned && shot.Bounces == 0 && shot.Weapon.Gravity == 0
                ? length + Shot.StartOffset(shot.Weapon) : length;
            back *= Math.Min(reach, 44) / length;
            foreach (var at in Copies(flight.At, 56, copies))
            {
                DrawLineEx(at + back, at, 13, Ink);
                DrawLineEx(at + back, at, 8, GetColor(shot.Owner.Seat.Tint));
            }
        }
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

    private Vector2 FiringAim(Player player)
    {
        // Aim unlocks the tick after auto-fire. Keep the muzzle flash on the released Pin.
        if (player.Flash > 0 && player.Charge == 0 && !player.Dashing)
            foreach (var shot in flights.Keys)
                if (shot.Owner == player && shot.Weapon.Id == nameof(Weapon.Pin)
                    && !shot.Returned && shot.Bounces == 0 && shot.Age <= Size.Flash)
                    return Vector2.Normalize(shot.Velocity);
        return player.Aim;
    }

    private static void PinSight(Vector2 origin, Vector2 aim, Color tint, float charge)
    {
        var side = new Vector2(-aim.Y, aim.X);
        var root = origin + aim * 35;
        bool locked = charge >= Player.PinLock;
        var end = root + aim * (locked ? 64 : 35);
        DrawLineEx(root, end, 10, Ink);
        DrawLineEx(root, end, locked ? 6 : 4, locked ? Paper : tint);
        var latch = root + aim * 14;
        if (locked)
        {
            // The split sight snaps shut when aim freezes. The second bar runs up to release.
            float finish = (charge - Player.PinLock) / (1 - Player.PinLock);
            PinBar(latch, side * 15, tint);
            PinBar(latch + aim * (13 + 35 * finish), side * 15, tint);
        }
        else
        {
            var gap = side * (19 - 11 * charge / Player.PinLock);
            PinBar(latch - gap, side * 7, tint);
            PinBar(latch + gap, side * 7, tint);
        }
    }

    private static void PinBar(Vector2 at, Vector2 span, Color tint)
    {
        DrawLineEx(at - span, at + span, 11, Ink);
        DrawLineEx(at - span * 0.82f, at + span * 0.82f, 6, tint);
    }

    private void ShotTrails()
    {
        fuseSide = default;
        (flights, previousFlights) = (previousFlights, flights);
        flights.Clear();
        Span<Vector2> copies = stackalloc Vector2[4];
        for (int i = 0; i < game.Shots.Count; i++)
        {
            var shot = game.Shots[i];
            var at = World(shot.Position);
            var tint = GetColor(shot.Owner.Seat.Tint);
            bool known = previousFlights.TryGetValue(shot, out var last);
            // Fragments inherit the shell's wrap history, but start at the split, not the muzzle.
            if (shot.Wrapped && (known || !shot.Fragment))
                TrackCrossing(known ? last.At : World(shot.Owner.Muzzle), at, shot.Returned ? Gold : tint);
            if (shot.Armed)
            {
                FuseFootprint(shot, at, tint, copies);
                flights[shot] = new(at, at, shot.Owner, shot.Bounces, 0, false);
                continue;
            }

            // A Hook can turn in open air without a bank or a change of owner.
            bool turn = known ? last.Owner != shot.Owner || last.Banks != shot.Bounces || last.Recalling != shot.Recalling
                : shot.Returned || shot.Bounces > 0 || shot.Recalling;
            float turned = turn ? shot.Age : last.Turned;
            float scale = shot.Fragment ? 0.4f : shot.Weapon.Id is nameof(Weapon.Fork) or nameof(Weapon.Spray) ? 0.6f : 1;
            float length = Math.Min(shot.Velocity.Length() * Math.Min(0.084f * scale, shot.Age - turned), 90 * scale);
            var axis = length > 0 ? Vector2.Normalize(shot.Velocity) : Vector2.Zero;
            flights[shot] = new(at, at - axis * length, shot.Owner, shot.Bounces, turned, shot.Recalling);
            if (length <= 10) continue;
            // Keep the cut between the two vanes visible on a short shard wake.
            var side = new Vector2(-axis.Y, axis.X) * (shot.Powered && shot.Fragment ? 0.55f : scale);
            foreach (var p in Copies(at, length + 12, copies))
            {
                var tail = p - axis * length;
                if (shot.Powered)
                {
                    // A stolen round keeps its fork, but both vanes change hands with the shaft.
                    var fold = Vector2.Lerp(tail, p, 0.28f);
                    DrawTriangle(tail + side * 19, p + side * 9, fold, Ink);
                    DrawTriangle(tail - side * 19, fold, p - side * 9, Ink);
                    var seam = Vector2.Lerp(tail, p, 0.42f);
                    DrawTriangle(tail + side * 15, p + side * 5, seam, tint);
                    DrawTriangle(tail - side * 15, seam, p - side * 5, tint);
                }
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

    private void FuseFootprint(Shot shot, Vector2 at, Color tint, Span<Vector2> copies)
    {
        // The blast tests the fighter's center, not the hole or the sprite's feet.
        float reach = shot.Weapon.Crater + Motion.Arena.Radius;
        var target = shot.Owner == game.One ? game.Two : game.One;
        var gap = Arena.Delta(shot.Position, target.Position);
        float distance = gap.Length();
        bool inside = distance <= reach && !arena.Ground.CrossesSteel(shot.Position, gap, 0);
        // Only offer a fresh dash in contact, with room for its first horizontal step.
        if (inside && distance <= shot.Weapon.Radius + Motion.Arena.Radius
            && target.DashCooldown == 0 && !target.Previous.Dash && Math.Abs(gap.X) >= target.DashRules.Speed * Duel.Step)
        {
            if (target == game.One) fuseSide.One = -Math.Sign(gap.X);
            else fuseSide.Two = -Math.Sign(gap.X);
        }
        bool onSteel = arena.Ground.CrossesSteel(shot.Position, Vector2.UnitY * 34, 0);
        var centers = Copies(at, reach + 8, copies);
        for (int i = 0; i < 8; i++)
        {
            var (y, x) = MathF.SinCos(i * MathF.Tau / 8);
            var offset = new Vector2(x, y) * reach;
            if (arena.Ground.CrossesSteel(shot.Position, offset, 0)) continue;
            var tangent = new Vector2(-y, x) * (i % 2 == 0 ? 14 : 8) * (inside ? 1 : 0.7f);
            foreach (var center in centers)
            {
                var stop = center + offset;
                DrawLineEx(stop - tangent, stop + tangent, 9, Ink);
                DrawLineEx(stop - tangent * 0.85f, stop + tangent * 0.85f, 5, inside ? Paper : tint);
            }
        }
        foreach (var center in centers)
        {
            var foot = center + Vector2.UnitY * (onSteel ? 3 : 33);
            var half = Vector2.UnitX * (onSteel ? 39 : 26);
            DrawLineEx(center, foot, 11, Ink);
            DrawLineEx(center, foot, 5, tint);
            DrawLineEx(foot - half, foot + half, 10, Ink);
            DrawLineEx(foot - half * 0.9f, foot + half * 0.9f, 5, tint);
        }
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
            MarkCrossing(new(0, y), Vector2.UnitX, tint);
        }
        if (distance.Y > Size.Height / 2 && travel.Y != 0)
        {
            float t = ((travel.Y > 0 ? Size.Height : 0) - from.Y) / travel.Y;
            float x = (from.X + t * travel.X + Size.Width) % Size.Width;
            MarkCrossing(new(x, 0), Vector2.UnitY, tint);
        }
    }

    private void MarkCrossing(Vector2 at, Vector2 axis, Color tint)
    {
        // A tight fan reads as one passage; three pairs of overlapping cuts hide the heads.
        for (int i = crossings.Count - 1; i >= 0; i--)
        {
            var prior = crossings[i];
            if (clock - prior.Born > 0.05f) break;
            if (prior.Axis == axis && prior.Tint.Equals(tint) && Vector2.DistanceSquared(prior.At, at) < 56 * 56)
                return;
        }
        crossings.Add((at, axis, tint, clock));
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
            foreach (var at in Copies(World(shot.Position), 40, copies))
                ShotHead(shot, at, axis, tint);
        }
    }

    private static void ShotHead(Shot shot, Vector2 at, Vector2 axis, Color tint)
    {
        var side = new Vector2(-axis.Y, axis.X);
        var light = shot.Returned ? Gold : Paper;
        switch (shot.Weapon.Id)
        {
            case nameof(Weapon.Bouncer):
                BankBall(at, shot.Weapon.Radius + 8, shot.Age * 10, tint, shot.Returned);
                break;
            case nameof(Weapon.Fork):
                DrawTriangle(at + axis * 17, at - axis * 13 - side * 12, at - axis * 13 + side * 12, Ink);
                DrawTriangle(at + axis * 10, at - axis * 9 - side * 7, at - axis * 9 + side * 7, tint);
                DrawLineEx(at - axis * 9, at + axis * 4, 4, light);
                break;
            case nameof(Weapon.Rime):
                Crystal(at, axis * 24, side * 12, tint, light);
                Crystal(at, side * 21, -axis * 10, tint, light);
                break;
            case nameof(Weapon.Hound):
                DrawTriangle(at + axis * 25, at - axis * 22 - side * 19, at - axis * 22 + side * 19, Ink);
                DrawTriangle(at + axis * 18, at - axis * 18 - side * 13, at - axis * 18 + side * 13, tint);
                float eye = shot.Powered ? 8 : 10;
                DrawCircleV(at - axis * 2, eye + 3, Ink);
                DrawCircleV(at - axis * 2, eye, light);
                DrawCircleV(at + axis * 2, eye / 2, Ink);
                break;
            case nameof(Weapon.Furnace):
                Jet(at, axis, side, shot.Age, tint, light);
                break;
            case nameof(Weapon.Spray):
                DrawLineEx(at - axis * 12, at + axis * 4, 18, Ink);
                DrawCircleV(at + axis * 4, 9, Ink);
                DrawLineEx(at - axis * 9, at + axis * 4, 12, tint);
                DrawCircleV(at + axis * 4, 6, light);
                break;
            case nameof(Weapon.Drill):
                DrawTriangle(at + axis * 26, at - axis * 20 - side * 18, at - axis * 20 + side * 18, Ink);
                DrawTriangle(at + axis * 18, at - axis * 16 - side * 13, at - axis * 16 + side * 13, tint);
                for (int i = 0; i < 3; i++)
                {
                    float u = (i + shot.Age * 12 % 1) / 3;
                    var center = at + axis * (u * 30 - 16);
                    var thread = side * (13 - 11 * u) + axis * 4;
                    DrawLineEx(center - thread, center + thread, 7, Ink);
                    DrawLineEx(center - thread, center + thread, 3, light);
                }
                break;
            case nameof(Weapon.Fuse):
                if (shot.Armed) Planted(at, tint, shot.Age, shot.Powered ? Bonus : Paper);
                else Charge(at, tint, light);
                break;
            case nameof(Weapon.Cluster) when shot.Fragment:
                // Open the facets as the fan separates; the bright half always leads.
                float width = Math.Min(11, 5 + shot.Age * 50);
                Crystal(at, side * width, -axis * 15, tint, light);
                break;
            case nameof(Weapon.Cluster):
                for (int i = -1; i <= 1; i++)
                {
                    var pellet = at + side * (9 * i) + axis * (i == 0 ? 9 : -7);
                    DrawCircleV(pellet, 12, Ink);
                    DrawCircleV(pellet, 8, i == 0 ? light : tint);
                }
                break;
            case nameof(Weapon.Pin):
                DrawLineEx(at - axis * 24, at + axis * 8, 12, Ink);
                DrawLineEx(at - axis * 24, at + axis * 8, 6, tint);
                DrawTriangle(at + axis * 30, at + axis * 2 - side * 14, at + axis * 2 + side * 14, Ink);
                DrawTriangle(at + axis * 22, at + axis * 5 - side * 8, at + axis * 5 + side * 8, light);
                for (int i = 0; i < shot.Damage; i++)
                    PinBar(at - axis * (3 + 11 * i), side * 12, tint);
                break;
            case nameof(Weapon.Hook):
                Grapnel(at, axis, side, tint, light, shot.Recalling);
                break;
            default:
                AirMail(at, axis * (1 + (shot.Weapon.Radius - 5) * 0.045f), tint, shot.Returned);
                break;
        }
    }

    private static void Grapnel(Vector2 at, Vector2 axis, Vector2 side, Color tint, Color light, bool recalling)
    {
        float angle = MathF.Atan2(axis.Y, axis.X) * 180 / MathF.PI;
        var bend = at - axis * 7;
        float start = angle - (recalling ? 123 : 12);
        DrawLineEx(at - axis * 20, at + axis * 14, 14, Ink);
        DrawRing(bend, 8, 23, start, angle + 123, 20, Ink);
        DrawLineEx(at - axis * 20, at + axis * 14, 7, tint);
        DrawRing(bend, 12, 19, start, angle + 123, 20, tint);
        for (int d = 1; d >= (recalling ? -1 : 1); d -= 2)
        {
            var barb = at - axis * 12 + side * (15 * d);
            DrawTriangle(barb - axis * 11, barb + axis * 4 + side * 9, barb + axis * 4 - side * 9, Ink);
            DrawTriangle(barb - axis * 7, barb + axis * 3 + side * 5, barb + axis * 3 - side * 5, tint);
        }
        DrawTriangle(at + axis * 27, at - axis * 2 - side * 17, at - axis * 2 + side * 17, Ink);
        DrawTriangle(at + axis * 20, at + axis - side * 10, at + axis + side * 10, light);
    }

    private static void Crystal(Vector2 at, Vector2 point, Vector2 facet, Color tint, Color light)
    {
        DrawTriangle(at + point, at - facet, at - point, Ink);
        DrawTriangle(at + point, at - point, at + facet, Ink);
        point *= 0.72f;
        facet *= 0.72f;
        DrawTriangle(at + point, at - facet, at - point, light);
        DrawTriangle(at + point, at - point, at + facet, tint);
    }

    private static void Jet(Vector2 at, Vector2 axis, Vector2 side, float age, Color tint, Color light)
    {
        float curl = 5 * MathF.Sin(46 * age);
        DrawCircleV(at, 18, Ink);
        for (int d = -1; d <= 1; d += 2)
        {
            var tip = at - axis * (30 + curl * d) + side * (d * 10);
            DrawTriangle(tip, at + side * 18, at - side * 18, Ink);
            DrawTriangle(tip + axis * 7, at + side * 14, at - side * 14, tint);
        }
        DrawCircleV(at, 14, tint);
        DrawTriangle(at - axis * 23, at + side * 9, at - side * 9, light);
        DrawCircleV(at, 9, light);
    }

    private static void Charge(Vector2 at, Color tint, Color light)
    {
        var spark = at + new Vector2(11, -18);
        DrawLineEx(at, spark, 12, Ink);
        DrawLineEx(at, spark, 5, light);
        DrawCircleV(spark, 5, light);
        DrawCircleV(at, 17, Ink);
        DrawCircleV(at, 13, tint);
        DrawCircleV(at, 8, Ink);
        DrawCircleV(at - new Vector2(3, 3), 4, light);
    }

    private static void Planted(Vector2 at, Color tint, float age, Color mark)
    {
        float left = Math.Clamp(1 - age / Shot.FuseDelay, 0, 1);
        float end = -90 + 360 * left;
        var wick = at + new Vector2(MathF.Sin(left * MathF.Tau), -MathF.Cos(left * MathF.Tau)) * 22;
        DrawRing(at, 17, 27, -90, end, 32, Ink);
        DrawRing(at, 19, 25, -90, end, 32, left < 0.25f ? Paper : Gold);
        DrawCircleV(wick, 5, Paper);
        DrawCircleV(at, 16, Ink);
        DrawCircleV(at, 14, tint);
        DrawCircleV(at, 11, Ink);
        DrawLineEx(at - Vector2.UnitY * 9, at + Vector2.UnitY, 6, mark);
        DrawCircleV(at + Vector2.UnitY * 6, 3, mark);
    }

    private static void Detonate(Vector2 at, Color tint, float radius, float t)
    {
        float reach = radius * (1 - 0.58f * (1 - t) * (1 - t));
        for (int i = 0; i < 8; i++)
        {
            var (y, x) = MathF.SinCos((i + 0.5f) * MathF.Tau / 8);
            var ray = new Vector2(x, y);
            var side = new Vector2(-y, x) * (10 * (1 - t));
            var tip = at + ray * (reach + 24 * (1 - t));
            var basePoint = at + ray * reach;
            DrawTriangle(tip, basePoint - side, basePoint + side, Fade(i % 2 == 0 ? tint : Paper, 1 - t));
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
