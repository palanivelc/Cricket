using System;

namespace PitchAndSky.Core
{
    public enum Dismissal { None, Bowled, Caught, CaughtBehind }

    /// <summary>What the batter tried to do with this ball.</summary>
    public sealed class ShotInput
    {
        /// <summary>False if the batter let the ball go (no tap).</summary>
        public bool Attempted;
        /// <summary>Seconds from the ideal contact moment. Negative = early, positive = late.</summary>
        public float TimingError;
        /// <summary>-1 = leg side, 0 = straight, +1 = off side.</summary>
        public float Direction;
        /// <summary>True for an aerial shot (swipe up): more distance, more risk.</summary>
        public bool Lofted;

        public static ShotInput Leave() { return new ShotInput { Attempted = false }; }
    }

    public sealed class BallOutcome
    {
        public int Runs;
        public bool IsWide;
        public Dismissal Dismissal;
        public bool IsWicket { get { return Dismissal != Dismissal.None; } }
        public bool IsBoundary { get { return Runs == 4 || Runs == 6; } }
        /// <summary>0..1 how sweetly it was hit (negative if missed). For effects and commentary.</summary>
        public float Quality;
        /// <summary>Direction the ball goes after the shot, in degrees. 0 = straight back past the bowler, +90 = square on the off side.</summary>
        public float ExitAngleDeg;
        /// <summary>Distance from the batter where the ball lands (lofted) or stops (along the ground).</summary>
        public float Distance;
        public bool InAir;
        public bool BatMadeContact;
        public string Text;

        public override string ToString() { return Text; }
    }

    /// <summary>Decides what happens to a ball given the flight and the batter's input.</summary>
    public static class ShotResolver
    {
        /// <summary>Base timing window in match seconds (perfect = 0 error, out of window = miss).</summary>
        public const float BaseWindow = 0.075f;
        /// <summary>Beyond this error the batter is treated as not having played at the ball.</summary>
        public const float NoShotError = 0.35f;

        public static float TimingWindow(BallFlight flight, MatchConditions cond, float battingSkill)
        {
            float w = BaseWindow * cond.TimingEase * (0.85f + 0.3f * Clamp01(battingSkill));
            switch (flight.Plan.Band)
            {
                case LengthBand.Yorker: w *= 0.7f; break;
                case LengthBand.Full: w *= 1.1f; break;
                case LengthBand.Good: w *= 0.95f; break;
                case LengthBand.Short: w *= flight.HeightAtContact > 1.2f ? 0.8f : 0.9f; break;
            }
            w /= 1f + 1.2f * flight.TotalMovement;
            // Faster balls give less time to adjust.
            w *= 1.1f - 0.2f * Clamp01((flight.Plan.SpeedKph - 80f) / 70f);
            return w;
        }

        /// <summary>The shot direction that suits this ball: off side for balls outside off, leg side for straight/short.</summary>
        public static float IdealDirection(BallFlight flight)
        {
            float x = flight.AtContact.X;
            float ideal = Clamp(x / 0.45f, -1f, 1f);
            if (flight.Plan.Band == LengthBand.Short && x < 0.3f) ideal = -0.7f; // pull it
            return ideal;
        }

