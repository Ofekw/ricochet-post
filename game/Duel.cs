using System.Numerics;
using static RicochetPost.Sheets;

namespace RicochetPost;

public enum Phase { Select, Countdown, Fight, Respawn, Point, Won }
public enum ImpactKind { Chip, Bank, Block, Hit, Return, Collect, AirJump, Wrap }
public enum WeaponCue { PinLock, HookRecall }
internal enum HitResult { Damage, Block, Flare }

public readonly record struct Controls(float Move = 0, Vector2 Aim = default, bool Jump = false,
    bool Fire = false, bool Back = false, bool Dash = false)
{
    internal bool JumpTap { get; init; }
    internal float? DashTapMove { get; init; }
    internal Vector2? FirePressAim { get; init; }
    internal bool FireReleased { get; init; }
    internal bool HoldingFire => Fire && !FireReleased;
}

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
    public const float FuseDelay = 0.45f;
    public bool Armed { get; internal set; }
    public bool Fragment { get; }
    public bool Recalling { get; internal set; }
    public bool Powered { get; private set; }
    public int BankLimit => Weapon.Bounces + (Powered && Weapon.Id is
        nameof(Sheets.Weapon.Blaster) or nameof(Sheets.Weapon.Bouncer) or nameof(Sheets.Weapon.Fork)
        or nameof(Sheets.Weapon.Rime) or nameof(Sheets.Weapon.Spray) or nameof(Sheets.Weapon.Pin) ? 1 : 0);
    public int Damage
    {
        get
        {
            int damage = Weapon.Damage;
            if (Recalling || Returned && Weapon == Sheets.Weapon.Hook) damage++;
            if (Powered && damage < 3 && (Wrapped || Bounces > 0 || Returned)) damage++;
            return damage;
        }
    }
    internal int Digs { get; set; }
    // Surge widens the hole without changing the Fuse damage radius.
    internal float DigRadius => Weapon.Crater +
        (Powered && (Weapon == Sheets.Weapon.Drill || Weapon == Sheets.Weapon.Fuse) ? TerrainGrid.Cell : 0);

    internal static float StartOffset(WeaponRow weapon) => Motion.Arena.Radius - weapon.Radius;

    internal Shot(Player owner, WeaponRow weapon, float angle = 0)
    {
        Owner = owner;
        Weapon = weapon;
        var direction = angle == 0 ? owner.Aim : Vector2.Transform(owner.Aim, Matrix3x2.CreateRotation(angle));
        Velocity = direction * weapon.Speed;
        if (owner.Power == Pickup.Surge) PowerUp();
        MoveTo(owner.Muzzle + direction * StartOffset(weapon));
    }

    internal Shot(Shot shell, Vector2 direction)
    {
        Owner = shell.Owner;
        Weapon = shell.Weapon with { Damage = 1, Radius = 4, Speed = 860, Lifetime = 0.5f, Crater = 16 };
        Fragment = true;
        Powered = shell.Powered;
        Returned = shell.Returned;
        Wrapped = shell.Wrapped;
        Position = shell.Position;
        Velocity = direction * Weapon.Speed;
    }

    internal void MoveTo(Vector2 next)
    {
        Position = Arena.Wrap(next);
        Wrapped |= Position != next;
    }

    internal void PowerUp()
    {
        if (Powered) return;
        Powered = true;
        if (Weapon == Sheets.Weapon.Hook || Weapon == Sheets.Weapon.Furnace) Velocity *= 1.3f;
    }

    internal void Guide(Vector2 target)
    {
        // The opening lead and the final coast are ballistic. Cut behind the nose to break pursuit.
        if (Age < 0.15f || Age > 1.1f) return;
        var gap = Arena.Delta(Position, target);
        float ahead = Vector2.Dot(Velocity, gap);
        if (ahead <= 0) return;
        float side = Velocity.X * gap.Y - Velocity.Y * gap.X;
        float limit = (Powered ? 3.25f : 2.5f) * Duel.Step;
        float turn = Math.Clamp(MathF.Atan2(side, ahead), -limit, limit);
        Velocity = Vector2.Transform(Velocity, Matrix3x2.CreateRotation(turn));
    }
}

