using PitchAndSky.Core;
using UnityEngine;

namespace PitchAndSky.Game
{
    /// <summary>Saves coins and ad counts on the phone using Unity's PlayerPrefs.</summary>
    public sealed class PlayerPrefsStore : IKeyValueStore
    {
        public int GetInt(string key, int fallback) { return PlayerPrefs.GetInt(key, fallback); }
        public void SetInt(string key, int value) { PlayerPrefs.SetInt(key, value); PlayerPrefs.Save(); }
        public string GetString(string key, string fallback) { return PlayerPrefs.GetString(key, fallback); }
        public void SetString(string key, string value) { PlayerPrefs.SetString(key, value); PlayerPrefs.Save(); }
    }

    /// <summary>Starts the game in any scene, so there is nothing to set up by hand in the editor.</summary>
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Object.FindAnyObjectByType<GameController>() != null) return;
            var go = new GameObject("Cricket: Pitch & Sky");
            go.AddComponent<GameController>();
        }
    }
}
