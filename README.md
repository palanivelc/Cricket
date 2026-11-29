# Cricket: Pitch & Sky

An original 3D mobile cricket game for Android, built in Unity. *Working title.*

This is the **first playable prototype**: a full offline match against the computer, with
venue, pitch and weather choices that change how the ball behaves. Art is simple placeholder shapes for now.

**Want to try it?** See [docs/HOW_TO_TRY.md](docs/HOW_TO_TRY.md) (plain steps, no coding).

## What's in the prototype

- Match formats: 1 over / 2 wickets, 2 overs / 3 wickets, 5 overs / 5 wickets.
- Toss, two innings, chase target, result (win by runs or wickets, or tie).
- **Batting:** swipe as the ball arrives. Timing decides how well you hit it; swipe direction picks off side / leg side / straight; swipe up to hit in the air (more runs, more risk). Early shots drift to the leg side, late ones to the off side.
- **Bowling:** choose pace, swing (in or out) or spin (off or leg), tap where the ball should land, then bowl.
- **Conditions:** 4 fictional grounds (Harbour Oval, Old Lantern Ground, Riverside Bowl, Highveld Park), each with its own boundary size and carry.
  Pitch: Flat (batting friendly), Dusty (spin), Hard (pace and bounce). Weather: Sunny, Overcast (swing), Hot & dry (less swing, a bit more spin).
- Coins: entry fee per match, payout after the match, "watch an ad" for coins (2 per day). **Ads are a stub** (no real ad yet) and there is no real coin purchase yet.

## How the code is laid out

| Folder | What it is |
|---|---|
| `Assets/PitchAndSky/Core` | The game rules in plain C#, no Unity needed: ball flight, conditions, shot outcomes, computer bowler/batter, innings and match, coins. |
| `Assets/PitchAndSky/Game` | The Unity side: builds the ground from simple shapes, animates the ball, reads touch input, draws the menus and scoreboard. |
| `Assets/PitchAndSky/Editor` | One-time project setup and the **Pitch & Sky → Build Android APK** menu. |
| `tools/CoreTests` | Automated tests for the rules. Run with `dotnet test tools/CoreTests`. |

The scene is built in code, so there are no hand-made scenes or prefabs to keep in sync yet.
AdMob and Google Play Billing will plug in behind `IAdService` and `IStoreService` in `Core/Economy.cs`.

## Not done yet (next steps)

Real ads (AdMob), coin purchases (Play Billing), upgrades and gear, unlockable venues, proper UI and art, sound, online 1v1.