public sealed class Player(SeatRow seat)
{
    private RulesRow round = Rules.Duel;
    private MotionRow motion = Motion.Arena;
    private FighterRow[] fighters = Fighter.All;
    public DashRow DashRules { get; private set; } = Dash.Return;
    private WeaponRow magazine;
    public WeaponRow CurrentWeapon => Ammo > 0 ? magazine : (Loadout)round.Arsenal switch
    {
        Loadout.Mixed or Loadout.BlasterOnly => round.BaseWeapon,
        Loadout.BouncerOnly => round.BonusWeapon,
        _ => Weapon.All[round.Arsenal - 1]
    };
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
    public int Lives { get; internal set; } = Rules.Duel.Lives;
    public int Score { get; internal set; }
    public int Ammo { get; private set; }
    public float Shield { get; private set; }
    public float ShieldDuration { get; private set; }
    public PickupRow? Power { get; private set; }
    public float PowerTime { get; private set; }
    public float PowerDuration => round.PowerTime;
    public int Armor { get; private set; }
    public bool Concealed => Power == Pickup.Veil;
    public float Chill { get; private set; }
    private readonly HashSet<StationRow> claimed = [];
    internal bool CanClaimShield => CanClaim(Pickup.Shield);
    public float HitTime { get; private set; }
    public float Flash { get; private set; }
    public const float PinLock = 0.65f;
    public float Charge { get; private set; }
    internal float ShotCooldown => cooldown;
    public float DashCooldown { get; private set; }
    public bool Dashing => DashCooldown > DashRules.Cooldown - DashRules.Duration;
    internal MotionRow Movement => motion;
    internal Controls Previous { get; set; }
    private float grace, buffered, cooldown, dashSpeed;
    private bool parried, refundDash;
    private int burst;

    internal void Configure(GameSettings settings, RulesRow rules, FighterRow? pick = null)
    {
        round = rules;
        motion = Motion.ArenaFor(settings);
        DashRules = Dash.ReturnFor(settings);
        fighters = [Fighter.JazzFor(settings), Fighter.SpazFor(settings)];
        Character = fighters.First(f => f.Id == (pick ?? Character).Id);
    }

    internal void Protect(float duration) => ShieldDuration = Shield = duration;

    private void CancelWindup()
    {
        burst = 0;
        if (Charge > 0) Charge = Flash = 0;
    }

    private void Reload(WeaponRow weapon, int rounds)
    {
        Ammo = magazine == weapon ? Math.Max(Ammo, rounds) : rounds;
        magazine = weapon;
        CancelWindup();
    }

    internal void CatchHook()
    {
        if (magazine == Weapon.Hook) Ammo = Math.Min(Ammo + 1, Pickup.Hook.Rounds);
        if (CurrentWeapon == Weapon.Hook) cooldown = Math.Max(0, cooldown - 0.22f);
    }

    internal float ClaimDistance(PickupRow item, Vector2 position)
    {
        float distance = Arena.Delta(position, Position).Length();
        if (distance > round.PickupReach)
        {
            claimed.Remove(item.Station);
            return float.PositiveInfinity;
        }
        return CanClaim(item) ? distance : float.PositiveInfinity;
    }

    internal bool CanClaim(PickupRow item)
    {
        if (claimed.Contains(item.Station) || item == Power) return false;
        if (item == Pickup.Patch) return Health < round.Hearts;
        if (item == Pickup.Ammo || item.Rounds > 0) return true;
        return Shield == 0 && (item != Pickup.Veil || !Dashing);
    }

