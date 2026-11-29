using System;

namespace PitchAndSky.Core
{
    public enum BowlingStyle { Pace, Swing, Spin }

    public enum LengthBand { Yorker, Full, Good, Short }

    /// <summary>Simple 3D vector so the core has no Unity dependency.</summary>
    public struct Vec3
    {
        public float X, Y, Z;
        public Vec3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public override string ToString() { return "(" + X.ToString("0.00") + ", " + Y.ToString("0.00") + ", " + Z.ToString("0.00") + ")"; }
    }

    /// <summary>
    /// What the bowler is trying to do. Coordinates (metres):
    /// Z runs down the pitch, with the batter's stumps at Z = 0 and the bowler at about Z = 18.5.
    /// X is sideways; positive X is the batter's off side (screen right from behind the batter,
    /// for a right-handed batter). Y is up.
    /// </summary>
    public sealed class DeliveryPlan
    {
        public BowlingStyle Style;
        /// <summary>Where the ball should bounce: sideways position.</summary>
        public float PitchX;
        /// <summary>Where the ball should bounce: distance in front of the batter's stumps.</summary>
        public float PitchZ;
        public float SpeedKph;
        /// <summary>
        /// Direction of movement: +1 moves towards the off side (away swing / leg-spin),
        /// -1 moves towards the leg side (in-swing / off-spin).
        /// </summary>
        public int MovementDirection = 1;

        public static LengthBand BandFor(float pitchZ)
        {
            if (pitchZ < 1.6f) return LengthBand.Yorker;
            if (pitchZ < 4.5f) return LengthBand.Full;
            if (pitchZ < 7.5f) return LengthBand.Good;
            return LengthBand.Short;
        }

        public LengthBand Band { get { return BandFor(PitchZ); } }

        public static float DefaultSpeed(BowlingStyle style)
        {
            switch (style)
            {
                case BowlingStyle.Spin: return 86f;
                case BowlingStyle.Swing: return 128f;
                default: return 140f;
            }
        }

        public DeliveryPlan Clone()
        {
            return (DeliveryPlan)MemberwiseClone();
        }
    }

    /// <summary>
    /// The actual path of a delivery from the bowler's hand to behind the stumps,
    /// after conditions and the bowler's execution are applied.
    /// Times are in "match seconds" (the game may play them back slower for playability).
    /// </summary>
    public sealed class BallFlight
    {
        public const float ReleaseZ = 18.5f;
        public const float EndZ = -2.0f;
        /// <summary>Where the batter ideally meets the ball, in front of the stumps.</summary>
        public const float ContactZ = 0.8f;
        public const float StumpHalfWidth = 0.115f;
        public const float StumpHeight = 0.71f;
        public const float BallRadius = 0.036f;
        public const float Gravity = 9.81f;
        /// <summary>Beyond this sideways distance at the stumps it is called a wide.</summary>
        public const float WideLimit = 0.95f;

        public readonly DeliveryPlan Plan;
        public readonly float ReleaseX, ReleaseY;
        public readonly float PitchX, PitchZ;
        /// <summary>Sideways curve in the air before bouncing (metres).</summary>
        public readonly float Swing;
        /// <summary>Sideways turn off the pitch, measured at the stumps (metres).</summary>
        public readonly float Turn;
        public readonly float SpeedBefore, SpeedAfter;
        public readonly float TimeToBounce;
        readonly float _vy0, _vyAfter, _vxAfter;

        public BallFlight(DeliveryPlan plan, MatchConditions cond, float swingAmount, float turnAmount)
        {
            Plan = plan;
            ReleaseX = 0.35f;
            ReleaseY = plan.Style == BowlingStyle.Spin ? 1.9f : 2.2f;
            PitchX = plan.PitchX;
            PitchZ = Clamp(plan.PitchZ, 0.3f, 13f);
            Swing = swingAmount;
            Turn = turnAmount;
            SpeedBefore = plan.SpeedKph / 3.6f;
            SpeedAfter = SpeedBefore * cond.PaceRetention;

            float d1 = ReleaseZ - PitchZ;
            TimeToBounce = d1 / SpeedBefore;
            float t1 = TimeToBounce;
            _vy0 = (0.5f * Gravity * t1 * t1 - ReleaseY) / t1;
            float vyAtBounce = _vy0 - Gravity * t1;
            float restitution = 0.55f * cond.BounceFactor * (plan.Style == BowlingStyle.Spin ? 0.95f : 1f);
            _vyAfter = -vyAtBounce * restitution;

            // Sideways speed at the moment of bouncing (carries the swing on),
            // plus turn spread over the trip from the bounce to the stumps.
            float tToStumps = PitchZ / SpeedAfter;
            _vxAfter = (PitchX - ReleaseX + Swing) / t1 + Turn / Math.Max(tToStumps, 0.01f);
        }

        public float TimeAtZ(float z)
        {
            if (z >= PitchZ) return (ReleaseZ - z) / SpeedBefore;
            return TimeToBounce + (PitchZ - z) / SpeedAfter;
        }

        public float TotalTime { get { return TimeAtZ(EndZ); } }

        public float ContactTime { get { return TimeAtZ(ContactZ); } }

        public Vec3 PositionAt(float t)
        {
            if (t <= TimeToBounce)
            {
                float s = TimeToBounce <= 0 ? 1 : t / TimeToBounce;
                float x = ReleaseX + (PitchX - ReleaseX - Swing) * s + Swing * s * s;
                float y = ReleaseY + _vy0 * t - 0.5f * Gravity * t * t;
                float z = ReleaseZ - SpeedBefore * t;
                return new Vec3(x, Math.Max(y, 0f), z);
            }
            float tau = t - TimeToBounce;
            float x2 = PitchX + _vxAfter * tau;
            float y2 = _vyAfter * tau - 0.5f * Gravity * tau * tau;
            float z2 = PitchZ - SpeedAfter * tau;
            return new Vec3(x2, Math.Max(y2, 0f), z2);
        }

        public Vec3 PositionAtZ(float z) { return PositionAt(TimeAtZ(z)); }

        public Vec3 AtStumps { get { return PositionAtZ(0f); } }

        public Vec3 AtContact { get { return PositionAtZ(ContactZ); } }

        public bool WouldHitStumps
        {
            get
            {
                var p = AtStumps;
                return Math.Abs(p.X) < StumpHalfWidth + BallRadius && p.Y < StumpHeight + BallRadius;
            }
        }

        public bool IsWide { get { return Math.Abs(AtStumps.X) > WideLimit; } }

        /// <summary>How much the ball moved sideways overall (metres); used to judge difficulty.</summary>
        public float TotalMovement { get { return Math.Abs(Swing) + Math.Abs(Turn); } }

        public float HeightAtContact { get { return AtContact.Y; } }

        static float Clamp(float v, float lo, float hi) { return v < lo ? lo : v > hi ? hi : v; }
    }
}
