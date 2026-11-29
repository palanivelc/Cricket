using System;

namespace PitchAndSky.Core
{
    /// <summary>Random numbers with a seed, so matches can be replayed in tests.</summary>
    public sealed class Rng
    {
        readonly Random _r;
        public Rng(int seed) { _r = new Random(seed); }
        public Rng() { _r = new Random(); }

        /// <summary>Uniform in [0, 1).</summary>
        public float Value() { return (float)_r.NextDouble(); }

        public float Range(float min, float max) { return min + (max - min) * Value(); }

        public int Range(int minInclusive, int maxExclusive) { return _r.Next(minInclusive, maxExclusive); }

        public bool Chance(float p) { return Value() < p; }

        /// <summary>Normally distributed number (mean 0, standard deviation 1).</summary>
        public float Gaussian()
        {
            double u1 = 1.0 - _r.NextDouble();
            double u2 = _r.NextDouble();
            return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2));
        }
    }

    /// <summary>Turns a bowler's plan into the real ball flight.</summary>
    public static class BowlingExecution
    {
        /// <param name="accuracy">0..1, higher means the ball lands closer to the plan.</param>
        public static BallFlight Execute(DeliveryPlan plan, MatchConditions cond, float accuracy, Rng rng)
        {
            var actual = plan.Clone();
            float miss = 1.2f - Clamp01(accuracy); // 0.2 (great) .. 1.2 (wild)
            actual.PitchX += rng.Gaussian() * 0.12f * miss;
            actual.PitchZ += rng.Gaussian() * 0.6f * miss;
            actual.SpeedKph += rng.Gaussian() * 2.5f;

            float swing = 0f, turn = 0f;
            int dir = plan.MovementDirection >= 0 ? 1 : -1;
            switch (plan.Style)
            {
                case BowlingStyle.Swing:
                    swing = dir * rng.Range(0.18f, 0.32f) * cond.SwingFactor;
                    turn = dir * rng.Range(0f, 0.03f);
                    break;
                case BowlingStyle.Spin:
                    swing = rng.Range(-0.03f, 0.03f);
                    turn = dir * rng.Range(0.10f, 0.20f) * cond.SpinFactor;
                    break;
                default:
                    // Pace: a little natural movement, more seam off a hard deck.
                    swing = rng.Range(-0.05f, 0.05f) * cond.SwingFactor;
                    turn = rng.Range(-0.05f, 0.05f) * (cond.Pitch == PitchType.Hard ? 1.4f : 1f);
                    actual.SpeedKph *= cond.Pitch == PitchType.Hard ? 1.03f : 1f;
                    break;
            }
            return new BallFlight(actual, cond, swing, turn);
        }

        static float Clamp01(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
    }

    /// <summary>The computer's bowling brain.</summary>
    public sealed class AiBowler
    {
        public float Accuracy = 0.7f;

        public DeliveryPlan Choose(MatchConditions cond, Rng rng)
        {
            var plan = new DeliveryPlan();
            // Mostly bowl what the conditions favour, sometimes mix it up.
            var favoured = cond.FavouredStyle;
            float roll = rng.Value();
            plan.Style = roll < 0.6f ? favoured : (BowlingStyle)rng.Range(0, 3);
            plan.SpeedKph = DeliveryPlan.DefaultSpeed(plan.Style) + rng.Range(-4f, 4f);
            plan.MovementDirection = rng.Chance(0.6f) ? 1 : -1;

            float lengthRoll = rng.Value();
            if (plan.Style == BowlingStyle.Spin)
            {
                // Spinners toss it up more and rarely bowl short.
                if (lengthRoll < 0.05f) plan.PitchZ = rng.Range(0.8f, 1.4f);
                else if (lengthRoll < 0.45f) plan.PitchZ = rng.Range(2.5f, 4.2f);
                else if (lengthRoll < 0.95f) plan.PitchZ = rng.Range(4.2f, 6.0f);
                else plan.PitchZ = rng.Range(7.5f, 9f);
            }
            else
            {
                if (lengthRoll < 0.1f) plan.PitchZ = rng.Range(0.7f, 1.4f);
                else if (lengthRoll < 0.3f) plan.PitchZ = rng.Range(2.5f, 4.4f);
                else if (lengthRoll < 0.85f) plan.PitchZ = rng.Range(4.8f, 7.2f);
                else plan.PitchZ = rng.Range(8f, 10.5f);
            }

            // Aim around off stump, sometimes straight at the stumps.
            plan.PitchX = rng.Chance(0.35f) ? rng.Range(-0.08f, 0.08f) : rng.Range(0.1f, 0.45f);
            // Pre-compensate a little for movement so it ends up near the stumps.
            if (plan.Style == BowlingStyle.Spin) plan.PitchX -= plan.MovementDirection * 0.12f * cond.SpinFactor;
            if (plan.Style == BowlingStyle.Swing) plan.PitchX -= plan.MovementDirection * 0.15f * cond.SwingFactor;
            return plan;
        }
    }
}
