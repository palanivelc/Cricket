using System;
using System.Collections.Generic;

namespace PitchAndSky.Core
{
    public sealed class MatchFormat
    {
        public string Id;
        public string Name;
        public int Overs;
        public int Wickets;
        /// <summary>Coins needed to enter (placeholder values, to be balanced).</summary>
        public int EntryFee;

        public int Balls { get { return Overs * 6; } }

        public static readonly MatchFormat[] All =
        {
            new MatchFormat { Id = "quick", Name = "Quick: 1 over, 2 wickets", Overs = 1, Wickets = 2, EntryFee = 50 },
            new MatchFormat { Id = "short", Name = "Short: 2 overs, 3 wickets", Overs = 2, Wickets = 3, EntryFee = 100 },
            new MatchFormat { Id = "classic", Name = "Classic: 5 overs, 5 wickets", Overs = 5, Wickets = 5, EntryFee = 250 },
        };
    }

    public enum Side { Player, Computer }

    public sealed class Innings
    {
        public readonly Side Batting;
        public readonly int MaxBalls;
        public readonly int MaxWickets;
        /// <summary>Runs needed to win, or 0 when batting first.</summary>
        public readonly int Target;

        public int Runs { get; private set; }
        public int Wickets { get; private set; }
        public int LegalBalls { get; private set; }
        public int Fours { get; private set; }
        public int Sixes { get; private set; }
        public int Extras { get; private set; }
        public readonly List<BallOutcome> Log = new List<BallOutcome>();

        public Innings(Side batting, int maxBalls, int maxWickets, int target)
        {
            Batting = batting; MaxBalls = maxBalls; MaxWickets = maxWickets; Target = target;
        }

        public bool IsChase { get { return Target > 0; } }
        public int BallsLeft { get { return MaxBalls - LegalBalls; } }
        public int WicketsLeft { get { return MaxWickets - Wickets; } }
        public int RunsNeeded { get { return IsChase ? Math.Max(0, Target - Runs) : -1; } }

        public bool IsComplete
        {
            get { return Wickets >= MaxWickets || LegalBalls >= MaxBalls || (IsChase && Runs >= Target); }
        }

        /// <summary>Overs in cricket notation, e.g. "1.3" = one over and three balls.</summary>
        public string OversText { get { return (LegalBalls / 6) + "." + (LegalBalls % 6); } }

        public void Record(BallOutcome o)
        {
            if (IsComplete) throw new InvalidOperationException("Innings is already complete");
            Log.Add(o);
            Runs += o.Runs;
            if (o.IsWide) { Extras += o.Runs; return; }
            LegalBalls++;
            if (o.IsWicket) Wickets++;
            if (o.Runs == 4) Fours++;
            if (o.Runs == 6) Sixes++;
        }
    }

    public sealed class MatchResult
    {
        public Side? Winner; // null = tie
        public string Summary;
        public bool PlayerWon { get { return Winner == Side.Player; } }
    }

    /// <summary>A whole match: two innings and the result.</summary>
    public sealed class Match
    {
        public readonly MatchFormat Format;
        public readonly MatchConditions Conditions;
        public readonly Side BatsFirst;
        public Innings First { get; private set; }
        public Innings Second { get; private set; }

        public Match(MatchFormat format, MatchConditions conditions, Side batsFirst)
        {
            Format = format; Conditions = conditions; BatsFirst = batsFirst;
            First = new Innings(batsFirst, format.Balls, format.Wickets, 0);
        }

        public Innings Current { get { return Second ?? First; } }

        public bool IsOver { get { return Second != null && Second.IsComplete; } }

        /// <summary>Call when the current ball is done. Starts the chase when the first innings ends.</summary>
        public void Record(BallOutcome o)
        {
            Current.Record(o);
        }

        public bool NeedsInningsBreak { get { return Second == null && First.IsComplete; } }

        public void StartSecondInnings()
        {
            if (!First.IsComplete) throw new InvalidOperationException("First innings is not complete");
            if (Second != null) return;
            var chaser = First.Batting == Side.Player ? Side.Computer : Side.Player;
            Second = new Innings(chaser, Format.Balls, Format.Wickets, First.Runs + 1);
        }

        public MatchResult Result()
        {
            if (!IsOver) return null;
            var r = new MatchResult();
            string Name(Side s) { return s == Side.Player ? "You" : "Computer"; }
            if (Second.Runs >= Second.Target)
            {
                r.Winner = Second.Batting;
                int w = Second.WicketsLeft;
                r.Summary = Name(Second.Batting) + (Second.Batting == Side.Player ? " win" : " wins") +
                            " by " + w + " wicket" + (w == 1 ? "" : "s");
            }
            else if (Second.Runs == First.Runs)
            {
                r.Winner = null;
                r.Summary = "It's a tie!";
            }
            else
            {
                r.Winner = First.Batting;
                int margin = First.Runs - Second.Runs;
                r.Summary = Name(First.Batting) + (First.Batting == Side.Player ? " win" : " wins") +
                            " by " + margin + " run" + (margin == 1 ? "" : "s");
            }
            return r;
        }
    }
}
