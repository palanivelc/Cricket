using System;
using System.Collections;
using System.Collections.Generic;
using PitchAndSky.Core;
using UnityEngine;

namespace PitchAndSky.Game
{
    /// <summary>
    /// Runs the whole prototype: menus, toss, each ball, and the result.
    /// The screens use Unity's simple built-in GUI for now; a proper UI comes with the art pass.
    /// </summary>
    public sealed class GameController : MonoBehaviour
    {
        /// <summary>Match seconds per real second. Below 1 slows the ball down so it is playable on a phone.</summary>
        const float Playback = 0.6f;
        /// <summary>
        /// Human timing help: a person's tap is judged as if it were this much closer to perfect.
        /// Fingers on glass are less precise than the computer, so this keeps batting fun. Tune by feel.
        /// </summary>
        const float PlayerTimingAssist = 0.5f;

        enum ScreenState { Menu, Setup, Toss, Playing, InningsBreak, Result }

        ScreenState _screen = ScreenState.Menu;
        Camera _cam;
        Light _sun;
        readonly Field _field = new Field();
        readonly Rng _rng = new Rng();
        Wallet _wallet;
        RewardedAdAllowance _ads;
        IAdService _adService;
        readonly PlayerProfile _profile = new PlayerProfile();
        readonly AiBowler _aiBowler = new AiBowler();
        readonly AiBatter _aiBatter = new AiBatter();

        // Setup choices.
        int _formatIdx, _venueIdx, _pitchIdx, _weatherIdx;
        MatchConditions _cond;
        Match _match;
        MatchResult _result;
        int _payout;
        string _tossText;
        bool _playerWonToss, _tossDone;

        // Ball state.
        bool _ballInProgress;
        float _ballT;
        string _bigText = "", _status = "";
        float _bigTextUntil;
        readonly List<string> _recent = new List<string>();

        // Batting input.
        bool _acceptShot, _pressed, _released, _keyboardShot;
        float _pressMatchT, _pressRealT, _keyDir;
        bool _keyLofted;
        Vector2 _pressPos, _dragPos;

        // Bowling input.
        BowlingStyle _bowlStyle = BowlingStyle.Pace;
        int _moveDir = 1;
        bool _targetSet;
        Vector2 _target;

        // Camera.
        static readonly Vector3 BatCamPos = new Vector3(0f, 2.6f, -8f);
        static readonly Vector3 BatCamLook = new Vector3(0f, 0.6f, 11f);
        float _orbit;

        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            var store = new PlayerPrefsStore();
            _wallet = new Wallet(store);
            _ads = new RewardedAdAllowance(store);
            _adService = new StubAdService();
            SetUpCameraAndLight();
            _cond = BuildConditions();
            _field.Build(_cond, _cam, _sun);
        }

        void SetUpCameraAndLight()
        {
            _cam = Camera.main;
            if (_cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                _cam = camGo.AddComponent<Camera>();
            }
            _cam.fieldOfView = 50f;
            _cam.nearClipPlane = 0.1f;
            _cam.farClipPlane = 600f;

            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { _sun = l; break; }
            if (_sun == null)
            {
                _sun = new GameObject("Sun").AddComponent<Light>();
                _sun.type = LightType.Directional;
            }
            _sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            _sun.shadows = LightShadows.Soft;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        }

        MatchConditions BuildConditions()
        {
            return new MatchConditions(Venue.All[_venueIdx], (PitchType)_pitchIdx, (Weather)_weatherIdx);
        }

        // ---------------------------------------------------------------- flow

        void StartMatchAfterToss(Side batsFirst)
        {
            _match = new Match(MatchFormat.All[_formatIdx], _cond, batsFirst);
            _recent.Clear();
            _screen = ScreenState.Playing;
            BeginInnings();
        }

        void BeginInnings()
        {
            _field.ResetForNextBall();
            SetBattingCamera();
            _recent.Clear();
            if (_match.Current.Batting == Side.Player)
            {
                _status = "You are batting";
                StartCoroutine(PlayBall());
            }
            else
            {
                _status = "You are bowling";
                _bowlStyle = _cond.FavouredStyle;
                _targetSet = false;
                _field.HideMarker();
            }
        }

