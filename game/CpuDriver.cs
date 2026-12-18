using System.Numerics;

namespace RicochetPost;

internal sealed class CpuDriver(Arena arena, CpuRow profile)
{
    public CpuRow Profile => profile;
    private readonly Random random = new(arena.Seed);
    private Controls input;
    private Vector2 lastSeen, foothold;
    private float elapsed, nextTurn, nextStrafe, lastHit, lastProgress;
    private int strafe, previousHealth;
    private bool backingOut;

    public void Reset()
    {
        input = default;
        elapsed = nextTurn = nextStrafe = lastHit = 0;
    }

    public Controls Read(Duel game)
    {
        elapsed += Duel.Step;
        if (elapsed < nextTurn) return input;
        nextTurn += profile.Think;
        var self = game.Two;
        var target = game.One;
        if (target.Health != previousHealth) lastHit = elapsed;
        previousHealth = target.Health;
        bool chase = elapsed - lastHit > 3;
        if (!target.Concealed) lastSeen = target.Position;
        var gap = Arena.Delta(self.Position, lastSeen);
        var aim = target.Concealed ? self.Aim : Lead(self, target);
        // Catching every Hook can keep us from ever switching back to the Blaster.
        // Judge progress with that pack by where we land, not how high we jump.
        bool hookPack = self.Ammo > 0 && self.CurrentWeapon == Sheets.Weapon.Hook;
        if (!chase || backingOut || input.Move == 0 ||
            (!hookPack || self.Grounded) &&
            Arena.Delta(foothold, self.Position).Length() >= self.Movement.Radius)
        {
            foothold = self.Position;
            lastProgress = elapsed;
        }
        if (elapsed >= nextStrafe)
        {
            // A low ceiling can trap a jumping fighter in the same corner. Walk out for one strafe.
            backingOut = self.Grounded && elapsed - lastProgress >= 1;
            strafe = backingOut ? -Math.Sign(input.Move) : random.Next(2) == 0 ? -1 : 1;
            nextStrafe = elapsed + 0.35f + random.NextSingle() * 0.55f;
        }
        float move = Math.Abs(gap.X) > 380 ? Math.Sign(gap.X) : strafe;
        bool climb = gap.Y < -80;
        bool sameLevel = Math.Abs(gap.Y) <= 55;
        if (chase && backingOut)
        {
            move = strafe;
            climb = false;
        }
        else if (chase)
        {
            // Standing directly above a rival is a trap if there's a platform between us.
            if (sameLevel) move = Math.Abs(gap.X) > 55 ? Math.Sign(gap.X) : 0;
        }
        else foreach (var item in Sheets.Pickup.All)
        {
            if (!game.Available(item) || !Wants(self, item)) continue;
            var pickup = Arena.Delta(self.Position, arena.Bonus(item));
            if (pickup.Length() > profile.Collect) continue;
            move = Math.Sign(pickup.X);
            climb = pickup.Y < -45;
        }

        bool jump = false;
        if (self.Grounded)
            jump = !input.Jump && (climb || random.NextSingle() < profile.Jump);
        else if (self.Velocity.Y >= 0 && climb)
            jump = self.Character.GlideLimit > 0 || (!input.Jump && !self.AirJumped);

        if (!chase && sameLevel && self.Grounded && self.CurrentWeapon.Crater == 0)
        {
            // Keep a firing lane when we can't dig back up. Allow one reaction plus braking time.
            var motion = self.Movement;
            float lookAhead = motion.Run * (profile.Think + motion.Run / (2 * motion.Acceleration));
            var foot = self.Position + new Vector2(move * lookAhead, motion.Radius);
            if (!arena.Contact(foot, motion.Radius / 2, false, out _))
            {
                move = 0;
                jump = false;
            }
        }

        bool dash = false;
        if (profile.Dodge > 0 && self.DashCooldown == 0)
        {
            foreach (var shot in game.Shots)
            {
                if (shot.Owner == self || CounterDirection(self, shot) is not int direction) continue;
                if (random.NextSingle() < profile.Dodge)
                {
                    move = direction;
                    dash = true;
                    jump = false;
                }
                break;
            }
        }
        float attack = elapsed - profile.Opening;
        bool fire = attack >= 0 && attack % (profile.Burst + profile.Rest) < profile.Burst;
        return input = new(move, aim, jump, fire, Dash: dash);
    }

    private static bool Wants(Player self, PickupRow item)
    {
        bool ammo = item == Sheets.Pickup.Ammo || item.Rounds > 0;
        return self.CanClaim(item) && (!ammo || self.Ammo == 0);
    }

    private Vector2 Lead(Player self, Player target)
    {
        var shot = self.CurrentWeapon;
        var offset = Arena.Delta(self.Muzzle, target.Position);
        float flight = Math.Min(0.65f, offset.Length() / shot.Speed);
        // Re-evaluate the short way around the screen after predicting a crossing.
        float ahead = flight * profile.Lead;
        var future = target.Position + target.Velocity * ahead;
        if (!target.Grounded && !target.Gliding)
            future.Y += 0.5f * target.Movement.Gravity * ahead * ahead;
        var direction = arena.ShotPath(self.Muzzle, future, shot);
        float angle = MathF.Atan2(direction.Y, direction.X) + (2 * random.NextSingle() - 1) * profile.Spread;
        return new(MathF.Cos(angle), MathF.Sin(angle));
    }

    private int? CounterDirection(Player self, Shot shot)
    {
        var gap = Arena.Delta(shot.Position, self.Position);
        float window = self.DashRules.Duration + profile.Think * 0.5f;
        float contact = self.Movement.Radius + shot.Weapon.Radius;
        if (shot.Armed)
        {
            float remaining = Shot.FuseDelay - shot.Age;
            if (gap.Length() > self.Movement.Radius + shot.Weapon.Crater || self.Shield >= remaining ||
                arena.Ground.CrossesSteel(shot.Position, gap, 0)) return null;

            // Kick a reachable charge back; otherwise dash away just before it bursts.
            float reach = self.DashRules.Speed * Math.Min(remaining, self.DashRules.Duration);
            if (Math.Abs(gap.Y) <= contact && Math.Abs(gap.X) <= reach) return -Math.Sign(gap.X);
            return remaining <= window ? Math.Sign(gap.X) : null;
        }

        float speedSquared = shot.Velocity.LengthSquared();
        if (speedSquared == 0) return null;
        float time = Vector2.Dot(gap, shot.Velocity) / speedSquared;
        if (time <= 0 || time > window || (gap - time * shot.Velocity).Length() > contact) return null;
        return -Math.Sign(shot.Velocity.X);
    }
}
