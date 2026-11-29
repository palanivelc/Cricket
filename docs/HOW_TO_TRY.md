# How to try Cricket: Pitch & Sky (Windows)

No coding needed. You will install one free program (Unity), open the game folder, and press Play.
Later you can make an APK file to put on an Android phone.

## Part 1: Play it on your PC (about 30–60 minutes, mostly downloading)

1. **Get the game files.** On the GitHub page for this repository, click the green **Code** button, then **Download ZIP**.
   Right-click the downloaded ZIP and choose **Extract All**. Put the folder somewhere easy, such as `Documents\Cricket`.
2. **Install Unity Hub.** Go to <https://unity.com/download> and install **Unity Hub**. Sign in, or make a free Unity account.
   Choose the free **Personal** licence when it asks.
3. **Install the Unity editor.** In Unity Hub, open **Installs**, click **Install Editor**, and pick the newest **Unity 6** version marked **LTS**.
   On the next screen, tick **Android Build Support** (and the two items under it: *OpenJDK* and *Android SDK & NDK Tools*).
   You need Android support only for Part 2, but ticking it now saves a second download.
4. **Open the game.** In Unity Hub, go to **Projects**, click the arrow next to **Add**, choose **Add project from disk**, and select the game folder
   (the one that contains the `Assets` folder). Click the project to open it.
   - If Unity says the project uses a different editor version, choose the Unity 6 version you installed and click **Continue/Change version**.
   - The first opening takes a few minutes while Unity prepares files.
5. **Press Play.** Click the ▶ (Play) button at the top centre of Unity. The game starts in the **Game** tab.
   Click ▶ again to stop. If the picture looks squashed, set the Game tab's size drop-down (top left of the Game tab) to **1920x1080**.

### Controls on PC

| What | Mouse | Keyboard |
|---|---|---|
| Hit the ball | Click as the ball reaches the batter, and drag: right = off side, left = leg side, up = hit in the air | Space = straight, ← / → = leg / off side, ↑ = in the air |
| Bowl | Pick the type of ball, click on the pitch where it should land, then click **BOWL** | – |
| Back to menu | – | Esc |

On a phone you do the same with your finger (swipe instead of drag).

## Part 2: Put it on an Android phone

1. In Unity, open the top menu **Pitch & Sky → Build Android APK**. Wait (the first build can take 10–20 minutes).
2. A folder opens with **CricketPitchAndSky.apk**.
3. Copy that file to your phone (USB cable, Google Drive, or email it to yourself).
4. On the phone, tap the file. Android asks to allow installs from that app (Files/Drive/Gmail): allow it, then tap **Install**.

If Unity says Android support is missing, open Unity Hub → **Installs** → the cog next to your Unity version → **Add modules** → tick **Android Build Support**.

## What to look out for when you play

- Does batting timing feel too easy or too hard?
- Do the pitch and weather choices feel different? (Dusty = big spin, Overcast = swing, Hard = bounce, Flat = easy runs.)
- Is the bowling (tap where it lands) fun, or would you prefer something else?

Send any thoughts back in the project thread.
