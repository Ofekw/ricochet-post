using System.Numerics;
using static RicochetPost.Sheets;

namespace RicochetPost;

public enum Phase { Select, Countdown, Fight, Point, Won }
public enum ImpactKind { Chip, Bank, Block, Hit, Return, Collect, AirJump, Wrap }

public readonly record struct Controls(float Move = 0, Vector2 Aim = default, bool Jump = false,
    bool Fire = false, bool Back = false, bool Dash = false);

public sealed class Shot
{
    public Player Owner { get; internal set; }
    public WeaponRow Weapon { get; }
    public Vector2 Position { get; private set; }
    public Vector2 Velocity { get; internal set; }
    public int Bounces { get; internal set; }
    public bool Returned { get; internal set; }
    public bool Wrapped { get; private set; }
    public float Age { get; internal set; }

    internal Shot(Player owner, WeaponRow weapon)
    {
        Owner = owner;
        Weapon = weapon;
        Velocity = owner.Aim * weapon.Speed;
        MoveTo(owner.Muzzle + owner.Aim * (Motion.Arena.Radius - weapon.Radius));
    }

    internal void MoveTo(Vector2 next)
    {
        Position = Arena.Wrap(next);
        Wrapped |= Position != next;
    }
}

public sealed class Player(SeatRow seat)
{
    public SeatRow Seat { get; } = seat;
    public FighterRow Character { get; private set; } = seat.First;
    public bool Ready { get; private set; }
    public Vector2 Position { get; private set; }
    public Vector2 Velocity { get; private set; }
    public bool Grounded { get; private set; }
    public bool Gliding { get; private set; }
    public bool AirJumped { get; private set; }
    public Vector2 Aim { get; private set; } = Vector2.UnitX;
    public Vector2 Muzzle => Position - Vector2.UnitY * Motion.Arena.MuzzleLift;
    public int Health { get; private set; } = Rules.Duel.Hearts;
    public int Score { get; internal set; }
    public int Ammo { get; internal set; }
    public float Shield { get; internal set; }
    public float HitTime { get; private set; }
    public float Flash { get; private set; }
    public float DashCooldown { get; private set; }
    public bool Dashing => DashCooldown > Dash.Return.Cooldown - Dash.Return.Duration;
    internal Controls Previous { get; set; }
    private float grace, buffered, cooldown, dashSpeed;
    private bool parried;

    internal bool Choose(Controls input)
    {
        if (input.Back || input.Jump)
        {
            bool changed = Ready;
            Ready = false;
            return changed;
        }
        if (Ready) return false;
        bool cycle = Math.Abs(input.Move) > 0.5f && Math.Abs(Previous.Move) <= 0.5f;
        if (cycle)
        {
            int index = Array.IndexOf(Fighter.All, Character);
            Character = Fighter.All[(index + Math.Sign(input.Move) + Fighter.All.Length) % Fighter.All.Length];
        }
        Ready = input.Fire && !Previous.Fire;
        return cycle || Ready;
    }

    internal void Spawn(Vector2 position, int ammo)
    {
        Position = position;
        Velocity = Vector2.Zero;
        Aim = position.X < Rules.Duel.Stage.CenterX ? Vector2.UnitX : -Vector2.UnitX;
        Health = Rules.Duel.Hearts;
        Ammo = ammo;
        Shield = 0;
        Grounded = Gliding = AirJumped = false;
        grace = buffered = cooldown = HitTime = Flash = DashCooldown = 0;
    }

    internal void Unlock()
    {
        Ready = false;
        Score = 0;
    }