        void AfterBall()
        {
            if (_match.IsOver)
            {
                _result = _match.Result();
                Innings playerInnings = _match.First.Batting == Side.Player ? _match.First : _match.Second;
                _payout = MatchRewards.Payout(_match.Format, _result, playerInnings);
                _wallet.Add(_payout);
                _screen = ScreenState.Result;
                return;
            }
            if (_match.NeedsInningsBreak) { _screen = ScreenState.InningsBreak; return; }
            if (_match.Current.Batting == Side.Player) StartCoroutine(PlayBall());
            else { _targetSet = false; _field.HideMarker(); }
        }

        // ---------------------------------------------------------------- one ball

        IEnumerator PlayBall()
        {
            _ballInProgress = true;
            _field.ResetForNextBall();
            SetBattingCamera();
            var inn = _match.Current;
            bool humanBats = inn.Batting == Side.Player;

            DeliveryPlan plan;
            float accuracy;
            if (humanBats)
            {
                plan = _aiBowler.Choose(_cond, _rng);
                accuracy = _aiBowler.Accuracy;
            }
            else
            {
                plan = new DeliveryPlan
                {
                    Style = _bowlStyle, PitchX = _target.x, PitchZ = _target.y, MovementDirection = _moveDir,
                    SpeedKph = DeliveryPlan.DefaultSpeed(_bowlStyle) + _rng.Range(-3f, 3f)
                };
                accuracy = _profile.BowlingAccuracy;
            }
            var flight = BowlingExecution.Execute(plan, _cond, accuracy, _rng);
            _status = StyleLabel(plan.Style, plan.MovementDirection) + ", " + Mathf.RoundToInt(flight.Plan.SpeedKph) + " km/h";

            // Show where the ball will land, then the run-up.
            _field.ShowMarker(flight.PitchX, flight.PitchZ);
            yield return RunUp();

            ShotInput aiShot = humanBats ? null : _aiBatter.Choose(flight, _cond, inn.BallsLeft, inn.RunsNeeded, inn.WicketsLeft, _rng);
            BallOutcome outcome = null;
            ShotInput usedShot = aiShot;
            if (!humanBats) outcome = ShotResolver.Resolve(flight, _cond, aiShot, _aiBatter.Skill, _rng);

            _pressed = _released = _keyboardShot = false;
            _acceptShot = humanBats;
            _ballT = 0f;
            bool swung = false, knocked = false;
            float stumpsT = flight.TimeAtZ(0f);

            while (true)
            {
                _ballT += Time.deltaTime * Playback;
                _field.SetBall(flight.PositionAt(Mathf.Min(_ballT, flight.TotalTime)));

                if (humanBats)
                {
                    if (_pressed && !swung) { swung = true; StartCoroutine(SwingBat()); }
                    if (outcome == null && _pressed && (_released || Time.time - _pressRealT > 0.2f))
                    {
                        usedShot = BuildPlayerShot(flight);
                        outcome = ShotResolver.Resolve(flight, _cond, usedShot, _profile.BattingSkill, _rng);
                        _acceptShot = false;
                    }
                    if (outcome == null && !_pressed && _ballT > flight.ContactTime + ShotResolver.NoShotError)
                    {
                        usedShot = ShotInput.Leave();
                        outcome = ShotResolver.Resolve(flight, _cond, usedShot, _profile.BattingSkill, _rng);
                        _acceptShot = false;
                    }
                }
                else if (aiShot.Attempted && !swung && _ballT >= flight.ContactTime + aiShot.TimingError - 0.05f)
                {
                    swung = true; StartCoroutine(SwingBat());
                }

                if (outcome != null)
                {
                    float contactAt = flight.ContactTime + Mathf.Max(0f, usedShot != null ? usedShot.TimingError : 0f);
                    if (outcome.BatMadeContact && _ballT >= contactAt) break;
                    if (outcome.Dismissal == Dismissal.Bowled && _ballT >= stumpsT) { _field.KnockStumps(1f); knocked = true; break; }
                    if (_ballT >= flight.TotalTime) break;
                }
                yield return null;
            }
            _acceptShot = false;
            _field.HideMarker();

            if (outcome.BatMadeContact) yield return AnimateHit(_field.Ball.position, outcome);
            else if (!knocked) yield return MoveBall(_field.Ball.position, Field.KeeperHome + new Vector3(0f, 0.8f, 0.6f), 0.25f, 0f);

            _match.Record(outcome);
            _recent.Add(Symbol(outcome));
            if (_recent.Count > 6) _recent.RemoveAt(0);
            ShowBig(outcome.Text, 1.6f);
            yield return new WaitForSeconds(1.6f);
            _ballInProgress = false;
            AfterBall();
        }

