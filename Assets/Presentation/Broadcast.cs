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

        private enum Phase { Toss, OpeningPan, OpeningCard, OpeningToss, TossChoice, Lineups, WalkOut, Hush,
            Summary, OverSelect, Aim, WalkBack, RunUp, Pitch, Shot, Signal, Result }
        private static readonly Vector3 Striking = new Vector3(.29f, 0, Ground.Bat + .19f);
        private static readonly Vector3 RunningEnd = new Vector3(-.47f, 0, -8.83f);
        private static readonly Vector3 BowlingEnd = new Vector3(-.34f, 0, -9.56f);
        private static readonly Vector3 RunUpStart = new Vector3(-.42f, 0, -22.8f);
        public static readonly Vector3 MenuEye = new Vector3(Ground.SquareBoundary * 1.24f, 59, -88);
        public const float MenuFieldOfView = 52;
        private const float PitchRate = .87f;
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
        private bool swiped, gappedFrame;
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
            CreateBallEffects(sphere);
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
                normals[i] = normal; vertices[i] = normal * (BallPhysics.Radius * 1.4f);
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
            if (openingInProgress) ContinueOpening();
            else Stage(Phase.Summary);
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
            swipe = Leave; outcome = null; swiped = false;
            BeginBattingInput();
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
            if (next != Phase.Pitch && next != Phase.Shot) HideBall();
            if (next == Phase.Toss)
            {
                openingInProgress = false;
                sound.Hush(false);
                television.transform.SetPositionAndRotation(MenuEye,Quaternion.LookRotation(-MenuEye));
                television.fieldOfView = MenuFieldOfView;
            }
        }

        private void Update()
        {
            creaseView = false;
            float dt = Time.unscaledDeltaTime;
            timer += dt;
            if (openingInProgress && !OpeningWaitsForInput) openingAutomatic += dt;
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
                case Phase.Toss: case Phase.Summary:
                    CameraTo(MenuEye, Vector3.zero, MenuFieldOfView, dt); break;
                case Phase.OpeningPan: case Phase.OpeningCard: case Phase.OpeningToss: case Phase.TossChoice:
                case Phase.Lineups: case Phase.WalkOut: case Phase.Hush:
                    AnimateOpening(dt); break;
                case Phase.OverSelect: case Phase.Aim:
                    CameraTo(new Vector3(0, Ground.PitchLength * 1.18f, -Ground.PitchLength * .65f),
                        new Vector3(0, 0, Ground.Bat * .35f), 36, dt);
                    if (phase == Phase.Aim) TrackAim();
                    break;
                case Phase.WalkBack:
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
                            BeginPitch();
                        }
                    }
                    else
                    {
                        double planned = Time.unscaledTimeAsDouble + Mathf.Max(0,RunUp-timer) + flight.ContactSeconds/PitchRate;
                        PollBatting(planned);
                        if (run >= 1)
                        {
                            BeginPitch();
                            ConsumeBattingInput(Time.unscaledTimeAsDouble);
                        }
                    }
                    break;
                case Phase.Pitch:
                    CreaseCamera(dt);
                    double now = Time.unscaledTimeAsDouble;
                    float pitchTime = flight.ContactSeconds + (float)(now-contactAt) * PitchRate;
                    if (!match.IsBowling)
                    {
                        PollBatting(contactAt);
                        if (outcome == null) ConsumeBattingInput(now);
                    }
                    float elapsed = (float)((now-contactAt)*1000);
                    if (outcome == null && (((swiped || leaveTapped) && elapsed >= 0) || elapsed >= Normal.ContactMs))
                    {
                        outcome = match.Play(swipe);
                        if (outcome.AfterBat.Count > 0)
                        {
                            sound.PlayHit(outcome.Edge);
                            PlayShot(0,dt);
                            Stage(Phase.Shot);
                            break;
                        }
                    }
                    // Briefly ease the picture near the crease while a late gesture can still be graded.
                    float pictureTime = outcome == null && pitchTime > flight.ContactSeconds
                        ? flight.ContactSeconds + (pitchTime-flight.ContactSeconds)*.16f : pitchTime;
                    PlayPitch(pictureTime);
                    if (outcome != null && pitchTime >= (flight.Samples.Count-1)*BallPhysics.Step) ShowSignal();
                    break;
                case Phase.Shot:
                    PlayShot(timer, dt);
                    if (timer >= outcome.Duration) ShowSignal();
                    break;
                case Phase.Signal:
                    CreaseCamera(dt);
                    umpire.Set(new Vector3(.32f,0,-11.9f), Vector3.forward, SignalPose(outcome.Score), timer);
                    bowler.Set(BowlingEnd + Vector3.forward,Vector3.forward,Pose.Walk,timer);
                    if (outcome.AfterBat.Count == 0)
                    {
                        var keeper = World(Fields.Positions(match.Field)[field.Length-1].Start);
                        float pass = Mathf.Clamp01((timer-.42f)/.76f);
                        field[field.Length-1].Set(keeper,Vector3.back,timer < .40f ? Pose.Take : Pose.Throw,pass);
                        if (pass > 0 && pass < 1)
                            PlaceBall(Vector3.Lerp(keeper + Vector3.up,BowlingEnd + Vector3.up,pass) +
                                Vector3.up * Mathf.Sin(pass*Mathf.PI));
                    }
                    else if (outcome.Chaser >= 0)
                    {
                        Vector3 post = World(Fields.Positions(match.Field)[outcome.Chaser].Start);
                        Vector3 picked = World(outcome.FieldingPoint); picked.y = 0;
                        bool takingCatch = outcome.Score.Wicket == Dismissal.Caught && timer < .45f;
                        field[outcome.Chaser].Set(Vector3.Lerp(picked,post,Mathf.Clamp01(timer/2)),
                            post-picked,takingCatch ? Pose.Catch : Pose.Walk,timer);
                    }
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
            ApplyBatGesture();
            striker.HideInBattingView(creaseView && !match.IsBowling &&
                (television.transform.position-striker.Position).sqrMagnitude < 4 * playerHeight * playerHeight);
            RefreshHud();
        }

        private void OnApplicationFocus(bool focus) { gappedFrame = true; if (!focus) { aimFinger = -1; batTouches.Clear(); } }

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
            landingMarker.gameObject.SetActive(hasLanding && elapsed < flight.ContactSeconds);
            if (hasLanding) landingMarker.position = landing;
            bowler.Set(BowlingEnd + Vector3.forward * Mathf.Clamp01(elapsed * 2.7f), Vector3.forward,
                Pose.Deliver, Mathf.Lerp(ReleasePose, 1, Mathf.Clamp01(elapsed * 2.7f)));
            float relative = elapsed - flight.ContactSeconds;
            if (relative > -.19f && relative < 0)
                striker.Set(Striking,Vector3.back,Pose.Backlift,elapsed);
            if (relative >= 0 && outcome != null && match.IsBowling)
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

        private void PlayShot(float seconds, float dt)
        {
            landingMarker.gameObject.SetActive(false);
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
            else if (match.IsBowling)
                striker.Set(Striking, Vector3.back, Pose.Swing, .27f + seconds * 3, outcome.Stroke.Shot, outcome.Stroke.Lofted);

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
            else
            {
                V target = outcome.AfterBat[outcome.AfterBat.Count-1].Position;
                int closest = Batting.Closest(target,match.Field,out _);
                Vector3 start = World(Fields.Positions(match.Field)[closest].Start);
                Vector3 end = World(target); end.y = 0;
                field[closest].Set(Vector3.MoveTowards(start,end,seconds * Normal.FielderSpeed),end-start,Pose.Run,seconds);
            }
            PlaceBall(p);
            var flat = new Vector3(p.x, 0, p.z) - Striking;
            var directionFromCrease = flat.sqrMagnitude > .01f ? flat.normalized : Vector3.back;
            var side = Vector3.Cross(directionFromCrease, Vector3.up);
            if (seconds < .22f) CreaseCamera(dt);
            else CameraTo(p - directionFromCrease * 14 + side * 6 +
                Vector3.up * playerHeight * 4.4f, p + directionFromCrease * 5, 51, dt);
        }

        private void ShowSignal()
        {
            var score = outcome.Score;
            var innings = match.Active;
            int needed = innings.Target == 0 ? int.MaxValue : innings.Needed;
            match.Finish(swipe, outcome);
            var records = innings.Records;
            Log(innings.Nets ? "NETS" : match.IsBowling ? "COASTAL" : "METRO", records[records.Count - 1], needed);
            Debug.Log($"RGC_BALL session={match.Seed} delivery={deliveryNumber} innings={match.InningsNumber} ball={records.Count} grade={outcome.Stroke.Timing} bat_runs={score.BatRuns} wicket={score.Wicket} boundary={score.Boundary}");
            announcement = score.Wicket != Dismissal.None ? "OUT!  " + WicketLabel(score.Wicket) : score.Boundary == 6 ? "SIX!" :
                score.Boundary == 4 ? "FOUR!" : score.Extra == Extra.Wide ? "WIDE" : score.Extra == Extra.NoBall ? "NO BALL" :
                score.BatRuns == 0 ? "DOT BALL" : score.BatRuns == 1 ? "1 RUN" : $"{score.BatRuns} RUNS";
            string board = score.Wicket != Dismissal.None ? "OUT!" : score.Boundary == 6 ? "SIX!" : score.Boundary == 4 ? "FOUR!" : "";
            display?.Set($"{innings.Runs}/{innings.Wickets}", board);
            if (board.Length > 0) { crowd = 1; sound.Swell(score.Wicket == Dismissal.Lbw); }
            Stage(Phase.Signal);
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

        private void PlaceBall(Vector3 p)
        {
            ball.position = p;
            ball.gameObject.SetActive(true);
            blob.position = new Vector3(p.x,.042f,p.z);
            blob.gameObject.SetActive(true);
        }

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
            var spread = new BattingSpread();
            foreach (var delivery in match.Player.Records) spread.Add(delivery.Score);
            Debug.Log($"RGC_BATTING session={match.Seed} legal={spread.Total} dots={spread.Dots} singles_doubles={spread.OneOrTwo} boundaries={spread.Boundaries} wickets={spread.Wickets}");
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