    internal Shot? Fire(Controls input, Player opponent)
    {
        Shield = Math.Max(0, Shield - Duel.Step);
        HitTime = Math.Max(0, HitTime - Duel.Step);
        Flash = Math.Max(0, Flash - Duel.Step);
        cooldown = Math.Max(0, cooldown - Duel.Step);
        if (Dashing)
        {
            Aim = Vector2.UnitX * Math.Sign(dashSpeed);
            return null;
        }
        var direction = input.Aim == Vector2.Zero ? Arena.Delta(Position, opponent.Position) : input.Aim;
        if (direction.LengthSquared() > 0.0001f) Aim = Vector2.Normalize(direction);
        if (!input.Fire || cooldown > 0) return null;
        var weapon = Ammo > 0 ? Rules.Duel.BonusWeapon : Rules.Duel.BaseWeapon;
        if (Ammo > 0) Ammo--;
        cooldown = weapon.Cooldown;
        Flash = Screen.Shared.Flash;
        return new(this, weapon);
    }

    internal void Hit(Shot shot)
    {
        Health = Math.Max(0, Health - shot.Weapon.Damage);
        HitTime = Rules.Duel.HitGrace;
        Velocity += Vector2.Normalize(shot.Velocity) * Rules.Duel.Kick;
    }

    internal bool TryReturn(Shot shot)
    {
        if (!Dashing || parried) return false;
        parried = true;
        shot.Returned = true;
        shot.Owner = this;
        shot.Velocity = -shot.Velocity;
        return true;
    }

    private bool BufferJump(Controls input)
    {
        bool pressed = input.Jump && !Previous.Jump;
        buffered = pressed ? Motion.Arena.Buffer : buffered - Duel.Step;
        return pressed;
    }

    internal void Settle(Arena arena, Controls input)
    {
        if (!Grounded) Move(arena, default);
        BufferJump(input);
    }

    internal CueRow? Move(Arena arena, Controls input)
    {
        var motion = Motion.Arena;
        float dt = Duel.Step;
        float change = (Grounded ? motion.Acceleration : motion.AirControl) * dt;
        var velocity = Velocity;
        bool wasDashing = Dashing;
        DashCooldown = Math.Max(0, DashCooldown - dt);
        if (wasDashing && !Dashing) velocity.X = Math.Clamp(velocity.X, -motion.Run, motion.Run);
        bool startDash = input.Dash && !Previous.Dash && DashCooldown == 0;
        if (startDash)
        {
            DashCooldown = Dash.Return.Cooldown;
            dashSpeed = MathF.CopySign(Dash.Return.Speed, input.Move != 0 ? input.Move : Aim.X);
            parried = false;
        }
        velocity.X += Math.Clamp(input.Move * motion.Run - velocity.X, -change, change);
        grace = Grounded ? motion.Grace : grace - dt;
        bool pressed = BufferJump(input);
        bool jump = !Dashing && buffered > 0 && grace > 0;
        if (Dashing)
        {
            velocity = new(dashSpeed, 0);
        }
        else if (jump)
        {
            velocity.Y = -motion.Jump;
            grace = buffered = 0;
        }
        else if (pressed && !AirJumped && Character.ExtraImpulse > 0)
        {
            velocity.Y = -Character.ExtraImpulse;
            buffered = 0;
            jump = AirJumped = true;
        }
        Gliding = !Dashing && input.Jump && velocity.Y >= 0 && Character.GlideLimit > 0;
        velocity.Y = Math.Min(velocity.Y + motion.Gravity * dt, Gliding ? Character.GlideLimit : motion.FallLimit);

        Grounded = false;
        int steps = Math.Max(1, (int)MathF.Ceiling(velocity.Length() * dt / (motion.Radius * 0.5f)));
        for (int i = 0; i < steps; i++)
        {
            Position = Arena.Wrap(Position + velocity * (dt / steps));
            for (int j = 0; j < 5 && arena.Contact(Position, motion.Radius, false, out var hit); j++)
            {
                Position = Arena.Wrap(Position + hit.Normal * (hit.Depth + 0.001f));
                velocity -= hit.Normal * Math.Min(0, Vector2.Dot(velocity, hit.Normal));
                if (hit.Normal.Y < -motion.GroundSlope) Grounded = true;
            }
        }
        if (Grounded)
        {
            Gliding = AirJumped = false;
            if (input.Move == 0 && Math.Abs(velocity.X) < change) velocity = Vector2.Zero;
        }
        Velocity = velocity;
        return startDash ? Cue.Dash : jump ? Cue.Jump : null;
    }
}

