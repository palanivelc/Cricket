using System;

namespace PitchAndSky.Core
{
    public enum PitchType { Flat, Dusty, Hard }

    public enum Weather { Sunny, Overcast, HotAndDry }

    /// <summary>
    /// A fictional ground. Venues are inspired by the feel of famous grounds
    /// but use invented names and layouts (no real stadium names or logos).
    /// </summary>
    public sealed class Venue
    {
        public string Id;
        public string Name;
        public string Blurb;
        /// <summary>Boundary distance from the pitch in metres.</summary>
        public float BoundaryMetres;
        /// <summary>How far the ball carries in the air (1 = normal; thin air / small ground is higher).</summary>
        public float Carry;
        /// <summary>Grass colour as RGB 0..1, used by the game scene.</summary>
        public float GrassR, GrassG, GrassB;
        public bool LockedByDefault;

        public static readonly Venue[] All =
        {
            new Venue
            {
                Id = "harbour", Name = "Harbour Oval",
                Blurb = "Seaside ground with a sea breeze. Balanced, a friend to spinners late on.",
                BoundaryMetres = 68f, Carry = 1.0f, GrassR = 0.30f, GrassG = 0.58f, GrassB = 0.25f
            },
            new Venue
            {
                Id = "lantern", Name = "Old Lantern Ground",
                Blurb = "A historic ground with a gentle slope. The ball likes to move in the air.",
                BoundaryMetres = 64f, Carry = 0.97f, GrassR = 0.26f, GrassG = 0.52f, GrassB = 0.22f
            },
            new Venue
            {
                Id = "riverside", Name = "Riverside Bowl",
                Blurb = "A huge, loud bowl by the river. Long boundaries, sixes must be earned.",
                BoundaryMetres = 74f, Carry = 1.0f, GrassR = 0.34f, GrassG = 0.60f, GrassB = 0.28f
            },
            new Venue
            {
                Id = "highveld", Name = "Highveld Park",
                Blurb = "High up in thin air. The ball flies further and the pitch bounces.",
                BoundaryMetres = 66f, Carry = 1.1f, GrassR = 0.38f, GrassG = 0.55f, GrassB = 0.24f,
                LockedByDefault = true
            },
        };

        public static Venue ById(string id)
        {
            foreach (var v in All) if (v.Id == id) return v;
            return All[0];
        }
    }

    /// <summary>
    /// Everything the player chose before the match that changes how the ball behaves.
    /// </summary>
    public sealed class MatchConditions
    {
        public Venue Venue;
        public PitchType Pitch;
        public Weather Weather;

        public MatchConditions(Venue venue, PitchType pitch, Weather weather)
        {
            Venue = venue ?? throw new ArgumentNullException(nameof(venue));
            Pitch = pitch;
            Weather = weather;
        }

        /// <summary>Multiplier on how much the ball swings in the air.</summary>
        public float SwingFactor
        {
            get
            {
                float w = Weather == Weather.Overcast ? 1.6f : Weather == Weather.HotAndDry ? 0.6f : 1.0f;
                // A grassier, harder deck keeps the shine a little longer.
                float p = Pitch == PitchType.Hard ? 1.1f : 1.0f;
                return w * p;
            }
        }

        /// <summary>Multiplier on how much the ball turns off the pitch.</summary>
        public float SpinFactor
        {
            get
            {
                float p = Pitch == PitchType.Dusty ? 1.8f : Pitch == PitchType.Hard ? 0.7f : 0.9f;
                float w = Weather == Weather.HotAndDry ? 1.2f : 1.0f;
                return p * w;
            }
        }

        /// <summary>How sharply the ball bounces up after pitching.</summary>
        public float BounceFactor
        {
            get { return Pitch == PitchType.Hard ? 1.25f : Pitch == PitchType.Dusty ? 0.9f : 1.0f; }
        }

        /// <summary>How much pace the ball keeps after bouncing.</summary>
        public float PaceRetention
        {
            get { return Pitch == PitchType.Hard ? 0.95f : Pitch == PitchType.Dusty ? 0.84f : 0.9f; }
        }

        /// <summary>
        /// Widens (above 1) or narrows (below 1) the batter's timing window.
        /// Flat pitches are batting friendly.
        /// </summary>
        public float TimingEase
        {
            get
            {
                float p = Pitch == PitchType.Flat ? 1.25f : Pitch == PitchType.Hard ? 0.95f : 0.92f;
                float w = Weather == Weather.Overcast ? 0.95f : 1.0f;
                return p * w;
            }
        }

        public string Describe()
        {
            string pitch = Pitch == PitchType.Flat ? "Flat pitch: good for batting"
                : Pitch == PitchType.Dusty ? "Dusty pitch: spinners get big turn"
                : "Hard pitch: extra pace and bounce";
            string weather = Weather == Weather.Overcast ? "Overcast: the ball swings"
                : Weather == Weather.HotAndDry ? "Hot and dry: less swing, a bit more spin"
                : "Sunny: normal conditions";
            return pitch + ". " + weather + ".";
        }

        /// <summary>The bowling style that suits these conditions best (used by the computer).</summary>
        public BowlingStyle FavouredStyle
        {
            get
            {
                float pace = Pitch == PitchType.Hard ? 1.3f : 1.0f;
                float swing = SwingFactor;
                float spin = SpinFactor;
                if (spin >= swing && spin >= pace) return BowlingStyle.Spin;
                if (swing >= pace) return BowlingStyle.Swing;
                return BowlingStyle.Pace;
            }
        }
    }
}