        ShotInput BuildPlayerShot(BallFlight flight)
        {
            float dir; bool lofted;
            if (_keyboardShot) { dir = _keyDir; lofted = _keyLofted; }
            else
            {
                Vector2 d = (_dragPos - _pressPos) / Mathf.Max(1, Screen.height);
                dir = Mathf.Clamp(d.x / 0.12f, -1f, 1f);
                if (Mathf.Abs(d.x) < 0.02f) dir = 0f;
                lofted = d.y > 0.07f;
            }
            return new ShotInput { Attempted = true, TimingError = (_pressMatchT - flight.ContactTime) * PlayerTimingAssist, Direction = dir, Lofted = lofted };
        }

        IEnumerator RunUp()
        {
            var start = Field.BowlerHome;
            var end = new Vector3(0.5f, 0f, 20.6f);
            float dur = 1.0f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                _field.Bowler.position = Vector3.Lerp(start, end, t / dur);
                // Ball in hand.
                _field.Ball.position = _field.Bowler.position + new Vector3(-0.15f, 1.6f + Mathf.Sin(t * 14f) * 0.08f, -0.2f);
                yield return null;
            }
            _field.Bowler.position = end;
        }

        IEnumerator SwingBat()
        {
            var bat = _field.Bat;
            Quaternion from = Quaternion.Euler(0f, 0f, 25f);
            Quaternion to = Quaternion.Euler(-30f, 40f, -120f);
            for (float t = 0; t < 0.15f; t += Time.deltaTime) { bat.localRotation = Quaternion.Slerp(from, to, t / 0.15f); yield return null; }
            bat.localRotation = to;
        }

        IEnumerator AnimateHit(Vector3 start, BallOutcome o)
        {
            Vector3 dir = Field.PointAt(o.ExitAngleDeg, 1f).normalized;
            Vector3 flat = new Vector3(start.x, 0f, start.z);
            Vector3 end; float peak; bool roll = false;
            if (o.Runs == 6) { end = _field.BoundaryPoint(flat, dir) + dir * 14f; peak = 16f + o.Distance * 0.12f; }
            else if (o.Runs == 4 && !o.InAir) { end = _field.BoundaryPoint(flat, dir); peak = 0.4f; roll = true; }
            else if (o.InAir) { end = o.Runs == 4 ? _field.BoundaryPoint(flat, dir) : flat + dir * o.Distance; peak = Mathf.Max(3f, o.Distance * 0.28f); }
            else { end = flat + dir * Mathf.Min(o.Distance, _field.BoundaryRadius - 3f); peak = 0.3f; roll = true; }
            end.y = o.Dismissal == Dismissal.Caught || o.Dismissal == Dismissal.CaughtBehind ? 1.2f : 0.06f;

            // A fielder runs towards the ball (and catches it if it's out).
            Transform fielder = o.Runs == 6 || (o.Runs == 4 && !o.InAir) ? null : _field.NearestFielder(end);
            Vector3 fielderStart = fielder != null ? fielder.position : Vector3.zero;
            Vector3 fielderEnd = new Vector3(end.x, 0f, end.z) - dir * 0.4f;

            float dist = Vector3.Distance(flat, end);
            float dur = Mathf.Clamp(dist / 26f, 0.6f, 2.6f);
            Vector3 camFrom = _cam.transform.position;
            Vector3 camTo = new Vector3(0f, 26f, -24f);
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float s = t / dur;
                float ss = roll ? 1f - (1f - s) * (1f - s) : s;
                Vector3 p = Vector3.Lerp(start, end, ss);
                p.y = Mathf.Max(0.06f, Mathf.Lerp(start.y, end.y, ss) + 4f * peak * s * (1f - s));
                _field.Ball.position = p;
                if (fielder != null) fielder.position = Vector3.Lerp(fielderStart, fielderEnd, Mathf.Clamp01(s * 1.1f));
                _cam.transform.position = Vector3.Lerp(camFrom, camTo, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(s * 2f)));
                _cam.transform.rotation = Quaternion.Slerp(_cam.transform.rotation, Quaternion.LookRotation(p - _cam.transform.position), 0.2f);
                yield return null;
            }
            _field.Ball.position = end;
        }

        IEnumerator MoveBall(Vector3 from, Vector3 to, float dur, float peak)
        {
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float s = t / dur;
                var p = Vector3.Lerp(from, to, s);
                p.y += 4f * peak * s * (1f - s);
                _field.Ball.position = p;
                yield return null;
            }
            _field.Ball.position = to;
        }

        void SetBattingCamera()
        {
            _cam.transform.position = BatCamPos;
            _cam.transform.rotation = Quaternion.LookRotation(BatCamLook - BatCamPos);
        }

        void ShowBig(string text, float seconds) { _bigText = text; _bigTextUntil = Time.time + seconds; }

        static string Symbol(BallOutcome o)
        {
            if (o.IsWicket) return "W";
            if (o.IsWide) return "wd";
            return o.Runs == 0 ? "•" : o.Runs.ToString();
        }

        static string StyleLabel(BowlingStyle s, int dir)
        {
            switch (s)
            {
                case BowlingStyle.Swing: return dir > 0 ? "Out-swinger" : "In-swinger";
                case BowlingStyle.Spin: return dir > 0 ? "Leg-spin" : "Off-spin";
                default: return "Pace";
            }
        }

        // ---------------------------------------------------------------- input

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) { BackToMenu(); return; }

            if (_screen == ScreenState.Menu || _screen == ScreenState.Setup || _screen == ScreenState.Toss)
            {
                // Slow fly-around of the ground behind the menus.
                _orbit += Time.deltaTime * 6f;
                var c = Field.GroundCentre;
                var pos = c + Quaternion.Euler(0f, _orbit, 0f) * new Vector3(0f, 22f, -_field.BoundaryRadius * 0.9f);
                _cam.transform.position = pos;
                _cam.transform.rotation = Quaternion.LookRotation(c - pos);
                return;
            }
            if (_screen != ScreenState.Playing || _match == null) return;

            if (_acceptShot && !_pressed)
            {
                bool left = Input.GetKeyDown(KeyCode.LeftArrow), right = Input.GetKeyDown(KeyCode.RightArrow);
                bool up = Input.GetKeyDown(KeyCode.UpArrow), space = Input.GetKeyDown(KeyCode.Space);
                if (left || right || up || space)
                {
                    _pressed = _released = _keyboardShot = true;
                    _keyDir = left ? -1f : right ? 1f : 0f;
                    _keyLofted = up || Input.GetKey(KeyCode.UpArrow);
                    _pressMatchT = _ballT; _pressRealT = Time.time;
                }
                else if (Input.GetMouseButtonDown(0))
                {
                    _pressed = true; _released = false; _keyboardShot = false;
                    _pressPos = _dragPos = Input.mousePosition;
                    _pressMatchT = _ballT; _pressRealT = Time.time;
                }
            }
            else if (_acceptShot && _pressed && !_keyboardShot && !_released)
            {
                _dragPos = Input.mousePosition;
                if (Input.GetMouseButtonUp(0)) _released = true;
            }

            bool humanBowling = _match.Current.Batting == Side.Computer && !_ballInProgress && !_match.NeedsInningsBreak;
            if (humanBowling && Input.GetMouseButtonDown(0))
            {
                float s = UiScale;
                Vector2 m = Input.mousePosition; // origin bottom-left
                bool overPanel = m.y < BowlPanelHeight * s || m.y > Screen.height - TopBarHeight * s;
                if (!overPanel)
                {
                    var ray = _cam.ScreenPointToRay(m);
                    var ground = new Plane(Vector3.up, Vector3.zero);
                    float enter;
                    if (ground.Raycast(ray, out enter))
                    {
                        var hit = ray.GetPoint(enter);
                        _target = new Vector2(Mathf.Clamp(hit.x, -1.3f, 1.3f), Mathf.Clamp(hit.z, 0.5f, 12f));
                        _targetSet = true;
                        _field.ShowMarker(_target.x, _target.y);
                    }
                }
            }
        }

        void BackToMenu()
        {
            StopAllCoroutines();
            _ballInProgress = false; _acceptShot = false;
            _match = null;
            _field.ResetForNextBall();
            _field.HideMarker();
            _screen = ScreenState.Menu;
        }

        // ---------------------------------------------------------------- GUI

        const float TopBarHeight = 70f;
        const float BowlPanelHeight = 190f;
        float UiScale { get { return Screen.height / 720f; } }
        float VW { get { return Screen.width / UiScale; } }
        const float VH = 720f;

        GUIStyle _title, _big, _label, _labelCentre, _button, _small, _panel;

        void EnsureStyles()
        {
            if (_title != null) return;
            _title = new GUIStyle(GUI.skin.label) { fontSize = 60, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _title.normal.textColor = Color.white;
            _big = new GUIStyle(_title) { fontSize = 46 };
            _big.normal.textColor = new Color(1f, 0.92f, 0.3f);
            _label = new GUIStyle(GUI.skin.label) { fontSize = 24, wordWrap = true };
            _label.normal.textColor = Color.white;
            _labelCentre = new GUIStyle(_label) { alignment = TextAnchor.MiddleCenter };
            _small = new GUIStyle(_label) { fontSize = 18 };
            _button = new GUIStyle(GUI.skin.button) { fontSize = 24, fontStyle = FontStyle.Bold, wordWrap = true };
            _panel = new GUIStyle(GUI.skin.box);
            var tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.55f));
            tex.Apply();
            _panel.normal.background = tex;
        }

        void OnGUI()
        {
            EnsureStyles();
            float s = UiScale;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
            switch (_screen)
            {
                case ScreenState.Menu: DrawMenu(); break;
                case ScreenState.Setup: DrawSetup(); break;
                case ScreenState.Toss: DrawToss(); break;
                case ScreenState.Playing: DrawHud(); break;
                case ScreenState.InningsBreak: DrawHud(); DrawInningsBreak(); break;
                case ScreenState.Result: DrawResult(); break;
            }
        }

        void Shadowed(Rect r, string text, GUIStyle style)
        {
            var c = style.normal.textColor;
            style.normal.textColor = new Color(0, 0, 0, 0.7f);
            GUI.Label(new Rect(r.x + 3, r.y + 3, r.width, r.height), text, style);
            style.normal.textColor = c;
            GUI.Label(r, text, style);
        }

        void CoinsLabel()
        {
            GUI.Box(new Rect(VW - 230, 12, 218, 46), "", _panel);
            GUI.Label(new Rect(VW - 220, 18, 200, 36), "Coins: " + _wallet.Coins, _label);
        }

        void DrawMenu()
        {
            Shadowed(new Rect(0, 110, VW, 90), "Cricket: Pitch & Sky", _title);
            GUI.Label(new Rect(0, 200, VW, 40), "Prototype: play a quick match against the computer", _labelCentre);
            CoinsLabel();
            float bw = 360, x = (VW - bw) / 2f;
            if (GUI.Button(new Rect(x, 300, bw, 80), "PLAY", _button)) _screen = ScreenState.Setup;
            DrawAdButton(new Rect(x, 400, bw, 64));
            GUI.enabled = false;
            GUI.Button(new Rect(x, 484, bw, 56), "Upgrades and gear (coming soon)", _button);
            GUI.enabled = true;
        }

        void DrawAdButton(Rect r)
        {
            int left = _ads.RemainingToday(DateTime.Now);
            GUI.enabled = left > 0 && _adService.IsRewardedReady;
            string label = left > 0 ? "Watch ad for +" + RewardedAdAllowance.CoinsPerAd + " coins (" + left + " left today)" : "No more ads today";
            if (GUI.Button(r, label, _button))
            {
                // Stubbed: no real ad is shown yet (AdMob comes later).
                _adService.ShowRewarded(ok =>
                {
                    if (!ok) return;
                    _ads.RecordWatched(DateTime.Now);
                    _wallet.Add(RewardedAdAllowance.CoinsPerAd);
                });
            }
            GUI.enabled = true;
        }

        void DrawSetup()
        {
            CoinsLabel();
            GUI.Box(new Rect(20, 70, VW - 40, VH - 90), "", _panel);
            Shadowed(new Rect(0, 74, VW, 60), "Match setup", _big);
            float x = 50, w = VW - 100, y = 140;

            GUI.Label(new Rect(x, y, w, 30), "Format", _label); y += 32;
            var formats = Array.ConvertAll(MatchFormat.All, f =>
                f.Overs + (f.Overs == 1 ? " over, " : " overs, ") + f.Wickets + " wickets\nentry " + f.EntryFee + " coins");
            _formatIdx = GUI.SelectionGrid(new Rect(x, y, w, 64), _formatIdx, formats, formats.Length, _button); y += 74;

            GUI.Label(new Rect(x, y, w, 30), "Ground", _label); y += 32;
            var venues = Array.ConvertAll(Venue.All, v => v.Name);
            int v0 = _venueIdx;
            _venueIdx = GUI.SelectionGrid(new Rect(x, y, w, 50), _venueIdx, venues, venues.Length, _button); y += 54;
            GUI.Label(new Rect(x, y, w, 30), Venue.All[_venueIdx].Blurb, _small); y += 34;

            GUI.Label(new Rect(x, y, w / 2 - 10, 30), "Pitch", _label);
            GUI.Label(new Rect(x + w / 2 + 10, y, w / 2 - 10, 30), "Weather", _label); y += 32;
            int p0 = _pitchIdx, w0 = _weatherIdx;
            _pitchIdx = GUI.SelectionGrid(new Rect(x, y, w / 2 - 10, 50), _pitchIdx, new[] { "Flat", "Dusty", "Hard" }, 3, _button);
            _weatherIdx = GUI.SelectionGrid(new Rect(x + w / 2 + 10, y, w / 2 - 10, 50), _weatherIdx, new[] { "Sunny", "Overcast", "Hot & dry" }, 3, _button);
            y += 56;
            if (v0 != _venueIdx || p0 != _pitchIdx || w0 != _weatherIdx)
            {
                _cond = BuildConditions();
                _field.Build(_cond, _cam, _sun);
            }
            GUI.Label(new Rect(x, y, w, 30), _cond.Describe(), _small); y += 40;

            var fmt = MatchFormat.All[_formatIdx];
            bool afford = _wallet.CanAfford(fmt.EntryFee);
            if (GUI.Button(new Rect(x, VH - 100, 200, 64), "Back", _button)) _screen = ScreenState.Menu;
            if (!afford) DrawAdButton(new Rect(x + 220, VH - 100, w - 640, 64));
            GUI.enabled = afford;
            if (GUI.Button(new Rect(x + w - 400, VH - 100, 400, 64), afford ? "Start (" + fmt.EntryFee + " coins)" : "Not enough coins", _button))
            {
                _wallet.TrySpend(fmt.EntryFee);
                _tossDone = false;
                _screen = ScreenState.Toss;
            }
            GUI.enabled = true;
        }

        void DrawToss()
        {
            CoinsLabel();
            float bw = 260, cx = VW / 2f;
            GUI.Box(new Rect(cx - 380, 150, 760, 400), "", _panel);
            Shadowed(new Rect(0, 170, VW, 60), "The toss", _big);
            if (!_tossDone)
            {
                GUI.Label(new Rect(0, 250, VW, 40), "Call it:", _labelCentre);
                bool heads = GUI.Button(new Rect(cx - bw - 20, 320, bw, 80), "Heads", _button);
                bool tails = GUI.Button(new Rect(cx + 20, 320, bw, 80), "Tails", _button);
                if (heads || tails)
                {
                    bool coinHeads = _rng.Chance(0.5f);
                    _playerWonToss = coinHeads == heads;
                    _tossDone = true;
                    _tossText = "It's " + (coinHeads ? "heads" : "tails") + ". " + (_playerWonToss ? "You won the toss!" : "The computer won the toss.");
                }
                return;
            }
            GUI.Label(new Rect(0, 250, VW, 40), _tossText, _labelCentre);
            if (_playerWonToss)
            {
                if (GUI.Button(new Rect(cx - bw - 20, 320, bw, 80), "Bat first", _button)) StartMatchAfterToss(Side.Player);
                if (GUI.Button(new Rect(cx + 20, 320, bw, 80), "Bowl first", _button)) StartMatchAfterToss(Side.Computer);
            }
            else
            {
                // The computer bowls first when conditions help bowlers.
                bool aiBowls = _cond.Weather == Weather.Overcast || _cond.Pitch == PitchType.Dusty;
                GUI.Label(new Rect(0, 300, VW, 40), "It chose to " + (aiBowls ? "bowl" : "bat") + " first.", _labelCentre);
                if (GUI.Button(new Rect(cx - bw / 2, 370, bw, 80), "Continue", _button))
                    StartMatchAfterToss(aiBowls ? Side.Player : Side.Computer);
            }
        }

        void DrawHud()
        {
            if (_match == null) return;
            var inn = _match.Current;
            GUI.Box(new Rect(0, 0, VW, TopBarHeight), "", _panel);
            string who = inn.Batting == Side.Player ? "YOU" : "COMPUTER";
            GUI.Label(new Rect(16, 8, 520, 30), who + "  " + inn.Runs + "/" + inn.Wickets + "   (" + inn.OversText + " / " + _match.Format.Overs + " ov)", _label);
            string sub = inn.IsChase
                ? "Target " + inn.Target + ": need " + inn.RunsNeeded + " from " + inn.BallsLeft + " ball" + (inn.BallsLeft == 1 ? "" : "s")
                : "First innings, " + inn.WicketsLeft + " wicket" + (inn.WicketsLeft == 1 ? "" : "s") + " left";
            GUI.Label(new Rect(16, 38, 620, 28), sub, _small);
            GUI.Label(new Rect(VW / 2 - 40, 8, 400, 30), "This over: " + string.Join("  ", _recent.ToArray()), _label);
            GUI.Label(new Rect(VW / 2 - 40, 38, 600, 28), _cond.Venue.Name + " · " + PitchName() + " · " + WeatherName() + "   " + _status, _small);
            if (GUI.Button(new Rect(VW - 120, 12, 104, 46), "Quit", _button)) { BackToMenu(); return; }

            if (Time.time < _bigTextUntil) Shadowed(new Rect(0, 160, VW, 80), _bigText, _big);

            bool humanBats = inn.Batting == Side.Player;
            if (_screen != ScreenState.Playing) return;
            if (humanBats)
            {
                GUI.Box(new Rect(VW / 2 - 470, VH - 60, 940, 48), "", _panel);
                GUI.Label(new Rect(VW / 2 - 460, VH - 56, 920, 40),
                    "Swipe as the ball reaches you: left = leg side, right = off side, up = in the air. Tap = straight.", _small);
            }
            else if (!_ballInProgress && !_match.NeedsInningsBreak)
            {
                DrawBowlingPanel();
            }
        }

        void DrawBowlingPanel()
        {
            GUI.Box(new Rect(0, VH - BowlPanelHeight, VW, BowlPanelHeight), "", _panel);
            float y = VH - BowlPanelHeight + 12;
            GUI.Label(new Rect(20, y, 300, 30), "Type of ball", _label);
            _bowlStyle = (BowlingStyle)GUI.SelectionGrid(new Rect(20, y + 34, 420, 56), (int)_bowlStyle, new[] { "Pace", "Swing", "Spin" }, 3, _button);
            if (_bowlStyle != BowlingStyle.Pace)
            {
                string[] moves = _bowlStyle == BowlingStyle.Swing ? new[] { "Out-swing", "In-swing" } : new[] { "Leg-spin", "Off-spin" };
                int sel = _moveDir > 0 ? 0 : 1;
                sel = GUI.SelectionGrid(new Rect(20, y + 100, 420, 56), sel, moves, 2, _button);
                _moveDir = sel == 0 ? 1 : -1;
            }
            string hint = _targetSet
                ? "Landing spot: " + LengthName(_target.y) + ". Tap the pitch to move it."
                : "Tap the pitch to choose where the ball lands.";
            GUI.Label(new Rect(470, y + 34, VW - 820, 100), hint + "\n" + ConditionsTipForBowler(), _small);
            GUI.enabled = _targetSet;
            if (GUI.Button(new Rect(VW - 320, y + 34, 300, 122), "BOWL", _button)) StartCoroutine(PlayBall());
            GUI.enabled = true;
        }

        string ConditionsTipForBowler()
        {
            switch (_cond.FavouredStyle)
            {
                case BowlingStyle.Spin: return "Tip: this pitch helps spin.";
                case BowlingStyle.Swing: return _cond.Weather == Weather.Overcast ? "Tip: cloudy skies, the ball will swing." : "Tip: some swing on offer.";
                default: return "Tip: hard pitch, pace and bounce.";
            }
        }

        static string LengthName(float z)
        {
            switch (DeliveryPlan.BandFor(z))
            {
                case LengthBand.Yorker: return "yorker";
                case LengthBand.Full: return "full";
                case LengthBand.Good: return "good length";
                default: return "short";
            }
        }

        string PitchName() { return _cond.Pitch + " pitch"; }

        string WeatherName() { return _cond.Weather == Weather.HotAndDry ? "Hot & dry" : _cond.Weather.ToString(); }

        void DrawInningsBreak()
        {
            float cx = VW / 2f;
            GUI.Box(new Rect(cx - 380, 180, 760, 340), "", _panel);
            Shadowed(new Rect(0, 200, VW, 60), "Innings break", _big);
            var first = _match.First;
            string chaser = first.Batting == Side.Player ? "The computer needs " : "You need ";
            GUI.Label(new Rect(0, 280, VW, 40), (first.Batting == Side.Player ? "You" : "The computer") + " scored " + first.Runs + "/" + first.Wickets, _labelCentre);
            GUI.Label(new Rect(0, 320, VW, 40), chaser + (first.Runs + 1) + " to win from " + _match.Format.Balls + " balls", _labelCentre);
            if (GUI.Button(new Rect(cx - 150, 400, 300, 80), "Continue", _button))
            {
                _match.StartSecondInnings();
                _screen = ScreenState.Playing;
                BeginInnings();
            }
        }

        void DrawResult()
        {
            CoinsLabel();
            float cx = VW / 2f;
            GUI.Box(new Rect(cx - 420, 120, 840, 480), "", _panel);
            Shadowed(new Rect(0, 140, VW, 80), _result.Winner == null ? "Tie!" : _result.PlayerWon ? "You won!" : "You lost", _title);
            GUI.Label(new Rect(0, 230, VW, 40), _result.Summary, _labelCentre);
            GUI.Label(new Rect(0, 280, VW, 40), Line(_match.First) + "     " + Line(_match.Second), _labelCentre);
            GUI.Label(new Rect(0, 340, VW, 40), "+" + _payout + " coins", _labelCentre);
            if (GUI.Button(new Rect(cx - 320, 460, 300, 80), "Play again", _button)) { _match = null; _screen = ScreenState.Setup; }
            if (GUI.Button(new Rect(cx + 20, 460, 300, 80), "Menu", _button)) BackToMenu();
        }

        static string Line(Innings i)
        {
            return (i.Batting == Side.Player ? "You " : "Computer ") + i.Runs + "/" + i.Wickets + " (" + i.OversText + ")";
        }
    }
}
