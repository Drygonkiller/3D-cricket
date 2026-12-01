using System;
using System.Collections.Generic;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using RealGroundCricket.MatchLogic;
using ShotResolution = RealGroundCricket.MatchLogic.Resolution;

namespace RealGroundCricket.Presentation
{
    [DisallowMultipleComponent]
    public sealed partial class Broadcast : MonoBehaviour
    {
        public Camera television;
        public Renderer bigScreen;
        public Shader litShader;
        public GameObject playerModel;
        public float playerHeight;
        public AnimationClip[] mixamoBases;

        private enum Phase { Toss, TossChoice, Summary, OverSelect, Aim, WalkBack, RunUp, Pitch, Shot, Replay, Signal, Result }
        private static readonly Vector3 Striking = new Vector3(.29f, 0, Ground.Bat + .19f);
        private static readonly Vector3 RunningEnd = new Vector3(-.47f, 0, -8.83f);
        private static readonly Vector3 BowlingEnd = new Vector3(-.34f, 0, -9.56f);
        private static readonly Vector3 RunUpStart = new Vector3(-.42f, 0, -22.8f);
        public static readonly Vector3 MenuEye = new Vector3(Ground.SquareBoundary * 1.24f, 59, -88);
        public const float MenuFieldOfView = 52;
        private const float PitchRate = .87f;
        private const float ReplayRate = .40f;
        private const float ReleasePose = .64f;
        private const float RunUp = 1.85f;
        private static readonly Swipe Leave = new Swipe(0, 0, 0, 500);

        private Phase phase;
        private float timer;
        private MatchSession match;
        private Swipe swipe;
        private PitchFlight flight;
        private ShotResolution outcome;
        private float speed;
        private string announcement = "";
        private string toss = "";
        private PlayerRig striker, partner, bowler, umpire, squareUmpire;
        private PlayerRig[] field;
        private Transform ball;
        private float crowd;
        private GroundSound sound;
        private ScoreDisplay display;
        private Vector2 touchStart;
        private float touchStartTime;
        private int finger = -1;
        private bool swiped, contactPlayed, gappedFrame;
        private bool tossWon;
        private bool creaseView;
        private uint nextSession;
        private string logs;
        private ProfilerRecorder drawCalls, triangles;
        private readonly List<float> frameTimes = new List<float>(24000);
        private int peakDraws, peakTriangles;

        private void Awake()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            nextSession = unchecked((uint)DateTime.UtcNow.Ticks);
            metroKit = Kit(new Color(.052f,.31f,.41f), new Color(.075f,.14f,.23f));
            coastalKit = Kit(new Color(.62f,.22f,.18f), new Color(.25f,.095f,.11f));
            var cream = Kit(new Color(.91f,.89f,.71f), new Color(.095f,.13f,.16f));
            striker = new PlayerRig(playerModel,"Striker", metroKit, true, mixamoBases);
            partner = new PlayerRig(playerModel,"Non-striker", metroKit, true, mixamoBases);
            bowler = new PlayerRig(playerModel,"Bowler", coastalKit, false, mixamoBases);
            umpire = new PlayerRig(playerModel,"Bowler's-end umpire", cream, false, null);
            squareUmpire = new PlayerRig(playerModel,"Square-leg umpire", cream, false, null);
            field = new PlayerRig[Powerplay.Positions.Count];
            for (int i = 0; i < field.Length; i++)
                field[i] = new PlayerRig(playerModel,Powerplay.Positions[i].Name, coastalKit, false, mixamoBases);
            var sphere = new GameObject("Custom-simulated cricket ball",typeof(MeshFilter),typeof(MeshRenderer));
            sphere.GetComponent<MeshFilter>().sharedMesh = CricketBallMesh();
            var ballMaterial = new Material(litShader);
            ballMaterial.SetColor("_BaseColor", new Color(.97f,.94f,.79f));
            sphere.GetComponent<Renderer>().sharedMaterial = ballMaterial;
            sphere.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            ball = sphere.transform;
            ball.gameObject.SetActive(false);
            sound = new GroundSound(gameObject);
            if (bigScreen) display = new ScoreDisplay(bigScreen);
            logs = Path.Combine(Application.persistentDataPath, "deliveries.csv");
            drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            Stage(Phase.Toss);
        }

