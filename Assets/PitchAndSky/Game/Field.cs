using System.Collections.Generic;
using PitchAndSky.Core;
using UnityEngine;

namespace PitchAndSky.Game
{
    /// <summary>
    /// Builds the whole ground from simple shapes at runtime (placeholder low-poly art).
    /// Same coordinates as the core: batter's stumps at z = 0, bowler's stumps at z = 20.12,
    /// +x is the off side for a right-handed batter.
    /// </summary>
    public sealed class Field
    {
        public const float PitchLength = 20.12f;
        public static readonly Vector3 GroundCentre = new Vector3(0f, 0f, PitchLength / 2f);

        public GameObject Root { get; private set; }
        public Transform Ball { get; private set; }
        public Transform Batter { get; private set; }
        public Transform Bat { get; private set; }
        public Transform Bowler { get; private set; }
        public Transform Keeper { get; private set; }
        public Transform Marker { get; private set; }
        public float BoundaryRadius { get; private set; }

        readonly List<Transform> _fielders = new List<Transform>();
        readonly List<Vector3> _fielderHomes = new List<Vector3>();
        readonly List<Transform> _strikerStumps = new List<Transform>();
        readonly List<Vector3> _stumpHomePos = new List<Vector3>();
        readonly List<Quaternion> _stumpHomeRot = new List<Quaternion>();

        public static readonly Vector3 BatterHome = new Vector3(-0.45f, 0f, 1.0f);
        public static readonly Vector3 BowlerHome = new Vector3(0.5f, 0f, 27f);
        public static readonly Vector3 KeeperHome = new Vector3(0f, 0f, -11f);

        // Field placings: angle (0 = straight past the bowler, +90 = square off side) and distance.
        static readonly Vector2[] FieldPlacings =
        {
            new Vector2(165f, 18f),  // slip
            new Vector2(95f, 26f),   // point
            new Vector2(55f, 30f),   // cover
            new Vector2(18f, 32f),   // mid-off
            new Vector2(-18f, 32f),  // mid-on
            new Vector2(-60f, 30f),  // midwicket
            new Vector2(-100f, 26f), // square leg
            new Vector2(-150f, 48f), // fine leg (deep)
            new Vector2(75f, 55f),   // deep cover
        };

