using System;
using System.Numerics;

namespace OctoShoots.Core.Plane;

/// <summary>Planar paddle drag, added mass, and yaw for an elite murkling's two ends.</summary>
public sealed class MagnetMotion
{
    public const float MorphSeconds = 1f, ExtraCurl = 0.1f;
    public const float StrokeSeconds = 0.5f;
    const int MorphTicks = (int)(MorphSeconds * PlaneWorld.TickRate);
    const int StrokeTicks = (int)(StrokeSeconds * PlaneWorld.TickRate);
    const float MaxStroke = 0.86f, AddedMass = 1.15f, BodyDrag = 0.40f;
    const float PaddleDrag = 1.65f, FeatheredArea = 0.07f, Response = 0.30f;
    const float Lever = 0.90f, GyrationRadius = 0.67f;
    public float Curl { get; private set; }
    public float Heading { get; private set; }
    // Signed displacement in metres along the body's local forward axis.
    public Vector2 FinOffset { get; private set; }
    public Vector2 FinThrust { get; private set; }
    public bool CanSwim => !_folding && _morphTick >= MorphTicks;

    bool _folding, _headingSet, _rightPower;
    int _morphTick = MorphTicks, _strokeTick = StrokeTicks;
    float _fromCurl, _yawRate;
    Vector2 _fromFins;
    float _powerTravel, _returnTravel;

    internal void Form(bool folding)
    {
        if (folding != _folding)
        {
            _folding = folding;
            _morphTick = 0;
            _fromCurl = Curl;
            _fromFins = FinOffset;
        }
        if (_morphTick >= MorphTicks) return;
        float t = ++_morphTick / (float)MorphTicks;
        float left = 1f - t;
        // Zero velocity at each endpoint, with a small overshoot before it settles.
        float ease = t * t * (3f - 2f * t + 9f * t * left * left);
        Curl = Math.Clamp(_fromCurl + ((folding ? 1f : 0f) - _fromCurl) * ease, -ExtraCurl, 1f + ExtraCurl);
        float tuck = MathF.Min(t / 0.32f, 1f);
        FinOffset = _fromFins * (1f - tuck * tuck * (3f - 2f * tuck));
        FinThrust = Vector2.Zero;
        _strokeTick = StrokeTicks;
        _powerTravel = _returnTravel = 0f;
    }

    internal Vector2 Swim(Vector2 velocity, Vector2 desired, float size)
    {
        const float dt = PlaneWorld.Dt;
        float area = size * size;
        float mass = AddedMass * area * size;
        float bodyDrag = BodyDrag * area;
        float paddleDrag = PaddleDrag * area;
        float lever = Lever * size;
        AimFirst(desired);
        var forward = new Vector2(MathF.Sin(Heading), MathF.Cos(Heading));
        float axial = Vector2.Dot(velocity, forward);
        float leftFlow = axial + lever * _yawRate;
        float rightFlow = axial - lever * _yawRate;
        if (_strokeTick >= StrokeTicks)
        {
            _rightPower = !_rightPower;
            _strokeTick = 0;
            _returnTravel = _powerTravel;
            float targetSpeed = MathF.Max(0f, Vector2.Dot(desired, forward));
            float force = MathF.Max(0f, mass * (targetSpeed - axial) / Response + bodyDrag * axial * velocity.Length());
            float powerFlow = _rightPower ? rightFlow : leftFlow;
            float returnFlow = _rightPower ? leftFlow : rightFlow;
            _powerTravel = StrokeTravel(force / paddleDrag, powerFlow, returnFlow, _returnTravel, MaxStroke * size);
        }
        float middle = (_strokeTick + 0.5f) / StrokeTicks;
        float speed = MathF.PI / (2f * StrokeSeconds) * MathF.Sin(MathF.PI * middle);
        float powerFlowNow = (_rightPower ? rightFlow : leftFlow) - _powerTravel * speed;
        float returnFlowNow = (_rightPower ? leftFlow : rightFlow) + _returnTravel * speed;
        float power = paddleDrag * WaterReaction(powerFlowNow);
        float recovery = paddleDrag * FeatheredArea * WaterReaction(returnFlowNow);
        FinThrust = _rightPower ? new Vector2(recovery, power) : new Vector2(power, recovery);
        float displacement = 0.5f - 0.5f * MathF.Cos(MathF.PI * ++_strokeTick / StrokeTicks);
        float aft = -_powerTravel * displacement;
        float recovering = -_returnTravel * (1f - displacement);
        FinOffset = _rightPower ? new Vector2(recovering, aft) : new Vector2(aft, recovering);

        float inertia = mass * (GyrationRadius * GyrationRadius * area);
        Turn(desired, (FinThrust.X - FinThrust.Y) * lever / inertia);
        var drag = -velocity * (bodyDrag * velocity.Length());
        return velocity + (forward * (power + recovery) + drag) * (dt / mass);
    }

    internal Vector2 Hold(Vector2 velocity, Vector2 facing)
    {
        AimFirst(facing);
        Turn(facing, 0f);
        FinThrust = Vector2.Zero;
        if (!CanSwim) return Curl >= 0.94f || velocity.LengthSquared() < 0.0009f
            ? Vector2.Zero : velocity / (1f + 16f * PlaneWorld.Dt);
        return velocity;
    }