    internal void Claim(PickupRow item)
    {
        if (item == Pickup.Ammo) Reload(round.BonusWeapon, round.Ammo);
        else if (item == Pickup.Shield)
        {
            SetPower(null);
            Protect(round.ShieldTime);
        }
        else if (item == Pickup.Patch) Health = Math.Min(round.Hearts, Health + 2);
        else if (item.Rounds > 0) Reload(Weapon.All.First(weapon => weapon.Id == item.Id), item.Rounds);
        else if (item.Id is nameof(Pickup.Relay) or nameof(Pickup.Rush) or nameof(Pickup.Surge) or nameof(Pickup.Vest)
            or nameof(Pickup.Veil) or nameof(Pickup.Tide) or nameof(Pickup.Ember) or nameof(Pickup.Arc)) SetPower(item);
        else throw new InvalidOperationException($"No reward defined for {item.Id}.");
        if (item != Pickup.Ammo) claimed.Add(item.Station);
    }

    private void SetPower(PickupRow? item)
    {
        Power = item;
        PowerTime = item == null ? 0 : PowerDuration;
        Armor = item == Pickup.Vest ? 2 : 0;
    }

    internal void ClearBonuses()
    {
        CancelWindup();
        Ammo = 0;
        SetPower(null);
        Chill = 0;
        Protect(0);
        claimed.Clear();
    }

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
            int index = Array.IndexOf(fighters, Character);
            Character = fighters[(index + Math.Sign(input.Move) + fighters.Length) % fighters.Length];
        }
        Ready = input.Fire && !Previous.Fire;
        return cycle || Ready;
    }

    internal void Spawn(Vector2 position, int ammo)
    {
        Position = position;
        Velocity = Vector2.Zero;
        Aim = position.X < round.Stage.CenterX ? Vector2.UnitX : -Vector2.UnitX;
        Health = round.Hearts;
        ClearBonuses();
        magazine = round.BonusWeapon;
        Ammo = round.Arsenal == (int)Loadout.Mixed ? ammo : 0;
        Grounded = Gliding = AirJumped = false;
        grace = buffered = cooldown = HitTime = Flash = DashCooldown = 0;
    }

    internal void Unlock()
    {
        Ready = false;
        ClearBonuses();
        Score = 0;
        Previous = default;
    }

    internal Shot? Fire(Controls input, Vector2? autoTarget, Arena arena, Action<WeaponCue>? playCue)
    {
        Shield = Math.Max(0, Shield - Duel.Step);
        HitTime = Math.Max(0, HitTime - Duel.Step);
        Flash = Math.Max(0, Flash - Duel.Step);
        cooldown = Math.Max(0, cooldown - Duel.Step);
        bool held = input.HoldingFire;
        if (!held) burst = 0;
        if (Dashing)
        {
            CancelWindup();
            Aim = Vector2.UnitX * Math.Sign(dashSpeed);
            return null;
        }
        var weapon = CurrentWeapon;
        bool tracking = Charge < PinLock;
        var tapAim = !held && cooldown == 0 ? input.FirePressAim : null;
        // Mouse release also drops the aim vector. Fire along the last sight line, not a new auto-aim.
        if (Charge == 0 || held && tracking)
        {
            var direction = tapAim ?? input.Aim;
            if (direction == Vector2.Zero && autoTarget is { } target)
                direction = arena.ShotPath(Muzzle, target, weapon);
            if (direction.LengthSquared() > 0.0001f) Aim = Vector2.Normalize(direction);
        }
        if (cooldown > 0 || !held && tapAim == null && Charge == 0) return null;
        if (Concealed) SetPower(null);
        if (weapon == Weapon.Pin)
        {
            if (held)
            {
                Charge += Duel.Step / 0.6f;
                Flash = Screen.Shared.Flash * Charge;
                if (tracking && Charge >= PinLock) playCue?.Invoke(WeaponCue.PinLock);
                if (Charge < 1) return null;
            }
            else weapon = Charge < PinLock
                ? weapon with { Damage = 1, Speed = 1000 }
                : weapon with { Damage = 2, Speed = 1270 };
            Charge = 0;
        }
        if (Ammo > 0) Ammo--;
        cooldown = weapon.Cooldown * (Power == Pickup.Rush ? 0.6f : 1);
        Flash = Screen.Shared.Flash;
        if (weapon == Weapon.Furnace && Aim.Y > 0 && Velocity.Y > -motion.Jump)
            Velocity = Velocity with { Y = Math.Max(-motion.Jump, Velocity.Y - 290 * Aim.Y) };
        if (weapon == Weapon.Spray && held)
        {
            float angle = burst switch { 0 => 0, 1 => -0.075f, _ => 0.075f };
            burst = (burst + 1) % 3;
            if (burst == 0) cooldown *= 3;
            return new(this, weapon, Aim.X < 0 ? -angle : angle);
        }
        return new(this, weapon);
    }

    internal HitResult Hit(Shot shot)
    {
        if (Shield > 0 || HitTime > 0) return HitResult.Block;
        if (Power == Pickup.Ember)
        {
            SetPower(null);
            return HitResult.Flare;
        }
        if (Power == Pickup.Tide)
        {
            SetPower(null);
            Chill = 0;
            AirJumped = false;
            Velocity = Velocity with { Y = -motion.Jump * 0.8f };
            return HitResult.Block;
        }
        int damage = shot.Damage;
        if (Armor > 0 && !shot.Returned && shot.Bounces == 0)
        {
            int blocked = Math.Min(Armor, damage);
            Armor -= blocked;
            damage -= blocked;
            if (Armor == 0) SetPower(null);
            if (damage == 0) return HitResult.Block;
        }
        if (Concealed) SetPower(null);
        Health = Math.Max(0, Health - damage);
        if (shot.Weapon == Weapon.Rime) Chill = 0.85f;
        HitTime = round.HitGrace;
        var push = shot.Armed ? Arena.Delta(shot.Position, Position) : shot.Velocity;
        if (push != Vector2.Zero) Velocity += Vector2.Normalize(push) * round.Kick;
        return HitResult.Damage;
    }

    internal bool TryReturn(Shot shot)
    {
        if (Dashing && !parried)
        {
            parried = true;
            refundDash = Power == Pickup.Relay;
        }
        else if (Power == Pickup.Arc && !shot.Armed && Shield == 0 && HitTime == 0) SetPower(null);
        else return false;
        shot.Returned = true;
        shot.Owner = this;
        if (Power == Pickup.Surge) shot.PowerUp();
        if (shot.Weapon == Weapon.Hook)
        {
            shot.Recalling = false;
            shot.Age = 0;
        }
        if (shot.Armed)
        {
            shot.Armed = false;
            shot.Age = 0;
            shot.Velocity = Vector2.Normalize(Aim - Vector2.UnitY * 0.24f) * shot.Weapon.Speed;
        }
        else shot.Velocity = -shot.Velocity;
        return true;
    }

    private bool BufferJump(Controls input)
    {
        bool pressed = input.JumpTap || input.Jump && !Previous.Jump;
        buffered = pressed ? motion.Buffer : buffered - Duel.Step;
        return pressed;
    }

    internal void Settle(Arena arena, Controls input)
    {
        if (!Grounded) Move(arena, default);
        BufferJump(input);
    }

    private bool TryLandBesideWall(Arena arena, float wallX, float fall)
    {
        // Retry only the downward part of the blocked step, never pushing back into the wall.
        Vector2 Below(float distance) => Arena.Wrap(Position + Vector2.UnitY * distance);
        if (!arena.Contact(Below(fall), motion.Radius, false, out var floor)) return false;

        float clear = 0;
        while (fall - clear > 0.001f)
        {
            float mid = (clear + fall) / 2;
            if (arena.Contact(Below(mid), motion.Radius, false, out var hit))
            {
                fall = mid;
                floor = hit;
            }
            else clear = mid;
        }
        if (floor.Normal.Y >= -motion.GroundSlope || floor.Normal.X * wallX >= 0) return false;
        Position = Below(clear);
        return true;
    }

    internal CueRow? Move(Arena arena, Controls input)
    {
        float dt = Duel.Step;
        float change = (Grounded ? motion.Acceleration : motion.AirControl) * dt;
        var velocity = Velocity;
        bool wasDashing = Dashing;
        PowerTime = Math.Max(0, PowerTime - dt);
        Chill = Math.Max(0, Chill - dt);
        if (Power != null && PowerTime == 0) SetPower(null);
        bool relay = Power == Pickup.Relay;
        DashCooldown = Math.Max(0, DashCooldown - (relay && !wasDashing ? 2 * dt : dt));
        if (wasDashing && !Dashing)
        {
            velocity.X = Math.Clamp(velocity.X, -motion.Run, motion.Run);
            if (refundDash) DashCooldown = 0;
        }
        bool startDash = DashCooldown == 0 && (input.DashTapMove != null || input.Dash && !Previous.Dash);
        if (startDash)
        {
            if (Concealed) SetPower(null);
            Chill = 0;
            DashCooldown = DashRules.Cooldown;
            float move = input.DashTapMove ?? input.Move;
            dashSpeed = MathF.CopySign(DashRules.Speed, move != 0 ? move : Aim.X);
            parried = refundDash = false;
        }
        float run = Chill > 0 ? motion.Run * 0.5f : motion.Run;
        velocity.X += Math.Clamp(input.Move * run - velocity.X, -change, change);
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

        bool hadSupport = Grounded;
        Grounded = false;
        int steps = Math.Max(1, (int)MathF.Ceiling(velocity.Length() * dt / (motion.Radius * 0.5f)));
        for (int i = 0; i < steps; i++)
        {
            var before = Position;
            var travel = velocity * (dt / steps);
            Position = Arena.Wrap(Position + travel);
            float supportX = 0, wallX = 0;
            for (int corrections = 0; arena.Contact(Position, motion.Radius, false, out var hit); corrections++)
            {
                if (hit.Normal.Y == 0) wallX = hit.Normal.X;
                // Opposing faces can trade the overlap in a gap too narrow for the fighter.
                if (corrections == 5)
                {
                    Position = before;
                    Grounded = hadSupport || (!Dashing && wallX != 0 && travel.Y > 0 &&
                        TryLandBesideWall(arena, wallX, travel.Y));
                    velocity = Vector2.Zero;
                    break;
                }
                Position = Arena.Wrap(Position + hit.Normal * (hit.Depth + 0.001f));
                velocity -= hit.Normal * Math.Min(0, Vector2.Dot(velocity, hit.Normal));
                if (hit.Normal.Y >= 0) continue;
                // Two steep faces can support a player in a notch even when neither is flat enough alone.
                if (hit.Normal.Y < -motion.GroundSlope || supportX * hit.Normal.X < 0) Grounded = true;
                supportX = hit.Normal.X;
            }
            hadSupport = Grounded;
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
    public CpuRow? Opponent => cpu?.Profile;
    public RulesRow Round { get; private set; } = Rules.Duel;
    public Phase Phase { get; private set; }
    public bool Paused { get; private set; }
    public float Timer { get; private set; }
    public float CountIn { get; private set; }
    public Player? Winner { get; private set; }
    public int Trades { get; private set; }
    public Shot? Finisher { get; private set; }
    public IReadOnlyList<Shot> Shots => shots;
    private bool swapEnds;
    private CpuDriver? cpu;
    private readonly List<Shot> shots = [];
    private int rotation;
    private readonly Dictionary<string, Drop> drops = Station.All.ToDictionary(s => s.Id, s => new Drop(s, Rules.Duel.Hearts));
    public bool Available(PickupRow item)
    {
        var drop = drops[item.Station.Id];
        return drop.Station.Respawn > 0 && drop.Wait <= 0 && drop.Item == item;
    }
    public event Action<CueRow>? PlayCue;
    public event Action<SampleRow>? PlaySample;
    public event Action<WeaponCue>? PlayWeaponCue;
    public event Action<Vector2, SeatRow, ImpactKind>? Impact;

    public void Configure(GameSettings settings, CpuRow? opponent = null, FighterRow? cpuFighter = null)
    {
        Round = Rules.DuelFor(settings) with
        {
            BaseWeapon = Weapon.BlasterFor(settings),
            BonusWeapon = Weapon.BouncerFor(settings)
        };
        cpu = opponent is { } profile ? new CpuDriver(arena, profile) : null;
        One.Configure(settings, Round);
        Two.Configure(settings, Round, cpuFighter);
        foreach (var station in Station.All) drops[station.Id] = new(settings.StationFor(station), Round.Hearts);
        ChooseAgain();
    }

    public void SetPaused(bool paused) => Paused = paused && Phase is Phase.Countdown or Phase.Fight or Phase.Respawn or Phase.Point;

    public void ChooseAgain(bool resetSides = false)
    {
        if (resetSides) swapEnds = false;
        One.Unlock();
        Two.Unlock();
        arena.Ground.Restore();
        shots.Clear();
        rotation = 0;
        foreach (var drop in drops.Values) drop.Start(arena.Seed);
        Timer = 0;
        Paused = false;
        Trades = 0;
        Winner = null;
        Finisher = null;
        Phase = Phase.Select;
    }

    private void BeginPoint()
    {
        bool first = Phase == Phase.Select;
        arena.Ground.Restore();
        int ammo = Trades > 0 ? Round.TradeAmmo : Round.StartingAmmo;
        One.Lives = Two.Lives = Round.Lives;
        One.Spawn(arena.PointStart(swapEnds ? Seat.Two : Seat.One, Trades), ammo);
        Two.Spawn(arena.PointStart(swapEnds ? Seat.One : Seat.Two, Trades), ammo);
        cpu?.Reset();
        shots.Clear();
        foreach (var drop in drops.Values) drop.Start(arena.Seed + rotation);
        rotation++;
        Winner = null;
        Finisher = null;
        Phase = Phase.Countdown;
        CountIn = Timer = first ? Round.Countdown : Round.Restart;
    }

    public void Tick(Controls first, Controls second)
    {
        if (Paused) return;
        if (cpu != null)
            second = Phase switch
            {
                Phase.Select => new(Fire: true),
                Phase.Fight => cpu.Read(this),
                _ => default
            };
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
            foreach (var drop in drops.Values) Collect(drop);
            // Both sight lines are chosen before either trigger can break Veil.
            Vector2? targetForOne = Two.Concealed ? null : Two.Muzzle;
            Vector2? targetForTwo = One.Concealed ? null : One.Muzzle;
            if (cpu != null && targetForTwo == null) second = second with { Aim = default };
            Launch(One.Fire(first, targetForOne, arena, PlayWeaponCue));
            Launch(Two.Fire(second, targetForTwo, arena, PlayWeaponCue));
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var shot = shots[i];
                if (!Advance(shot, shot.Owner == One ? first.HoldingFire : second.HoldingFire)) shots.RemoveAt(i);
            }
            // Both players' shots resolve before scoring, so a trade replays the point.
            if (One.Health == 0 || Two.Health == 0)
                Knockout();
        }
        else if (Phase == Phase.Respawn)
        {
            Timer -= Step;
            if (Timer <= 0)
            {
                Respawn(One, swapEnds ? Seat.Two : Seat.One);
                Respawn(Two, swapEnds ? Seat.One : Seat.Two);
                cpu?.Reset();
                Phase = Phase.Fight;
                PlayCue?.Invoke(Cue.Start);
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

    private void Knockout()
    {
        shots.Clear();
        if (One.Health == 0) { One.Lives--; One.ClearBonuses(); }
        if (Two.Health == 0) { Two.Lives--; Two.ClearBonuses(); }
        if (One.Lives > 0 && Two.Lives > 0)
        {
            Finisher = null;
            Phase = Phase.Respawn;
            Timer = Round.Respawn;
            return;
        }
        Winner = One.Lives > 0 ? One : Two.Lives > 0 ? Two : null;
        if (Winner != null)
        {
            Trades = 0;
            Winner.Score++;
            swapEnds = !swapEnds;
        }
        else
        {
            Trades++;
            Finisher = null;
        }
        Phase = Winner?.Score >= Round.Target ? Phase.Won : Phase.Point;
        Timer = Round.Break;
        PlayCue?.Invoke(Cue.Point);
    }

    private void Respawn(Player player, SeatRow spawn)
    {
        if (player.Health != 0) return;
        player.Spawn(arena.Start(spawn), Round.StartingAmmo);
        player.Protect(Round.Protection);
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

    private void Collect(Drop drop)
    {
        if (drop.Station.Respawn == 0) return;
        var item = drop.Item;
        var pos = arena.Bonus(item);
        float one = One.ClaimDistance(item, pos), two = Two.ClaimDistance(item, pos);
        if (!drop.Tick() || one == two) return;
        var player = one < two ? One : Two;
        player.Claim(item);
        drop.Taken();
        Impact?.Invoke(pos, player.Seat, ImpactKind.Collect);
        PlayCue?.Invoke(Cue.Collect);
    }

    private void Launch(Shot? shot, float spread = 0)
    {
        if (shot == null) return;
        if (shot.Weapon == Weapon.Fork) spread = 0.22f;
        if (spread > 0)
        {
            shots.Add(new(shot.Owner, shot.Weapon, -spread));
            shots.Add(new(shot.Owner, shot.Weapon, spread));
        }
        shots.Add(shot);
        PlaySample?.Invoke(shot.Weapon.Sound);
    }

    private void Plant(Shot shot)
    {
        shot.Armed = true;
        shot.Velocity = Vector2.Zero;
        shot.Age = 0;
        PlaySample?.Invoke(shot.Weapon.Sound);
    }

    private void Recall(Shot hook)
    {
        hook.Recalling = true;
        hook.Velocity = -hook.Velocity;
        PlayWeaponCue?.Invoke(WeaponCue.HookRecall);
    }

    private bool Return(Shot shot, Player target)
    {
        if (!target.TryReturn(shot)) return false;
        PlayCue?.Invoke(Cue.Return);
        Impact?.Invoke(shot.Position, target.Seat, ImpactKind.Return);
        return true;
    }

    private void Strike(Shot shot, Player target)
    {
        var result = target.Hit(shot);
        if (result != HitResult.Damage)
        {
            if (result == HitResult.Flare) Launch(new(target, Weapon.Furnace), 0.38f);
            if (target.Shield > 0 || target.HitTime == 0) PlayCue?.Invoke(Cue.Block);
            Impact?.Invoke(shot.Position, target.Seat, ImpactKind.Block);
            return;
        }
        // Knockout spends lives after both shots resolve; a spare-life KO cannot take point credit.
        if (target.Health == 0 && target.Lives == 1) Finisher = shot;
        PlayCue?.Invoke(Cue.Hit);
        Impact?.Invoke(shot.Position, target.Seat, ImpactKind.Hit);
    }

    private void Split(Shot shell, Vector2 direction, float halfArc)
    {
        // Appending during the reverse traversal gives all shards their first move together next tick.
        float angle = MathF.Atan2(direction.Y, direction.X);
        int pairs = shell.Powered ? 3 : 2;
        float spread = halfArc / pairs;
        for (int i = -pairs; i <= pairs; i++)
        {
            var (y, x) = MathF.SinCos(angle + i * spread);
            shots.Add(new(shell, new Vector2(x, y)));
        }
        PlaySample?.Invoke(Weapon.Blaster.Sound);
    }

    private bool Advance(Shot shot, bool holdingFire)
    {
        var weapon = shot.Weapon;
        var target = shot.Owner == One ? Two : One;
        shot.Age += Step;
        if (shot.Armed)
        {
            var gap = Arena.Delta(shot.Position, target.Position);
            if (gap.Length() <= weapon.Radius + Motion.Arena.Radius && Return(shot, target)) return true;
            if (shot.Age < Shot.FuseDelay) return true;
            arena.Ground.Dig(shot.Position, shot.DigRadius);
            Impact?.Invoke(shot.Position, shot.Owner.Seat, ImpactKind.Chip);
            PlayCue?.Invoke(Cue.Chip);
            if (gap.Length() <= weapon.Crater + Motion.Arena.Radius && !arena.Ground.CrossesSteel(shot.Position, gap, 0))
                Strike(shot, target);
            return false;
        }
        bool cluster = weapon == Weapon.Cluster && !shot.Fragment;
        if (cluster && (shot.Age >= weapon.Lifetime || !holdingFire && shot.Age >= 0.18f))
        {
            Split(shot, shot.Velocity, 0.68f);
            return false;
        }
        if (shot.Age >= weapon.Lifetime) return false;
        if (weapon == Weapon.Hook && !shot.Recalling && shot.Age >= 0.36f) Recall(shot);
        if (weapon == Weapon.Hound && !target.Concealed) shot.Guide(target.Muzzle);
        shot.Velocity += Vector2.UnitY * (weapon.Gravity * Step);
        int steps = Math.Max(1, (int)MathF.Ceiling(shot.Velocity.Length() * Step / weapon.Radius));
        for (int i = 0; i < steps; i++)
        {
            shot.MoveTo(shot.Position + shot.Velocity * (Step / steps));
            if (arena.Contact(shot.Position, weapon.Radius, true, out var hit))
            {
                if (weapon == Weapon.Fuse)
                {
                    shot.MoveTo(shot.Position + hit.Normal * (hit.Depth + 0.01f));
                    Plant(shot);
                    return true;
                }
                var surface = shot.Position + hit.Normal * (hit.Depth - weapon.Radius);
                if (weapon.Crater > 0) arena.Ground.Dig(surface, shot.DigRadius);
                bool canBank = !shot.Recalling && shot.Bounces < shot.BankLimit;
                bool bank = canBank && Vector2.Dot(shot.Velocity, hit.Normal) < 0;
                Impact?.Invoke(Arena.Wrap(surface), shot.Owner.Seat, bank ? ImpactKind.Bank : ImpactKind.Chip);
                PlayCue?.Invoke(Cue.Chip);
                if (cluster)
                {
                    shot.MoveTo(shot.Position + hit.Normal * hit.Depth);
                    Split(shot, hit.Normal, 1.24f);
                    return false;
                }
                // Only follow the hole if the dig actually cleared it. Steel and intact cover stop the drill.
                if (weapon == Weapon.Drill && shot.Digs++ < 3 && !arena.Contact(shot.Position, weapon.Radius, true, out _))
                    continue;
                if (!canBank) return false;
                shot.MoveTo(shot.Position + hit.Normal * (hit.Depth + 0.01f));
                if (bank)
                {
                    shot.Bounces++;
                    if (weapon == Weapon.Hook) Recall(shot);
                    else
                    {
                        float carry = shot.Powered ? 1 : weapon.Restitution;
                        shot.Velocity = Vector2.Reflect(shot.Velocity, hit.Normal) * carry;
                        PlaySample?.Invoke(weapon.Sound);
                    }
                }
            }
            if (shot.Recalling && Arena.Delta(shot.Position, shot.Owner.Position).Length() <= weapon.Radius + Motion.Arena.Radius)
            {
                shot.Owner.CatchHook();
                Impact?.Invoke(shot.Position, shot.Owner.Seat, ImpactKind.Collect);
                PlayCue?.Invoke(Cue.Collect);
                return false;
            }
            if (Arena.Delta(shot.Position, target.Position).Length() > weapon.Radius + Motion.Arena.Radius) continue;
            if (Return(shot, target)) return true;
            if (weapon == Weapon.Fuse && target.Shield == 0)
            {
                Plant(shot);
                return true;
            }
            Strike(shot, target);
            return false;
        }
        return true;
    }
}
