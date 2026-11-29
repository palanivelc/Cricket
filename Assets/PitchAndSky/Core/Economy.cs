using System;

namespace PitchAndSky.Core
{
    /// <summary>Somewhere to save small values. The game uses Unity's PlayerPrefs; tests use memory.</summary>
    public interface IKeyValueStore
    {
        int GetInt(string key, int fallback);
        void SetInt(string key, int value);
        string GetString(string key, string fallback);
        void SetString(string key, string value);
    }

    public sealed class MemoryStore : IKeyValueStore
    {
        readonly System.Collections.Generic.Dictionary<string, string> _d = new System.Collections.Generic.Dictionary<string, string>();
        public int GetInt(string key, int fallback) { string s; return _d.TryGetValue(key, out s) ? int.Parse(s) : fallback; }
        public void SetInt(string key, int value) { _d[key] = value.ToString(); }
        public string GetString(string key, string fallback) { string s; return _d.TryGetValue(key, out s) ? s : fallback; }
        public void SetString(string key, string value) { _d[key] = value; }
    }

    /// <summary>
    /// The player's coins. All numbers here are first guesses, to be balanced later.
    /// </summary>
    public sealed class Wallet
    {
        public const int StartingCoins = 500;
        const string Key = "coins";
        readonly IKeyValueStore _store;

        public Wallet(IKeyValueStore store) { _store = store; }

        public int Coins { get { return _store.GetInt(Key, StartingCoins); } }

        public bool CanAfford(int amount) { return Coins >= amount; }

        public bool TrySpend(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (!CanAfford(amount)) return false;
            _store.SetInt(Key, Coins - amount);
            return true;
        }

        public void Add(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            _store.SetInt(Key, Coins + amount);
        }
    }

    public static class MatchRewards
    {
        /// <summary>Coins paid out after a match (the entry fee was already taken).</summary>
        public static int Payout(MatchFormat format, MatchResult result, Innings playerBatting)
        {
            int baseCoins;
            if (result.Winner == null) baseCoins = format.EntryFee;          // tie: money back
            else if (result.PlayerWon) baseCoins = format.EntryFee * 2;      // win: double
            else baseCoins = format.EntryFee / 5;                            // loss: small consolation
            int bonus = playerBatting == null ? 0 : playerBatting.Sixes * 5 + playerBatting.Fours * 2;
            return baseCoins + bonus;
        }
    }

    /// <summary>Limits rewarded ads to a number per day (2 agreed).</summary>
    public sealed class RewardedAdAllowance
    {
        public const int PerDay = 2;
        public const int CoinsPerAd = 50;
        readonly IKeyValueStore _store;

        public RewardedAdAllowance(IKeyValueStore store) { _store = store; }

        static string Today(DateTime now) { return now.ToString("yyyy-MM-dd"); }

        public int RemainingToday(DateTime now)
        {
            if (_store.GetString("ads_day", "") != Today(now)) return PerDay;
            return Math.Max(0, PerDay - _store.GetInt("ads_count", 0));
        }

        public void RecordWatched(DateTime now)
        {
            if (_store.GetString("ads_day", "") != Today(now))
            {
                _store.SetString("ads_day", Today(now));
                _store.SetInt("ads_count", 0);
            }
            _store.SetInt("ads_count", _store.GetInt("ads_count", 0) + 1);
        }
    }

    /// <summary>Ad provider. AdMob goes behind this later; the prototype uses a stub.</summary>
    public interface IAdService
    {
        bool IsRewardedReady { get; }
        /// <summary>Show a rewarded ad; calls back with true if the player earned the reward.</summary>
        void ShowRewarded(Action<bool> onDone);
    }

    /// <summary>Coin purchases. Google Play Billing goes behind this later.</summary>
    public interface IStoreService
    {
        void BuyCoins(string productId, Action<bool, int> onDone);
    }

    /// <summary>Stub ad service: always "plays" instantly and grants the reward. Replace with AdMob.</summary>
    public sealed class StubAdService : IAdService
    {
        public bool IsRewardedReady { get { return true; } }
        public void ShowRewarded(Action<bool> onDone) { onDone(true); }
    }

    /// <summary>
    /// Player skill levels. Gear (bat, ball, gloves, pads, helmet) and upgrades will raise these.
    /// For now they are fixed starting values.
    /// </summary>
    public sealed class PlayerProfile
    {
        public float BattingSkill = 0.5f;
        public float BowlingAccuracy = 0.75f;
    }
}
