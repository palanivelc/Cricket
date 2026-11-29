using System;
using NUnit.Framework;
using PitchAndSky.Core;

namespace PitchAndSky.Tests
{
    public class FlightTests
    {
        static MatchConditions Neutral() { return new MatchConditions(Venue.All[0], PitchType.Flat, Weather.Sunny); }

        static DeliveryPlan Plan(float x, float z, BowlingStyle s = BowlingStyle.Pace)
        {
            return new DeliveryPlan { Style = s, PitchX = x, PitchZ = z, SpeedKph = DeliveryPlan.DefaultSpeed(s) };
        }

        [Test]
        public void BallBouncesWhereThePlanSays()
        {
            var f = new BallFlight(Plan(0.2f, 6f), Neutral(), 0f, 0f);
            var p = f.PositionAt(f.TimeToBounce);
            Assert.That(p.Z, Is.EqualTo(6f).Within(0.01f));
            Assert.That(p.X, Is.EqualTo(0.2f).Within(0.01f));
            Assert.That(p.Y, Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void ReleaseIsAtTheBowlerEnd()
        {
            var f = new BallFlight(Plan(0f, 6f), Neutral(), 0f, 0f);
            var p = f.PositionAt(0f);
            Assert.That(p.Z, Is.EqualTo(BallFlight.ReleaseZ).Within(0.01f));
            Assert.That(p.Y, Is.GreaterThan(1.5f));
        }

        [Test]
        public void ShortBallComesThroughHigherThanGoodLength()
        {
            var good = new BallFlight(Plan(0f, 6f), Neutral(), 0f, 0f);
            var shortBall = new BallFlight(Plan(0f, 10f), Neutral(), 0f, 0f);
            Assert.That(shortBall.HeightAtContact, Is.GreaterThan(good.HeightAtContact + 0.3f));
        }

        [Test]
        public void StraightYorkerHitsTheStumps()
        {
            var f = new BallFlight(Plan(0.1f, 0.9f), Neutral(), 0f, 0f);
            Assert.That(f.WouldHitStumps, Is.True, f.AtStumps.ToString());
        }

        [Test]
        public void WideOutsideOffIsAWide()
        {
            var f = new BallFlight(Plan(1.3f, 6f), Neutral(), 0f, 0f);
            Assert.That(f.IsWide, Is.True);
            Assert.That(f.WouldHitStumps, Is.False);
        }

        [Test]
        public void SpinTurnsTowardsItsDirection()
        {
            var straight = new BallFlight(Plan(0f, 4f, BowlingStyle.Spin), Neutral(), 0f, 0f);
            var turned = new BallFlight(Plan(0f, 4f, BowlingStyle.Spin), Neutral(), 0f, 0.3f);
            Assert.That(turned.AtStumps.X - straight.AtStumps.X, Is.EqualTo(0.3f).Within(0.01f));
        }

        [Test]
        public void ContactComesBeforeTheBallPassesTheStumps()
        {
            var f = new BallFlight(Plan(0f, 6f), Neutral(), 0f, 0f);
            Assert.That(f.ContactTime, Is.LessThan(f.TimeAtZ(0f)));
            Assert.That(f.TotalTime, Is.GreaterThan(f.TimeAtZ(0f)));
            // A 140 kph ball reaches the batter in roughly half a second.
            Assert.That(f.ContactTime, Is.InRange(0.4f, 0.6f));
        }
    }

    public class ConditionsTests
    {
        [Test]
        public void OvercastSwingsMoreThanSunny()
        {
            var v = Venue.All[0];
            Assert.That(new MatchConditions(v, PitchType.Flat, Weather.Overcast).SwingFactor,
                Is.GreaterThan(new MatchConditions(v, PitchType.Flat, Weather.Sunny).SwingFactor));
        }

        [Test]
        public void DustyTurnsMost()
        {
            var v = Venue.All[0];
            float dusty = new MatchConditions(v, PitchType.Dusty, Weather.Sunny).SpinFactor;
            Assert.That(dusty, Is.GreaterThan(new MatchConditions(v, PitchType.Flat, Weather.Sunny).SpinFactor));
            Assert.That(dusty, Is.GreaterThan(new MatchConditions(v, PitchType.Hard, Weather.Sunny).SpinFactor));
        }

        [Test]
        public void HardBouncesMoreAndFlatIsEasiestToBat()
        {
            var v = Venue.All[0];
            var hard = new MatchConditions(v, PitchType.Hard, Weather.Sunny);
            var flat = new MatchConditions(v, PitchType.Flat, Weather.Sunny);
            var dusty = new MatchConditions(v, PitchType.Dusty, Weather.Sunny);
            Assert.That(hard.BounceFactor, Is.GreaterThan(flat.BounceFactor));
            Assert.That(hard.PaceRetention, Is.GreaterThan(flat.PaceRetention));
            Assert.That(flat.TimingEase, Is.GreaterThan(hard.TimingEase));
            Assert.That(flat.TimingEase, Is.GreaterThan(dusty.TimingEase));
        }

        [Test]
        public void ComputerPrefersSpinOnDustyAndSwingWhenOvercast()
        {
            var v = Venue.All[0];
            Assert.That(new MatchConditions(v, PitchType.Dusty, Weather.Sunny).FavouredStyle, Is.EqualTo(BowlingStyle.Spin));
            Assert.That(new MatchConditions(v, PitchType.Flat, Weather.Overcast).FavouredStyle, Is.EqualTo(BowlingStyle.Swing));
            Assert.That(new MatchConditions(v, PitchType.Hard, Weather.HotAndDry).FavouredStyle, Is.EqualTo(BowlingStyle.Pace));
        }
    }

    public class ShotTests
    {
        static MatchConditions Neutral() { return new MatchConditions(Venue.All[0], PitchType.Flat, Weather.Sunny); }

        static BallFlight GoodBall(float x = 0.15f)
        {
            return new BallFlight(new DeliveryPlan { Style = BowlingStyle.Pace, PitchX = x, PitchZ = 5.5f, SpeedKph = 135 }, Neutral(), 0, 0);
        }

        [Test]
        public void PerfectTimingNeverGetsOutOnTheGroundMostly()
        {
            var rng = new Rng(1);
            int runs = 0, outs = 0;
            for (int i = 0; i < 500; i++)
            {
                var o = ShotResolver.Resolve(GoodBall(), Neutral(),
                    new ShotInput { Attempted = true, TimingError = 0, Direction = 0.3f }, 0.5f, rng);
                runs += o.Runs; if (o.IsWicket) outs++;
            }
            Assert.That(runs / 500f, Is.GreaterThan(2.5f));
            Assert.That(outs, Is.LessThan(5));
        }

        [Test]
        public void TerribleTimingRarelyScores()
        {
            var rng = new Rng(2);
            int runs = 0;
            for (int i = 0; i < 500; i++)
            {
                var o = ShotResolver.Resolve(GoodBall(), Neutral(),
                    new ShotInput { Attempted = true, TimingError = 0.25f, Direction = 0.3f }, 0.5f, rng);
                runs += o.Runs;
            }
            Assert.That(runs / 500f, Is.LessThan(1f));
        }

        [Test]
        public void LeavingAStraightBallIsBowled()
        {
            var f = new BallFlight(new DeliveryPlan { Style = BowlingStyle.Pace, PitchX = 0.05f, PitchZ = 1f, SpeedKph = 140 }, Neutral(), 0, 0);
            Assume.That(f.WouldHitStumps);
            var o = ShotResolver.Resolve(f, Neutral(), ShotInput.Leave(), 0.5f, new Rng(3));
            Assert.That(o.Dismissal, Is.EqualTo(Dismissal.Bowled));
        }

        [Test]
        public void LeavingAWideGivesARun()
        {
            var f = new BallFlight(new DeliveryPlan { Style = BowlingStyle.Pace, PitchX = 1.4f, PitchZ = 6f, SpeedKph = 140 }, Neutral(), 0, 0);
            var o = ShotResolver.Resolve(f, Neutral(), ShotInput.Leave(), 0.5f, new Rng(3));
            Assert.That(o.IsWide, Is.True);
            Assert.That(o.Runs, Is.EqualTo(1));
        }

        [Test]
        public void EarlyShotsGoLegSideLateShotsOffSide()
        {
            var rng = new Rng(4);
            float early = 0, late = 0;
            for (int i = 0; i < 200; i++)
            {
                early += ShotResolver.Resolve(GoodBall(), Neutral(), new ShotInput { Attempted = true, TimingError = -0.02f }, 0.5f, rng).ExitAngleDeg;
                late += ShotResolver.Resolve(GoodBall(), Neutral(), new ShotInput { Attempted = true, TimingError = 0.02f }, 0.5f, rng).ExitAngleDeg;
            }
            Assert.That(early, Is.LessThan(late));
        }

        [Test]
        public void TimingWindowIsWiderOnFlatPitch()
        {
            var v = Venue.All[0];
            var flat = new MatchConditions(v, PitchType.Flat, Weather.Sunny);
            var hard = new MatchConditions(v, PitchType.Hard, Weather.Sunny);
            var f = GoodBall();
            Assert.That(ShotResolver.TimingWindow(f, flat, 0.5f), Is.GreaterThan(ShotResolver.TimingWindow(f, hard, 0.5f)));
        }
    }

    public class MatchTests
    {
        static BallOutcome Runs(int r) { return new BallOutcome { Runs = r, Text = r.ToString() }; }
        static BallOutcome Out() { return new BallOutcome { Dismissal = Dismissal.Bowled, Text = "W" }; }

        [Test]
        public void InningsEndsAfterAllBalls()
        {
            var inn = new Innings(Side.Player, 6, 2, 0);
            for (int i = 0; i < 6; i++) inn.Record(Runs(1));
            Assert.That(inn.IsComplete);
            Assert.That(inn.Runs, Is.EqualTo(6));
            Assert.That(inn.OversText, Is.EqualTo("1.0"));
        }

        [Test]
        public void WidesDoNotCountAsBalls()
        {
            var inn = new Innings(Side.Player, 6, 2, 0);
            inn.Record(new BallOutcome { IsWide = true, Runs = 1 });
            Assert.That(inn.LegalBalls, Is.EqualTo(0));
            Assert.That(inn.Runs, Is.EqualTo(1));
            Assert.That(inn.Extras, Is.EqualTo(1));
        }

        [Test]
        public void InningsEndsWhenAllOut()
        {
            var inn = new Innings(Side.Player, 6, 2, 0);
            inn.Record(Out()); inn.Record(Out());
            Assert.That(inn.IsComplete);
            Assert.Throws<InvalidOperationException>(() => inn.Record(Runs(1)));
        }

        [Test]
        public void ChaseWinsByWickets()
        {
            var m = new Match(MatchFormat.All[0], new MatchConditions(Venue.All[0], PitchType.Flat, Weather.Sunny), Side.Computer);
            for (int i = 0; i < 6; i++) m.Record(Runs(1)); // computer 6
            Assert.That(m.NeedsInningsBreak);
            m.StartSecondInnings();
            Assert.That(m.Current.Target, Is.EqualTo(7));
            m.Record(Out());
            m.Record(Runs(6));
            m.Record(Runs(1));
            Assert.That(m.IsOver);
            var r = m.Result();
            Assert.That(r.PlayerWon);
            Assert.That(r.Summary, Is.EqualTo("You win by 1 wicket"));
        }

        [Test]
        public void DefendWinsByRunsAndTie()
        {
            var cond = new MatchConditions(Venue.All[0], PitchType.Flat, Weather.Sunny);
            var m = new Match(MatchFormat.All[0], cond, Side.Player);
            for (int i = 0; i < 6; i++) m.Record(Runs(2)); // 12
            m.StartSecondInnings();
            for (int i = 0; i < 6; i++) m.Record(Runs(1)); // 6
            Assert.That(m.Result().Summary, Is.EqualTo("You win by 6 runs"));

            var t = new Match(MatchFormat.All[0], cond, Side.Player);
            for (int i = 0; i < 6; i++) t.Record(Runs(1));
            t.StartSecondInnings();
            for (int i = 0; i < 6; i++) t.Record(Runs(1));
            Assert.That(t.Result().Winner, Is.Null);
        }
    }

    public class EconomyTests
    {
        [Test]
        public void WalletSpendsAndEarns()
        {
            var w = new Wallet(new MemoryStore());
            Assert.That(w.Coins, Is.EqualTo(Wallet.StartingCoins));
            Assert.That(w.TrySpend(100), Is.True);
            Assert.That(w.TrySpend(100000), Is.False);
            w.Add(30);
            Assert.That(w.Coins, Is.EqualTo(Wallet.StartingCoins - 70));
        }

        [Test]
        public void TwoAdsPerDay()
        {
            var a = new RewardedAdAllowance(new MemoryStore());
            var day1 = new DateTime(2026, 11, 29, 10, 0, 0);
            Assert.That(a.RemainingToday(day1), Is.EqualTo(2));
            a.RecordWatched(day1); a.RecordWatched(day1);
            Assert.That(a.RemainingToday(day1), Is.EqualTo(0));
            Assert.That(a.RemainingToday(day1.AddDays(1)), Is.EqualTo(2));
        }

        [Test]
        public void WinPaysMoreThanLoss()
        {
            var f = MatchFormat.All[1];
            int win = MatchRewards.Payout(f, new MatchResult { Winner = Side.Player }, null);
            int loss = MatchRewards.Payout(f, new MatchResult { Winner = Side.Computer }, null);
            Assert.That(win, Is.GreaterThan(f.EntryFee));
            Assert.That(loss, Is.LessThan(f.EntryFee));
        }
    }

    /// <summary>Plays many computer-vs-computer innings to check the game is balanced and conditions matter.</summary>
    public class SimulationTests
    {
        static float AverageScore(MatchConditions cond, int seed, out float wicketsPerInnings)
        {
            var rng = new Rng(seed);
            var bowler = new AiBowler();
            var batter = new AiBatter { Skill = 0.5f };
            var fmt = MatchFormat.All[1]; // 2 overs, 3 wickets
            int total = 0, wkts = 0, n = 400;
            for (int i = 0; i < n; i++)
            {
                var inn = new Innings(Side.Computer, fmt.Balls, fmt.Wickets, 0);
                int guard = 0;
                while (!inn.IsComplete && guard++ < 100)
                {
                    var flight = BowlingExecution.Execute(bowler.Choose(cond, rng), cond, bowler.Accuracy, rng);
                    var shot = batter.Choose(flight, cond, inn.BallsLeft, inn.RunsNeeded, inn.WicketsLeft, rng);
                    inn.Record(ShotResolver.Resolve(flight, cond, shot, batter.Skill, rng));
                }
                total += inn.Runs; wkts += inn.Wickets;
            }
            wicketsPerInnings = wkts / (float)n;
            return total / (float)n;
        }

        [Test]
        public void TwoOverScoresAreSensible()
        {
            float w;
            float avg = AverageScore(new MatchConditions(Venue.All[0], PitchType.Flat, Weather.Sunny), 10, out w);
            TestContext.WriteLine("Flat/Sunny 2-over average: " + avg + " runs, " + w + " wickets");
            Assert.That(avg, Is.InRange(10f, 30f));
            Assert.That(w, Is.InRange(0.5f, 2.8f));
        }

        [Test]
        public void FlatPitchScoresMoreThanDustyOvercast()
        {
            float w1, w2;
            float flat = AverageScore(new MatchConditions(Venue.All[0], PitchType.Flat, Weather.Sunny), 11, out w1);
            float tough = AverageScore(new MatchConditions(Venue.All[0], PitchType.Dusty, Weather.Overcast), 11, out w2);
            TestContext.WriteLine("Flat " + flat + "/" + w1 + "  Dusty+Overcast " + tough + "/" + w2);
            Assert.That(flat, Is.GreaterThan(tough));
        }
    }
}