public sealed class Duel(Arena arena)
{
    public static readonly float Step = 1f / Motion.Arena.TickHz;
    public Player One { get; } = new(Seat.One);
    public Player Two { get; } = new(Seat.Two);
    public Phase Phase { get; private set; }
    public bool Paused { get; private set; }
    public float Timer { get; private set; }
    public float CountIn { get; private set; }
    public Player? Winner { get; private set; }
    public Shot? Finisher { get; private set; }
    public IReadOnlyList<Shot> Shots => shots;
    private bool swapEnds;
    private readonly List<Shot> shots = [];
    private readonly Dictionary<PickupRow, float> waiting = [];
    public bool Available(PickupRow item) => waiting.GetValueOrDefault(item) <= 0;
    public event Action<CueRow>? PlayCue;
    public event Action<SampleRow>? PlaySample;
    public event Action<Vector2, SeatRow, ImpactKind>? Impact;

    public void SetPaused(bool paused) => Paused = paused && Phase is Phase.Countdown or Phase.Fight or Phase.Point;

    public void ChooseAgain()
    {
        One.Unlock();
        Two.Unlock();
        arena.Ground.Restore();
        shots.Clear();
        waiting.Clear();
        Timer = 0;
        Paused = false;
        Winner = null;
        Finisher = null;
        Phase = Phase.Select;
    }

    private void BeginPoint()
    {
        bool first = Phase == Phase.Select;
        bool roof = !first && Winner == null;
        arena.Ground.Restore();
        // The arcing opening shots bite into the two different slopes instead of repeating a trade.
        int ammo = roof ? Rules.Duel.TradeAmmo : 0;
        One.Spawn(arena.Start(swapEnds ? Seat.Two : Seat.One, roof), ammo);
        Two.Spawn(arena.Start(swapEnds ? Seat.One : Seat.Two, roof), ammo);
        shots.Clear();
        waiting.Clear();
        Winner = null;
        Finisher = null;
        Phase = Phase.Countdown;
        CountIn = Timer = first ? Rules.Duel.Countdown : Rules.Duel.Restart;
    }

    public void Tick(Controls first, Controls second)
    {
        if (Paused) return;
        if (Phase == Phase.Select)
        {
            bool picked = One.Choose(first);
            bool pickedOther = Two.Choose(second);
            if (picked || pickedOther) PlayCue?.Invoke(Cue.Change);
            if (One.Ready && Two.Ready) BeginPoint();
        }
        else if (Phase == Phase.Countdown)
        {
            One.Settle(arena, first);
            Two.Settle(arena, second);
            Timer -= Step;
            if (Timer <= 0)
            {
                Phase = Phase.Fight;
                PlayCue?.Invoke(Cue.Start);
            }
        }
        else if (Phase == Phase.Fight)
        {
            Move(One, first);
            Move(Two, second);
            foreach (var item in Pickup.All) Collect(item);
            Launch(One.Fire(first, Two));
            Launch(Two.Fire(second, One));
            for (int i = shots.Count - 1; i >= 0; i--)
                if (!Advance(shots[i])) shots.RemoveAt(i);
            // Both players' shots resolve before scoring, so a trade replays the point.
            if (One.Health == 0 || Two.Health == 0)
            {
                Winner = One.Health > 0 ? One : Two.Health > 0 ? Two : null;
                if (Winner != null)
                {
                    Winner.Score++;
                    swapEnds = !swapEnds;
                }
                else Finisher = null;
                Phase = Winner?.Score >= Rules.Duel.Target ? Phase.Won : Phase.Point;
                Timer = Rules.Duel.Break;
                shots.Clear();
                PlayCue?.Invoke(Cue.Point);
            }
        }
        else if (Phase == Phase.Point)
        {
            Timer -= Step;
            if (Timer <= 0) BeginPoint();
        }
        else if ((first.Fire && !One.Previous.Fire) || (second.Fire && !Two.Previous.Fire))
        {
            ChooseAgain();
        }
        One.Previous = first;
        Two.Previous = second;
    }