        public static BallOutcome Resolve(BallFlight flight, MatchConditions cond, ShotInput shot, float battingSkill, Rng rng)
        {
            var o = new BallOutcome();
            if (flight.IsWide && (!shot.Attempted || Math.Abs(shot.TimingError) > 0.15f))
            {
                o.IsWide = true; o.Runs = 1; o.Text = "Wide";
                return o;
            }

            bool attempted = shot.Attempted && Math.Abs(shot.TimingError) <= NoShotError;
            if (!attempted)
            {
                if (flight.WouldHitStumps) { o.Dismissal = Dismissal.Bowled; o.Text = "BOWLED! Left it and lost the stumps"; }
                else { o.Text = "Left alone"; }
                o.Quality = -1;
                return o;
            }

            float window = TimingWindow(flight, cond, battingSkill);
            float q = 1f - Math.Abs(shot.TimingError) / window;
            float dirPenalty = Math.Max(0f, Math.Abs(Clamp(shot.Direction, -1, 1) - IdealDirection(flight)) - 0.6f) * 0.5f;
            q -= dirPenalty;
            if (shot.Lofted) q -= 0.05f;
            o.Quality = q;

            if (q < 0f)
            {
                // Missed or edged.
                if (flight.WouldHitStumps && q < -0.15f)
                {
                    o.Dismissal = Dismissal.Bowled;
                    o.Text = shot.TimingError < 0 ? "BOWLED! Too early on the shot" : "BOWLED! Beaten for pace";
                    return o;
                }
                if (q > -0.6f)
                {
                    o.BatMadeContact = true;
                    float movementRisk = 1f + 1.5f * flight.TotalMovement;
                    if (rng.Chance(0.22f * movementRisk))
                    {
                        o.Dismissal = Dismissal.CaughtBehind;
                        o.Text = "CAUGHT BEHIND! Thin edge";
                        o.ExitAngleDeg = 175f; o.Distance = 18f; o.InAir = true;
                        return o;
                    }
                    if (rng.Chance(0.12f))
                    {
                        o.Runs = 4; o.Text = "Edged... and it races away for FOUR";
                        o.ExitAngleDeg = shot.Direction >= 0 ? 150f : -150f; o.Distance = cond.Venue.BoundaryMetres;
                        return o;
                    }
                    o.Runs = rng.Chance(0.4f) ? 1 : 0;
                    o.Text = o.Runs == 1 ? "Inside edge, they scamper one" : "Edged, no run";
                    o.ExitAngleDeg = rng.Range(-160f, 160f); o.Distance = rng.Range(5f, 18f);
                    return o;
                }
                o.Text = flight.WouldHitStumps ? "Beaten! Just over the stumps" : "Played and missed";
                return o;
            }

            o.BatMadeContact = true;
            // Early shots go to the leg side, late shots to the off side.
            float angle = Clamp(shot.Direction, -1, 1) * 75f + shot.TimingError * 250f;
            angle += rng.Gaussian() * 25f * (1f - Math.Min(q, 1f));
            o.ExitAngleDeg = Clamp(angle, -165f, 165f);

            float boundary = cond.Venue.BoundaryMetres;
            if (shot.Lofted)
            {
                o.InAir = true;
                float carry = (35f + 55f * q) * cond.Venue.Carry * (0.9f + 0.2f * Clamp01(battingSkill));
                o.Distance = carry;
                float catchRisk = 0.04f + 0.5f * (1f - q) * (1f - q);
                if (carry < boundary && rng.Chance(catchRisk * 1.5f))
                {
                    o.Dismissal = Dismissal.Caught; o.Text = "CAUGHT! Didn't get hold of that"; return o;
                }
                if (carry >= boundary) { o.Runs = 6; o.Text = q > 0.9f ? "SIX! Out of the middle" : "SIX! Cleared the rope"; return o; }
                if (carry >= boundary * 0.82f) { o.Runs = 4; o.Distance = boundary; o.Text = "FOUR! One bounce over the rope"; return o; }
                o.Runs = rng.Chance(0.5f) ? 2 : 1;
                o.Text = o.Runs == 2 ? "Lofted into the gap, two runs" : "Lofted safely for a single";
                return o;
            }

            // Along the ground.
            if (rng.Chance(0.02f * (1f - q)))
            {
                o.InAir = true; o.Distance = rng.Range(10f, 30f);
                o.Dismissal = Dismissal.Caught; o.Text = "CAUGHT! Uppish drive, taken"; return o;
            }
            if (q > 0.72f && rng.Chance(0.75f)) { o.Runs = 4; o.Distance = boundary; o.Text = "FOUR! Timed to perfection"; return o; }
            if (q > 0.45f)
            {
                float r = rng.Value();
                o.Runs = r < 0.5f ? 2 : r < 0.75f ? 1 : 3;
                o.Distance = boundary * rng.Range(0.6f, 0.9f);
                o.Text = o.Runs + " runs, nicely placed";
                return o;
            }
            if (q > 0.2f) { o.Runs = 1; o.Distance = rng.Range(15f, 35f); o.Text = "Pushed for a single"; return o; }
            o.Runs = rng.Chance(0.3f) ? 1 : 0;
            o.Distance = rng.Range(3f, 15f);
            o.Text = o.Runs == 1 ? "Dabbed, quick single" : "Defended";
            return o;
        }

        internal static float Clamp(float v, float lo, float hi) { return v < lo ? lo : v > hi ? hi : v; }
        internal static float Clamp01(float v) { return Clamp(v, 0f, 1f); }
    }

    /// <summary>The computer's batting brain.</summary>
    public sealed class AiBatter
    {
        /// <summary>0..1. Higher means better timing.</summary>
        public float Skill = 0.5f;

        /// <param name="ballsLeft">Legal balls left in the innings.</param>
        /// <param name="runsNeeded">Runs needed to win, or -1 if batting first.</param>
        public ShotInput Choose(BallFlight flight, MatchConditions cond, int ballsLeft, int runsNeeded, int wicketsLeft, Rng rng)
        {
            var contact = flight.AtContact;
            // Leave balls well outside off that are not hitting the stumps.
            if (!flight.WouldHitStumps && contact.X > 0.55f && rng.Chance(0.6f)) return ShotInput.Leave();

            float window = ShotResolver.TimingWindow(flight, cond, Skill);
            // Spread of timing errors, relative to the window. ~0.95 means the computer connects about 70% of the time.
            float spread = 1.15f - 0.45f * Skill;
            float err = rng.Gaussian() * window * spread;

            float aggression = 0.25f;
            if (runsNeeded > 0 && ballsLeft > 0)
            {
                float rate = runsNeeded / (float)ballsLeft;
                aggression = ShotResolver.Clamp01(0.1f + rate / 3f);
            }
            else if (ballsLeft <= 6) aggression = 0.6f;
            if (wicketsLeft <= 1) aggression *= 0.6f;

            float dir = ShotResolver.Clamp(ShotResolver.IdealDirection(flight) + rng.Gaussian() * 0.3f, -1f, 1f);
            bool lofted = rng.Chance(aggression) && flight.Plan.Band != LengthBand.Yorker;
            return new ShotInput { Attempted = true, TimingError = err, Direction = dir, Lofted = lofted };
        }
    }
}