        public void Build(MatchConditions cond, Camera cam, Light sun)
        {
            if (Root != null) Object.Destroy(Root);
            _fielders.Clear(); _fielderHomes.Clear(); _strikerStumps.Clear(); _stumpHomePos.Clear(); _stumpHomeRot.Clear();
            Root = new GameObject("Field");
            var venue = cond.Venue;
            BoundaryRadius = venue.BoundaryMetres;

            // Grass, rope and stands.
            var grass = new Color(venue.GrassR, venue.GrassG, venue.GrassB);
            var ground = Shape(PrimitiveType.Cylinder, "Ground", GroundCentre + Vector3.down * 0.03f,
                new Vector3(BoundaryRadius * 2f + 30f, 0.025f, BoundaryRadius * 2f + 30f), grass);
            ground.transform.SetParent(Root.transform);
            var inner = Shape(PrimitiveType.Cylinder, "InnerCircle", GroundCentre + Vector3.down * 0.02f,
                new Vector3(60f, 0.025f, 60f), grass * 1.07f);
            inner.transform.SetParent(Root.transform);
            BuildRope();
            BuildStands(venue);

            // Pitch strip, colour shows the pitch type.
            Color pitchColour = cond.Pitch == PitchType.Flat ? new Color(0.82f, 0.74f, 0.55f)
                : cond.Pitch == PitchType.Dusty ? new Color(0.78f, 0.56f, 0.33f)
                : new Color(0.70f, 0.72f, 0.52f);
            Shape(PrimitiveType.Cube, "Pitch", new Vector3(0f, 0.002f, PitchLength / 2f), new Vector3(3.05f, 0.01f, 24f), pitchColour);
            var white = Color.white;
            Shape(PrimitiveType.Cube, "CreaseNear", new Vector3(0f, 0.01f, 1.22f), new Vector3(3.05f, 0.005f, 0.05f), white);
            Shape(PrimitiveType.Cube, "CreaseFar", new Vector3(0f, 0.01f, PitchLength - 1.22f), new Vector3(3.05f, 0.005f, 0.05f), white);
            BuildStumps(0f, true);
            BuildStumps(PitchLength, false);

            // People (capsules for now).
            var shirt = new Color(0.15f, 0.35f, 0.85f);
            var rival = new Color(0.9f, 0.45f, 0.1f);
            Batter = Person("Batter", BatterHome, shirt, 1f).transform;
            var bat = Shape(PrimitiveType.Cube, "Bat", Vector3.zero, new Vector3(0.11f, 0.85f, 0.04f), new Color(0.93f, 0.83f, 0.6f));
            var batPivot = new GameObject("BatPivot").transform;
            batPivot.SetParent(Batter, false);
            batPivot.localPosition = new Vector3(0.3f, 1.0f, 0f);
            bat.transform.SetParent(batPivot, false);
            bat.transform.localPosition = new Vector3(0f, -0.45f, 0f);
            Bat = batPivot;
            Bowler = Person("Bowler", BowlerHome, rival, 1f).transform;
            Keeper = Person("Keeper", KeeperHome, rival, 0.75f).transform;
            foreach (var p in FieldPlacings)
            {
                var pos = PointAt(p.x, p.y);
                var f = Person("Fielder", pos, rival, 1f).transform;
                _fielders.Add(f); _fielderHomes.Add(pos);
            }

            var ball = Shape(PrimitiveType.Sphere, "Ball", new Vector3(0, -5, 0), Vector3.one * 0.11f, new Color(0.8f, 0.05f, 0.05f));
            Ball = ball.transform;
            var marker = Shape(PrimitiveType.Cylinder, "PitchMarker", new Vector3(0, -5, 0), new Vector3(0.45f, 0.004f, 0.45f), new Color(1f, 0.85f, 0.1f));
            Marker = marker.transform;

            // Sky and light by weather.
            switch (cond.Weather)
            {
                case Weather.Overcast:
                    cam.backgroundColor = new Color(0.62f, 0.65f, 0.69f);
                    sun.intensity = 0.65f; sun.color = new Color(0.9f, 0.92f, 0.95f);
                    RenderSettings.fog = true; RenderSettings.fogColor = cam.backgroundColor;
                    RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogStartDistance = 60f; RenderSettings.fogEndDistance = 220f;
                    RenderSettings.ambientLight = new Color(0.55f, 0.57f, 0.6f);
                    break;
                case Weather.HotAndDry:
                    cam.backgroundColor = new Color(0.72f, 0.82f, 0.92f);
                    sun.intensity = 1.35f; sun.color = new Color(1f, 0.93f, 0.8f);
                    RenderSettings.fog = false;
                    RenderSettings.ambientLight = new Color(0.62f, 0.58f, 0.5f);
                    break;
                default:
                    cam.backgroundColor = new Color(0.42f, 0.68f, 0.95f);
                    sun.intensity = 1.15f; sun.color = Color.white;
                    RenderSettings.fog = false;
                    RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);
                    break;
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            HideMarker();
            ResetForNextBall();
        }

        /// <summary>A point on the field at an angle (degrees) and distance from the batter's stumps.</summary>
        public static Vector3 PointAt(float angleDeg, float distance)
        {
            float a = angleDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * distance, 0f, Mathf.Cos(a) * distance);
        }

        /// <summary>Where a ball hit from <paramref name="from"/> along <paramref name="dir"/> crosses the rope.</summary>
        public Vector3 BoundaryPoint(Vector3 from, Vector3 dir)
        {
            from.y = 0; dir.y = 0; dir.Normalize();
            Vector3 m = from - GroundCentre;
            float b = Vector3.Dot(m, dir);
            float c = m.sqrMagnitude - BoundaryRadius * BoundaryRadius;
            float t = -b + Mathf.Sqrt(Mathf.Max(0f, b * b - c));
            return from + dir * t;
        }

        public Transform NearestFielder(Vector3 p)
        {
            Transform best = Keeper; float bestD = float.MaxValue;
            foreach (var f in _fielders)
            {
                float d = (f.position - p).sqrMagnitude;
                if (d < bestD) { bestD = d; best = f; }
            }
            return best;
        }

        public void ShowMarker(float x, float z)
        {
            Marker.position = new Vector3(x, 0.012f, z);
            Marker.gameObject.SetActive(true);
        }

        public void HideMarker() { Marker.gameObject.SetActive(false); }

        public void SetBall(Vec3 p) { Ball.position = new Vector3(p.X, p.Y + 0.055f, p.Z); }

        public void KnockStumps(float strength)
        {
            for (int i = 0; i < _strikerStumps.Count; i++)
            {
                var s = _strikerStumps[i];
                s.position += new Vector3((i - 2) * 0.05f * strength, 0.05f, -0.15f * strength);
                s.rotation = Quaternion.Euler(-35f * strength + Random.Range(-15f, 15f), 0f, Random.Range(-25f, 25f));
            }
        }