    private void Move(Player player, Controls input)
    {
        var before = player.Position;
        if (player.Move(arena, input) is { } cue)
        {
            PlayCue?.Invoke(cue);
            if (cue == Cue.Jump && player.AirJumped)
                Impact?.Invoke(before, player.Seat, ImpactKind.AirJump);
        }
        var distance = Vector2.Abs(player.Position - before);
        if (distance.X > Arena.Size.X / 2 || distance.Y > Arena.Size.Y / 2)
            Impact?.Invoke(player.Position, player.Seat, ImpactKind.Wrap);
    }

    private void Collect(PickupRow item)
    {
        if (!Available(item))
        {
            waiting[item] -= Step;
            return;
        }
        var pos = arena.Bonus(item);
        float one = Arena.Delta(pos, One.Position).Length();
        float two = Arena.Delta(pos, Two.Position).Length();
        if (Math.Min(one, two) > Rules.Duel.PickupReach || one == two) return;
        var player = one < two ? One : Two;
        if (item == Pickup.Ammo) player.Ammo = Rules.Duel.Ammo;
        else if (item == Pickup.Shield) player.Shield = Rules.Duel.ShieldTime;
        else throw new InvalidOperationException($"No reward defined for {item.Id}.");
        waiting[item] = item.Respawn;
        Impact?.Invoke(pos, player.Seat, ImpactKind.Collect);
        PlayCue?.Invoke(Cue.Collect);
    }

    private void Launch(Shot? shot)
    {
        if (shot == null) return;
        shots.Add(shot);
        PlaySample?.Invoke(shot.Weapon.Sound);
    }

    private bool Advance(Shot shot)
    {
        var weapon = shot.Weapon;
        shot.Age += Step;
        if (shot.Age >= weapon.Lifetime) return false;
        var target = shot.Owner == One ? Two : One;
        shot.Velocity += Vector2.UnitY * (weapon.Gravity * Step);
        int steps = Math.Max(1, (int)MathF.Ceiling(shot.Velocity.Length() * Step / weapon.Radius));
        for (int i = 0; i < steps; i++)
        {
            shot.MoveTo(shot.Position + shot.Velocity * (Step / steps));
            if (arena.Contact(shot.Position, weapon.Radius, true, out var hit))
            {
                var surface = shot.Position + hit.Normal * (hit.Depth - weapon.Radius);
                arena.Ground.Dig(surface, weapon.Crater);
                bool bank = shot.Bounces < weapon.Bounces && Vector2.Dot(shot.Velocity, hit.Normal) < 0;
                Impact?.Invoke(Arena.Wrap(surface), shot.Owner.Seat, bank ? ImpactKind.Bank : ImpactKind.Chip);
                PlayCue?.Invoke(Cue.Chip);
                if (shot.Bounces >= weapon.Bounces) return false;
                shot.MoveTo(shot.Position + hit.Normal * (hit.Depth + 0.01f));
                if (bank)
                {
                    shot.Velocity = Vector2.Reflect(shot.Velocity, hit.Normal) * weapon.Restitution;
                    shot.Bounces++;
                    PlaySample?.Invoke(weapon.Sound);
                }
            }
            if (Arena.Delta(shot.Position, target.Position).Length() > weapon.Radius + Motion.Arena.Radius) continue;
            if (target.TryReturn(shot))
            {
                PlayCue?.Invoke(Cue.Return);
                Impact?.Invoke(shot.Position, target.Seat, ImpactKind.Return);
                return true;
            }
            if (target.Shield > 0 || target.HitTime > 0)
            {
                if (target.Shield > 0) PlayCue?.Invoke(Cue.Block);
                Impact?.Invoke(shot.Position, target.Seat, ImpactKind.Block);
            }
            else
            {
                target.Hit(shot);
                if (target.Health == 0) Finisher = shot;
                PlayCue?.Invoke(Cue.Hit);
                Impact?.Invoke(shot.Position, target.Seat, ImpactKind.Hit);
            }
            return false;
        }
        return true;
    }
}
