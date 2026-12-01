using System;
using System.Collections.Generic;
using RealGroundCricket.MatchLogic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RealGroundCricket.Presentation
{
    public sealed partial class Broadcast
    {
        public Shader unlitShader;
        private const float SwingSeconds = .12f;
        private readonly Dictionary<int,(Vector2 Start,double At,bool Latched)> batTouches =
            new Dictionary<int,(Vector2 Start,double At,bool Latched)>(8);
        private BattingInput batInput;
        private double contactAt, gestureAt = double.NegativeInfinity;
        private Stroke gesture;
        private bool leaveTapped;
        private int deliveryNumber, swipeSequence;
        private Transform blob, landingMarker;
        private TrailRenderer streak;
        private Vector3 landing;
        private bool hasLanding;

        private void BeginBattingInput()
        {
            deliveryNumber++;
            batTouches.Clear();
            batInput = default;
            gestureAt = double.NegativeInfinity;
            leaveTapped = false;
        }

        private void PollBatting(double plannedContact)
        {
            double now = Time.unscaledTimeAsDouble;
            for (int i = 0; i < Input.touchCount; i++)
            {
                var touch = Input.GetTouch(i);
                TrackBatFinger(touch.fingerId, touch.position, touch.phase, now, plannedContact);
            }
            if (!Application.isEditor || Input.touchCount != 0) return;
            if (Input.GetMouseButtonDown(0)) TrackBatFinger(-1,Input.mousePosition,TouchPhase.Began,now,plannedContact);
            else if (Input.GetMouseButtonUp(0)) TrackBatFinger(-1,Input.mousePosition,TouchPhase.Ended,now,plannedContact);
            else if (Input.GetMouseButton(0)) TrackBatFinger(-1,Input.mousePosition,TouchPhase.Moved,now,plannedContact);
        }

        private void TrackBatFinger(int id,Vector2 position,TouchPhase state,double now,double plannedContact)
        {
            if (state == TouchPhase.Began) { batTouches[id] = (position,now,false); return; }
            if (!batTouches.TryGetValue(id,out var touch)) return;
            if (state == TouchPhase.Canceled) { batTouches.Remove(id); return; }
            if (!touch.Latched)
            {
                Vector2 offset = (position - touch.Start) / Mathf.Max(1,Mathf.Min(Screen.width,Screen.height));
                if (offset.magnitude >= Normal.MinimumSwipe)
                {
                    var input = new Swipe(offset.x,offset.y,(float)(now-touch.At),TimingError(now,plannedContact));
                    gesture = Stroke.Read(input);
                    gestureAt = now;
                    sound.Whoosh(gesture.Timing);
                    bool accepted = InBattingWindow && outcome == null && !leaveTapped && batInput.Offer(input, now);
                    Debug.Log(FormattableString.Invariant($"RGC_SWIPE session={match.Seed} delivery={deliveryNumber} sequence={++swipeSequence} time_s={now:F6} x={input.X:R} y={input.Y:R} timing_ms={input.TimingMs} buffered={accepted}"));
                    batTouches[id] = (touch.Start,touch.At,true);
                }
                else if (state == TouchPhase.Ended && now - touch.At < .30 && InBattingWindow && !batInput.Consumed && outcome == null)
                {
                    leaveTapped = true;
                    gesture = Stroke.Read(Leave);
                    gestureAt = now;
                }
            }
            if (state == TouchPhase.Ended) batTouches.Remove(id);
        }

        private static int TimingError(double time,double contact) =>
            Mathf.RoundToInt((float)((time-contact)*1000));

        private bool InBattingWindow => phase == Phase.Pitch || timer >= RunUp-Normal.SwipeBufferSeconds;

        private void ConsumeBattingInput(double now)
        {
            if (!batInput.TryConsume(now,out var captured,out double at)) return;
            swipe = new Swipe(captured.X,captured.Y,captured.Seconds,TimingError(at,contactAt));
            swiped = true;
            Debug.Log($"RGC_SWIPE_CONSUMED session={match.Seed} delivery={deliveryNumber} timing_ms={swipe.TimingMs}");
        }

        private void ApplyBatGesture()
        {
            if (match == null || match.IsBowling ||
                (phase != Phase.RunUp && phase != Phase.Pitch && phase != Phase.Shot)) return;
            float age = (float)(Time.unscaledTimeAsDouble-gestureAt);
            if (age < 0 || age >= SwingSeconds) return;
            striker.Set(Striking,Vector3.back,gesture.Shot == Shot.Leave ? Pose.Leave : Pose.Swing,
                Mathf.Lerp(.12f,.94f,age/SwingSeconds),gesture.Shot,gesture.Lofted);
        }

        private void BeginPitch()
        {
            contactAt = Time.unscaledTimeAsDouble + flight.ContactSeconds / PitchRate;
            speed = flight.Delivery.Kph;
            hasLanding = false;
            for (int i = 1; i < flight.Samples.Count; i++)
            {
                if (flight.Samples[i].Bounces == 0) continue;
                landing = World(flight.Samples[i].Position);
                landing.y = .045f;
                hasLanding = true;
                break;
            }
            if (openingInProgress) FinishOpening();
            Stage(Phase.Pitch);
        }

        private void CreateBallEffects(GameObject sphere)
        {
            var pale = new Material(unlitShader);
            pale.SetColor("_BaseColor",new Color(1,.86f,.41f));
            var dark = new Material(unlitShader);
            dark.SetColor("_BaseColor",new Color(.10f,.14f,.085f));
            blob = PitchDisc("Ball shadow",dark,.11f,false);
            landingMarker = PitchDisc("Landing marker",pale,.23f,true);
            streak = sphere.AddComponent<TrailRenderer>();
            streak.sharedMaterial = pale;
            streak.time = .30f;
            streak.startWidth = .055f;
            streak.endWidth = .008f;
            streak.minVertexDistance = .05f;
            streak.shadowCastingMode = ShadowCastingMode.Off;
            streak.receiveShadows = false;
        }

        private static Transform PitchDisc(string title,Material material,float radius,bool ring)
        {
            const int sides = 20;
            var vertices = new Vector3[sides*2];
            var indices = new int[sides*6];
            for (int i = 0; i < sides; i++)
            {
                float a = i*2*Mathf.PI/sides;
                vertices[i*2] = new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)) * radius;
                vertices[i*2+1] = vertices[i*2] * (ring ? .76f : .02f);
                int next = (i+1)%sides*2;
                int j = 6*i;
                indices[j]=i*2; indices[j+1]=i*2+1; indices[j+2]=next;
                indices[j+3]=next; indices[j+4]=i*2+1; indices[j+5]=next+1;
            }
            var mesh = new Mesh { name = title, vertices = vertices, triangles = indices };
            mesh.RecalculateBounds();
            var disk = new GameObject(title,typeof(MeshFilter),typeof(MeshRenderer));
            disk.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = disk.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            disk.SetActive(false);
            return disk.transform;
        }

        private void HideBall()
        {
            ball.gameObject.SetActive(false);
            blob.gameObject.SetActive(false);
            landingMarker.gameObject.SetActive(false);
            streak.Clear();
        }
    }
}