    internal void Rest()
    {
        Form(false);
        FinThrust = Vector2.Zero;
        if (!CanSwim) return;
        FinOffset *= 1f - 10f * PlaneWorld.Dt;
        _strokeTick = StrokeTicks;
        _powerTravel = _returnTravel = 0f;
        Turn(Vector2.Zero, 0f);
    }

    void AimFirst(Vector2 direction)
    {
        if (_headingSet || direction == Vector2.Zero) return;
        _headingSet = true;
        Heading = MathF.Atan2(direction.X, direction.Y);
    }

    void Turn(Vector2 direction, float paddleAcceleration)
    {
        // Steering stabilizes yaw while the alternating off-centre strokes still rock the body.
        float error = direction == Vector2.Zero ? 0f :
            MathF.IEEERemainder(MathF.Atan2(direction.X, direction.Y) - Heading, MathF.Tau);
        _yawRate += (22f * error - 10f * _yawRate + paddleAcceleration) * PlaneWorld.Dt;
        Heading = MathF.IEEERemainder(Heading + _yawRate * PlaneWorld.Dt, MathF.Tau);
    }

    static float WaterReaction(float speed) => -speed * MathF.Abs(speed);

    static float StrokeTravel(float required, float powerFlow, float returnFlow, float recoveryTravel, float max)
    {
        // Invert the mean quadratic drag at the current flow to budget the next half-stroke.
        const int samples = 6;
        float low = 0f, high = max;
        if (required == 0f) return low;
        for (int i = 0; i < 10; i++)
        {
            float travel = (low + high) * 0.5f, force = 0f;
            for (int n = 0; n < samples; n++)
            {
                float phase = (n + 0.5f) / samples;
                float speed = MathF.PI / (2f * StrokeSeconds) * MathF.Sin(MathF.PI * phase);
                force += WaterReaction(powerFlow - travel * speed) + FeatheredArea * WaterReaction(returnFlow + recoveryTravel * speed);
            }
            if (force < required * samples) low = travel;
            else high = travel;
        }
        return (low + high) * 0.5f;
    }
}

public sealed partial class PlaneWorld
{
    void StepMagnet(Murkling m)
    {
        var p = Player;
        var to = p.Position - m.Position;
        float distance = to.Length();
        var dir = SafeNormalize(to);
        float reach = MurkStrikeTuning.PullReach(m.Full);
        float sense = MathF.Max(m.Sense, reach + MurkStrikeTuning.SuckSense);
        bool blind = Unseen || Charmed(m);
        var light = m.LockedLight ?? SeekLight(m.Position, sense, blind: blind);
        bool seesHer = m.LockedLight is not null ? light?.Owner == Her
            : !blind && distance < sense && (Options.Glow || light?.Owner == Her);
        // (0.354.0) Touching its shell: her pull pressed her against it and the smaller shell along. (0.404.0) Her bell, as drawn.
        bool touching = distance < OffHer(m) + 0.02f;
        bool folding = seesHer && (touching || distance < reach && LineOfSight(m.Position, p.Position));
        var motion = m.Magnet ??= new MagnetMotion();
        if (folding)
        {
            motion.Form(true);
            m.Target = p.Position;
            // Folded, the shell holds station and turns its opening toward her.
            m.Velocity = motion.Hold(m.Velocity, dir);
            Move(ref m.Position, ref m.Velocity, m.Body, report: false);
            if (touching)
            {
                if (HurtBy(m, BlightTuning.ContactDamage * MurklingDamageScale(m), dir))
                    Push(dir * MurkStrikeTuning.SuckShove);
                var outward = dir * (MathF.Max(OffHer(m) - distance, 0f) / Dt);
                Move(ref p.Position, ref outward, Radius, report: false, soft: true);
                return;
            }

            m.Sucking = true;
            float near = 1f - MathF.Min(MathF.Max(distance - m.Radius, 0f) / (reach - m.Full), 1f);
            float strength = MathF.Max(MurkStrikeTuning.SuckSpeed, CruiseSpeed * MurkStrikeTuning.SuckOverSwim / MurkStrikeTuning.SuckLeast);
            var pull = -dir * strength * MurkStrikeTuning.PullScale(m.Full) * (MurkStrikeTuning.SuckLeast + (1f - MurkStrikeTuning.SuckLeast) * near);
            Move(ref p.Position, ref pull, Radius, report: false, soft: true);
            return;
        }

        m.Target = seesHer ? p.Position : light?.Position ?? m.Home ?? m.Position;
        var toward = m.Target - m.Position;
        float grab = m.Radius + BlightTuning.Grab;
        if (!seesHer && light is { Drinkable: true } && toward.LengthSquared() < grab * grab)
        {
            m.Feeding = light;
            m.Light = null;
            m.ClingOffset = -toward;
            m.Velocity = Vector2.Zero;
            motion.Rest();
            return;
        }
        var course = seesHer ? WayToHer(m.Position) : SafeNormalize(toward);
        if (light is null && !seesHer && toward.LengthSquared() < m.HomeRadius * m.HomeRadius)
            course = Vector2.Zero;
        motion.Form(false);
        MoveMagnet(m, motion, course * MurkSwimSpeed(m));
    }

    float MoveMagnet(Murkling m, MagnetMotion motion, Vector2 desired)
    {
        m.Velocity = motion.CanSwim ? motion.Swim(m.Velocity, desired, m.Full) : motion.Hold(m.Velocity, desired);
        float intended = m.Velocity.Length() * Dt;
        Move(ref m.Position, ref m.Velocity, m.Body, report: false);
        return intended;
    }
}