        private static Mesh CricketBallMesh()
        {
            const int segments = 12, bands = 8;
            var vertices = new Vector3[(segments+1)*(bands+1)];
            var normals = new Vector3[vertices.Length];
            var indices = new List<int>(segments*bands*6);
            for (int y = 0; y <= bands; y++) for (int x = 0; x <= segments; x++)
            {
                float latitude = y*Mathf.PI/bands, longitude = x*2*Mathf.PI/segments;
                var normal = new Vector3(Mathf.Sin(latitude)*Mathf.Cos(longitude), Mathf.Cos(latitude), Mathf.Sin(latitude)*Mathf.Sin(longitude));
                int i = y*(segments+1)+x;
                normals[i] = normal; vertices[i] = normal * BallPhysics.Radius;
                if (y == bands || x == segments) continue;
                int down = i+segments+1;
                if (y > 0) indices.AddRange(new[] {i,down,i+1});
                if (y < bands-1) indices.AddRange(new[] {i+1,down,down+1});
            }
            return new Mesh { name = "Cricket ball", vertices = vertices, normals = normals, triangles = indices.ToArray() };
        }

        private Material Kit(Color jersey, Color trousers)
        {
            var palette = new Texture2D(5,1,TextureFormat.RGB24,false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            palette.SetPixels(new[] { jersey, trousers, new Color(.57f,.35f,.25f), new Color(.83f,.85f,.77f), new Color(.71f,.52f,.24f) });
            palette.Apply(false,true);
            var material = new Material(litShader) { name = "Team kit" };
            material.SetTexture("_BaseMap", palette);
            material.SetFloat("_Smoothness", .14f);
            return material;
        }

        private void OnDestroy()
        {
            drawCalls.Dispose(); triangles.Dispose();
            striker?.Dispose(); partner?.Dispose(); bowler?.Dispose();
            umpire?.Dispose(); squareUmpire?.Dispose();
            if (field != null) foreach (var fielder in field) fielder.Dispose();
        }

        private void StartMatch(bool nets, bool heads = true)
        {
            var decision = new TossDecision(nextSession, heads);
            nextSession = decision.MatchSeed;
            tossWon = decision.PlayerWon;
            frameTimes.Clear(); peakDraws = 0; peakTriangles = 0; speed = 0; announcement = "";
            chartOpposition = false;
            PrepareLog();
            display?.Set("0/0", "");
            if (nets)
            {
                match = new MatchSession(nextSession, nets: true);
                SetEnds();
                NextBall();
            }
            else if (tossWon)
            {
                toss = "Metro XI won the toss";
                Stage(Phase.TossChoice);
            }
            else
            {
                bool coastalBats = decision.OppositionBatsFirst;
                toss = coastalBats ? "Coastal XI won the toss and chose to bat" : "Coastal XI won the toss and chose to bowl";
                BeginFullMatch(!coastalBats);
            }
        }

        private void BeginFullMatch(bool batsFirst)
        {
            match = new MatchSession(nextSession, chosenOvers, batsFirst);
            SetEnds();
            Stage(Phase.Summary);
        }

        private void BeginInnings()
        {
            if (match.BetweenInnings) match.StartSecondInnings();
            SetEnds();
            speed = 0;
            display?.Set("0/0", "");
            NextBall();
        }

        private void SetEnds()
        {
            bool bowling = match.IsBowling;
            striker.SetKit(bowling ? coastalKit : metroKit);
            partner.SetKit(bowling ? coastalKit : metroKit);
            bowler.SetKit(bowling ? metroKit : coastalKit);
            foreach (var fielder in field) fielder.SetKit(bowling ? metroKit : coastalKit);
        }

        private void NextBall()
        {
            swipe = Leave; outcome = null; swiped = false; contactPlayed = false; finger = -1;
            announcement = "";
            if (match.IsBowling)
            {
                flight = null;
                releaseError = null;
                patternRead = false;
                if (match.RequiresBowler)
                {
                    selectedField = Fields.ForOver(match.Active.Balls / 6, match.Overs);
                    Stage(Phase.OverSelect);
                }
                else Stage(Phase.Aim);
                return;
            }
            flight = match.Next();
            Stage(Phase.WalkBack);
        }

        private void Stage(Phase next)
        {
            phase = next; timer = 0; hudDirty = true;
            if (next != Phase.Pitch && next != Phase.Shot && next != Phase.Replay) ball.gameObject.SetActive(false);
            if (next == Phase.Toss)
            {
                television.transform.SetPositionAndRotation(MenuEye,Quaternion.LookRotation(-MenuEye));
                television.fieldOfView = MenuFieldOfView;
            }
        }

        private void Update()
        {
            creaseView = false;
            float dt = Time.unscaledDeltaTime;
            timer += Mathf.Min(.09f, dt);
            crowd = Mathf.MoveTowards(crowd, 0, dt * .30f);
            Shader.SetGlobalFloat("_CrowdExcitement", crowd);
            if (phase >= Phase.WalkBack && phase <= Phase.Signal && !match.Player.Nets)
            {
                if (!gappedFrame && dt > 0) frameTimes.Add(dt * 1000);
                gappedFrame = false;
                if (drawCalls.Valid) peakDraws = Mathf.Max(peakDraws, (int)drawCalls.LastValue);
                if (triangles.Valid) peakTriangles = Mathf.Max(peakTriangles, (int)triangles.LastValue);
            }

            IdlePlayers();
            switch (phase)
            {
                case Phase.Toss: case Phase.TossChoice: case Phase.Summary:
                    CameraTo(MenuEye, Vector3.zero, MenuFieldOfView, dt); break;
                case Phase.OverSelect: case Phase.Aim:
                    CameraTo(new Vector3(0, Ground.PitchLength * 1.18f, -Ground.PitchLength * .65f),
                        new Vector3(0, 0, Ground.Bat * .35f), 36, dt);
                    if (phase == Phase.Aim) TrackAim();
                    break;
                case Phase.WalkBack:
                    ball.gameObject.SetActive(false);
                    bowler.Set(Vector3.Lerp(BowlingEnd, RunUpStart, timer / .85f), Vector3.back, Pose.Walk, timer);
                    CreaseCamera(dt);
                    if (timer >= .85f) Stage(Phase.RunUp);
                    break;
                case Phase.RunUp:
                    CreaseCamera(dt);
                    float run = Mathf.Min(timer / RunUp, 1);
                    bowler.Set(Vector3.Lerp(RunUpStart, BowlingEnd, run), Vector3.forward,
                        run > .79f ? Pose.Deliver : Pose.Run, run > .79f ? (run - .79f) / .21f * ReleasePose : timer);
                    if (match.IsBowling)
                    {
                        TrackRelease();
                        if (timer >= RunUp + ReleaseTail && !releaseError.HasValue)
                            releaseError = PlayerBowling.OverstepMs + 1;
                        if (releaseError.HasValue && run >= .96f)
                        {
                            flight = match.Release(aim, releaseError.Value, out swipe, out patternRead);
                            swiped = true;
                            speed = flight.Delivery.Kph;
                            Stage(Phase.Pitch);
                        }
                    }
                    else if (run >= 1) { speed = flight.Delivery.Kph; Stage(Phase.Pitch); }
                    break;
                case Phase.Pitch:
                    CreaseCamera(dt);
                    float pitchTime = timer * PitchRate;
                    if (outcome == null && !match.IsBowling) TrackTouch();
                    PlayPitch(pitchTime);
                    float elapsed = (pitchTime - flight.ContactSeconds) * 1000;
                    if (outcome == null && ((swiped && elapsed >= 0) || elapsed >= Normal.ContactMs))
                    {
                        outcome = match.Play(swipe);
                        if (outcome.AfterBat.Count > 0) { Stage(Phase.Shot); break; }
                    }
                    if (outcome != null && pitchTime >= (flight.Samples.Count-1)*BallPhysics.Step) ShowSignal();
                    break;
                case Phase.Shot:
                    PlayShot(timer, dt);
                    if (timer >= outcome.Duration) ShowSignal();
                    break;
                case Phase.Replay:
                    float replay = timer * ReplayRate + Mathf.Max(-.30f,outcome.Duration-2.1f);
                    if (replay < 0 || outcome.AfterBat.Count == 0)
                    {
                        PlayPitch(flight.ContactSeconds + replay);
                        CameraTo(new Vector3(playerHeight * 3.3f, playerHeight * 1.65f, Ground.Bat - playerHeight * 3.7f),
                            new Vector3(0, playerHeight * .56f, Ground.Bat), 44, dt);
                    }
                    else PlayShot(Mathf.Min(outcome.Duration, replay), dt, true);
                    if (replay >= Mathf.Max(.30f, outcome.Duration)) Stage(Phase.Signal);
                    break;
                case Phase.Signal:
                    ball.gameObject.SetActive(false);
                    CreaseCamera(dt);
                    umpire.Set(new Vector3(.32f,0,-11.9f), Vector3.forward, SignalPose(outcome.Score), timer);
                    if (outcome.Score.Wicket != Dismissal.None)
                        bowler.Set(BowlingEnd + Vector3.forward, Vector3.forward,
                            outcome.Score.Wicket == Dismissal.Lbw ? Pose.Appeal : Pose.Celebrate,timer);
                    if (timer > 1.25f)
                    {
                        if (match.BetweenInnings) Stage(Phase.Summary);
                        else if (match.Active.Complete) FinishMatch();
                        else NextBall();
                    }
                    break;
                case Phase.Result: CameraTo(MenuEye, Vector3.zero, MenuFieldOfView, dt); break;
            }
            striker.HideInBattingView(creaseView && !match.IsBowling);
            RefreshHud();
        }

        private void OnApplicationFocus(bool focus) { gappedFrame = true; if (!focus) finger = aimFinger = -1; }

        private void IdlePlayers()
        {
            striker.Set(Striking, Vector3.back, Pose.Guard, timer);
            partner.Set(RunningEnd, Vector3.forward, Pose.Idle, timer);
            bowler.Set(RunUpStart, Vector3.forward, Pose.Idle, timer);
            umpire.Set(new Vector3(.32f,0,-11.9f), Vector3.forward, Pose.Idle, timer);
            squareUmpire.Set(new Vector3(17,0,8.55f), Vector3.left, Pose.Idle, timer);
            var positions = Fields.Positions(match?.Field ?? FieldPreset.Powerplay);
            for (int i = 0; i < field.Length; i++)
            {
                Vector3 start = World(positions[i].Start);
                field[i].Set(start, Striking - start, i == field.Length - 1 ? Pose.Take : Pose.Idle, timer);
            }
        }

        private void PlayPitch(float elapsed)
        {
            var airborne = Sample(flight.Samples, elapsed);
            PlaceBall(airborne);
            bowler.Set(BowlingEnd + Vector3.forward * Mathf.Clamp01(elapsed * 2.7f), Vector3.forward,
                Pose.Deliver, Mathf.Lerp(ReleasePose, 1, Mathf.Clamp01(elapsed * 2.7f)));
            float relative = elapsed - flight.ContactSeconds;
            if (relative > -.19f && relative < 0)
                striker.Set(Striking,Vector3.back,Pose.Backlift,elapsed);
            if (relative >= 0 && outcome != null)
            {
                var pose = outcome.Stroke.Shot == Shot.Leave ? Pose.Leave : Pose.Swing;
                striker.Set(Striking,Vector3.back,pose,.26f+relative*3,outcome.Stroke.Shot,outcome.Stroke.Lofted);
            }
            if (airborne.z > 10.2f)
            {
                Vector3 keeper = World(Fields.Positions(match.Field)[field.Length-1].Start);
                keeper.x += Mathf.Clamp(airborne.x,-1.1f,1.1f) * Mathf.Clamp01((airborne.z-10.2f)/2.1f);
                field[field.Length-1].Set(keeper,Vector3.back,Pose.Take,relative);
            }
        }

        private void PlayShot(float seconds, float dt, bool replay = false)
        {
            Vector3 p = Sample(outcome.AfterBat, seconds);
            float running = Mathf.Min(seconds / Normal.RunSeconds, outcome.Score.AttemptedRuns);
            if (outcome.Score.AttemptedRuns > 0 && seconds > .22f)
            {
                float travel = Mathf.PingPong(running, 1);
                var direction = ((int)running & 1) == 0 ? Vector3.back : Vector3.forward;
                var pose = running < outcome.Score.AttemptedRuns ? Pose.Run : Pose.Guard;
                striker.Set(Vector3.Lerp(Striking, RunningEnd + Vector3.right * .8f, travel), direction, pose, seconds);
                partner.Set(Vector3.Lerp(RunningEnd, Striking - Vector3.right * .8f, travel), -direction, pose, seconds);
            }
            else striker.Set(Striking, Vector3.back, Pose.Swing, .27f + seconds * 3, outcome.Stroke.Shot, outcome.Stroke.Lofted);

            if (outcome.Chaser >= 0)
            {
                Vector3 start = World(Fields.Positions(match.Field)[outcome.Chaser].Start);
                Vector3 caught = World(outcome.FieldingPoint); caught.y = 0;
                float progress = Mathf.Clamp01((seconds - .24f) / Mathf.Max(.18f, outcome.FieldingSeconds - .24f));
                bool retrieved = seconds >= outcome.FieldingSeconds;
                Pose pose = !retrieved ? Pose.Run : outcome.Score.Wicket == Dismissal.Caught ? Pose.Catch :
                    seconds < outcome.FieldingSeconds + .30f ? Pose.PickUp : Pose.Throw;
                Vector3 chasePosition = Vector3.Lerp(start,caught,progress);
                field[outcome.Chaser].Set(chasePosition, retrieved ? -caught + RunningEnd : p - chasePosition,
                    pose, retrieved ? Mathf.Clamp01((seconds - outcome.FieldingSeconds - .3f) * 2.5f) : seconds);
                if (retrieved && outcome.Score.Wicket != Dismissal.Caught)
                {
                    Vector3 stumps = new Vector3(0, .5f, Mathf.Sign(caught.z) * Ground.Stumps);
                    float fraction = Mathf.Clamp01((seconds - outcome.FieldingSeconds - .45f) / (Vector3.Distance(caught, stumps) / 24));
                    p = Vector3.Lerp(caught + Vector3.up * .27f, stumps, fraction) + Vector3.up * (Mathf.Sin(fraction * Mathf.PI) * 1.4f);
                }
            }
            if (!replay && !contactPlayed) { sound.PlayHit(); contactPlayed = true; }
            PlaceBall(p);
            var flat = new Vector3(p.x, 0, p.z) - Striking;
            var directionFromCrease = flat.sqrMagnitude > .01f ? flat.normalized : Vector3.back;
            var side = Vector3.Cross(directionFromCrease, Vector3.up);
            if (!replay && seconds < .22f) CreaseCamera(dt);
            else CameraTo(p - directionFromCrease * (replay ? 7 : 14) + side * 6 +
                Vector3.up * playerHeight * (replay ? 2.2f : 4.4f), p + directionFromCrease * 5, 51, dt);
        }

        private void ShowSignal()
        {
            var score = outcome.Score;
            var innings = match.Active;
            int needed = innings.Target == 0 ? int.MaxValue : innings.Needed;
            match.Finish(swipe, outcome);
            var records = innings.Records;
            Log(innings.Nets ? "NETS" : match.IsBowling ? "COASTAL" : "METRO", records[records.Count - 1], needed);
            announcement = score.Wicket != Dismissal.None ? "OUT!  " + WicketLabel(score.Wicket) : score.Boundary == 6 ? "SIX!" :
                score.Boundary == 4 ? "FOUR!" : score.Extra == Extra.Wide ? "WIDE" : score.Extra == Extra.NoBall ? "NO BALL" :
                score.BatRuns == 0 ? "DOT BALL" : score.BatRuns == 1 ? "1 RUN" : $"{score.BatRuns} RUNS";
            string board = score.Wicket != Dismissal.None ? "OUT!" : score.Boundary == 6 ? "SIX!" : score.Boundary == 4 ? "FOUR!" : "";
            display?.Set($"{innings.Runs}/{innings.Wickets}", board);
            if (board.Length > 0) { crowd = 1; sound.Swell(score.Wicket == Dismissal.Lbw); }
            Stage(score.Boundary == 6 || score.Wicket != Dismissal.None ? Phase.Replay : Phase.Signal);
        }

        private static Pose SignalPose(ScoreBall score) => score.Wicket != Dismissal.None ? Pose.Out : score.Extra == Extra.Wide ? Pose.Wide :
            score.Extra == Extra.NoBall ? Pose.NoBall : score.Boundary == 6 ? Pose.Six : score.Boundary == 4 ? Pose.Four : Pose.Idle;
        private static string WicketLabel(Dismissal wicket) => wicket == Dismissal.Lbw ? "LBW" : wicket == Dismissal.RunOut ? "RUN OUT" : wicket.ToString().ToUpperInvariant();
        private static Vector3 World(V p) => new Vector3(p.X,p.Y,p.Z);

        private static Vector3 Sample(IReadOnlyList<Ball> samples, float seconds)
        {
            float frame = Mathf.Clamp(seconds / BallPhysics.Step, 0, samples.Count - 1);
            int first = (int)frame;
            return Vector3.Lerp(World(samples[first].Position), World(samples[Mathf.Min(first + 1, samples.Count - 1)].Position), frame - first);
        }

        private void PlaceBall(Vector3 p) { ball.gameObject.SetActive(true); ball.position = p; }

        private void CreaseCamera(float dt)
        {
            creaseView = true;
            var eye = new Vector3(playerHeight * .42f, playerHeight * 2.34f, RunUpStart.z - playerHeight * 5.1f);
            var target = new Vector3(0, playerHeight * .56f, Ground.Bat - playerHeight * .9f);
            CameraTo(eye, target, 43, dt);
        }

        private void CameraTo(Vector3 position, Vector3 target, float zoom, float dt)
        {
            float response = 1 - Mathf.Exp(-dt * 8);
            television.transform.position = Vector3.Lerp(television.transform.position, position, response);
            var look = Quaternion.LookRotation(target - television.transform.position);
            television.transform.rotation = Quaternion.Slerp(television.transform.rotation, look, response);
            television.fieldOfView = Mathf.Lerp(television.fieldOfView, zoom, response);
        }

        private void TrackTouch()
        {
            if (swiped) return;
            for (int i = 0; i < Input.touchCount; i++)
            {
                var touch = Input.GetTouch(i);
                if (touch.phase == TouchPhase.Began && finger < 0) BeginSwipe(touch.fingerId,touch.position);
                if (touch.fingerId == finger && touch.phase == TouchPhase.Ended) EndSwipe(touch.position);
                if (touch.fingerId == finger && touch.phase == TouchPhase.Canceled) finger = -1;
            }
            if (!Application.isEditor || Input.touchCount > 0) return;
            if (Input.GetMouseButtonDown(0)) BeginSwipe(100,Input.mousePosition);
            if (Input.GetMouseButtonUp(0) && finger == 100) EndSwipe(Input.mousePosition);
        }

        private void BeginSwipe(int id, Vector2 start) { finger = id; touchStart = start; touchStartTime = Time.unscaledTime; }
        private void EndSwipe(Vector2 end)
        {
            finger = -1;
            Vector2 offset = (end - touchStart) / Mathf.Min(Screen.width, Screen.height);
            if (offset.magnitude < Normal.MinimumSwipe) return;
            int timing = Mathf.RoundToInt((timer * PitchRate - flight.ContactSeconds) * 1000);
            swipe = new Swipe(offset.x, offset.y, Time.unscaledTime - touchStartTime, timing);
            swiped = true;
        }

        private void Log(string side, DeliveryRecord record, int runsNeeded)
        {
            Debug.Log($"{side} delivery seed {record.Seed} / session {match.Seed}, {record.Score.Total} runs, {record.Score.Wicket}");
            var plan = flight.Delivery;
            string execution = releaseError.HasValue
                ? FormattableString.Invariant($"player,{match.BowlerIndex},{aim.X:R},{aim.Z:R},{releaseError.Value},{PlayerBowling.Grade(releaseError.Value)},{patternRead}")
                : "ai,,,,,,";
            Append(FormattableString.Invariant($"{side},{match.Seed},{record.Seed},{record.Swipe.X:R},{record.Swipe.Y:R},{record.Swipe.Seconds:R},{record.Swipe.TimingMs},{record.Speed:R},{record.FreeHit},{runsNeeded},{record.Score.BatRuns},{record.Score.Extra},{record.Score.Wicket},{match.InningsNumber},{match.Field},{plan.Type},{plan.Line},{plan.Length},{plan.AtBatX:R},{plan.BounceZ:R},{plan.Swing:R},{plan.Spin:R},{plan.NoBall},{execution}"));
        }

        private const string LogColumns = "innings,session_seed,delivery_seed,swipe_x,swipe_y,swipe_seconds,timing_ms,kph,free_hit,runs_needed,bat_runs,extra,wicket";
        private const string MatchColumns = ",innings_number,field,type,line,length,at_bat_x,bounce_z,swing,spin,no_ball,bowling,bowler,aim_x,aim_z,release_ms,release_quality,pattern_read";

        private void PrepareLog()
        {
            if (!File.Exists(logs)) { Append(LogColumns + MatchColumns); return; }
            try
            {
                var rows = File.ReadAllLines(logs);
                if (rows.Length == 0) { Append(LogColumns + MatchColumns); return; }
                if (rows[0] != LogColumns) return;
                rows[0] += MatchColumns;
                for (int i = 1; i < rows.Length; i++) rows[i] += ",,,,,,,,,,,,,,,,,";
                string temporary = logs + ".tmp";
                File.WriteAllLines(temporary, rows);
                File.Replace(temporary, logs, null);
            }
            catch (IOException error) { Debug.LogWarning(error.Message); }
        }

        private void Append(string row)
        {
            try { File.AppendAllText(logs, row + "\n"); }
            catch (IOException error) { Debug.LogWarning(error.Message); }
        }

        private void FinishMatch()
        {
            float elapsed = 0;
            for (int i = 0; i < frameTimes.Count; i++) elapsed += frameTimes[i];
            frameTimes.Sort();
            int p99 = Mathf.Max(0, Mathf.CeilToInt(frameTimes.Count * .99f) - 1);
            float avg = elapsed > 0 ? 1000 * frameTimes.Count / elapsed : 0;
            float p99Ms = frameTimes.Count > 0 ? frameTimes[p99] : 0;
            string report = FormattableString.Invariant($"RGC_DEVICE model={SystemInfo.deviceModel} ram_mib={SystemInfo.systemMemorySize} frames={frameTimes.Count} avg_fps={avg:F2} p99_ms={p99Ms:F2} peak_draw_calls={peakDraws} peak_triangles={peakTriangles} render_counters_valid={drawCalls.Valid && triangles.Valid} overs={match.Overs} session_seed={match.Seed} toss_won={tossWon} bats_first={match.PlayerBatsFirst} metro_runs={match.Player.Runs} coastal_runs={match.Opposition.Runs} result={match.Result}");
            Debug.Log(report);
            try { File.WriteAllText(Path.Combine(Application.persistentDataPath, "last-chase-performance.txt"), report); }
            catch (IOException error) { Debug.LogWarning(error.Message); }
            Stage(Phase.Result);
        }
    }
}