        public void ResetForNextBall()
        {
            for (int i = 0; i < _strikerStumps.Count; i++)
            {
                _strikerStumps[i].position = _stumpHomePos[i];
                _strikerStumps[i].rotation = _stumpHomeRot[i];
            }
            for (int i = 0; i < _fielders.Count; i++) _fielders[i].position = _fielderHomes[i];
            Batter.position = BatterHome;
            Bowler.position = BowlerHome;
            Keeper.position = KeeperHome;
            Bat.localRotation = Quaternion.Euler(0f, 0f, 25f);
            Ball.position = new Vector3(0, -5, 0);
        }

        void BuildStumps(float z, bool striker)
        {
            var c = new Color(0.95f, 0.9f, 0.75f);
            for (int i = -1; i <= 1; i++)
            {
                var s = Shape(PrimitiveType.Cylinder, "Stump", new Vector3(i * 0.08f, 0.355f, z), new Vector3(0.035f, 0.355f, 0.035f), c);
                if (striker) { _strikerStumps.Add(s.transform); }
            }
            for (int i = 0; i < 2; i++)
            {
                var bail = Shape(PrimitiveType.Cube, "Bail", new Vector3(-0.04f + i * 0.08f, 0.72f, z), new Vector3(0.08f, 0.02f, 0.02f), c);
                if (striker) { _strikerStumps.Add(bail.transform); }
            }
            if (striker)
                foreach (var s in _strikerStumps) { _stumpHomePos.Add(s.position); _stumpHomeRot.Add(s.rotation); }
        }

        void BuildRope()
        {
            const int segments = 90;
            float step = 2f * Mathf.PI * BoundaryRadius / segments;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var pos = GroundCentre + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * BoundaryRadius + Vector3.up * 0.1f;
                var seg = Shape(PrimitiveType.Cube, "Rope", pos, new Vector3(step * 1.05f, 0.2f, 0.25f), new Color(0.95f, 0.95f, 0.95f));
                seg.transform.rotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg + 90f, 0f);
            }
        }

        void BuildStands(Venue venue)
        {
            // Each venue gets its own stand colour and height so they feel different.
            Color c; float height;
            switch (venue.Id)
            {
                case "lantern": c = new Color(0.55f, 0.32f, 0.25f); height = 10f; break;
                case "riverside": c = new Color(0.25f, 0.3f, 0.5f); height = 26f; break;
                case "highveld": c = new Color(0.75f, 0.68f, 0.5f); height = 14f; break;
                default: c = new Color(0.82f, 0.82f, 0.85f); height = 16f; break;
            }
            const int segments = 36;
            float radius = BoundaryRadius + 14f;
            float width = 2f * Mathf.PI * radius / segments;
            for (int i = 0; i < segments; i++)
            {
                if (venue.Id == "lantern" && i % 6 == 0) continue; // gaps between old pavilions
                float a = i * Mathf.PI * 2f / segments;
                float h = height * (venue.Id == "harbour" && i > segments / 2 ? 0.5f : 1f); // harbour side is open
                var pos = GroundCentre + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius + Vector3.up * (h / 2f);
                var stand = Shape(PrimitiveType.Cube, "Stand", pos, new Vector3(width * 1.02f, h, 10f), Color.Lerp(c, Color.white, (i % 3) * 0.08f));
                stand.transform.rotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
            }
        }

        GameObject Person(string name, Vector3 feet, Color colour, float heightScale)
        {
            // Pivot people at their feet so moving them is simple.
            var pivot = new GameObject(name + "Root");
            pivot.transform.SetParent(Root.transform, false);
            pivot.transform.position = feet;
            float h = 0.8f * heightScale; // capsule half-height
            var body = Shape(PrimitiveType.Capsule, name, feet + Vector3.up * h, new Vector3(0.5f, h, 0.5f), colour);
            body.transform.SetParent(pivot.transform, true);
            var head = Shape(PrimitiveType.Sphere, "Head", feet + Vector3.up * (2f * h + 0.13f), Vector3.one * 0.26f, new Color(0.85f, 0.68f, 0.52f));
            head.transform.SetParent(pivot.transform, true);
            return pivot;
        }

        GameObject Shape(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Color colour)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            go.transform.SetParent(Root.transform, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().material.color = colour;
            return go;
        }
    }
}
