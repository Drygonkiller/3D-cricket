using System;
using UnityEngine;

namespace RealGroundCricket.Presentation
{
    public sealed partial class Broadcast
    {
        private const float PanSeconds = 3.5f, CardSeconds = 2.5f, LineupSeconds = 3, WalkSeconds = 4.5f, HushSeconds = 1.5f;
        private bool openingInProgress, openingSkipped;
        private double openingStart, skipAt;
        private float openingAutomatic;

        private bool OpeningWaitsForInput => phase == Phase.OpeningToss || phase == Phase.TossChoice ||
            phase == Phase.OverSelect || phase == Phase.Aim;

        private void StartOpening()
        {
            openingStart = Time.unscaledTimeAsDouble;
            openingAutomatic = 0;
            openingInProgress = true;
            openingSkipped = false;
            Stage(Phase.OpeningPan);
        }

        private void SkipOpening()
        {
            if (openingSkipped) return;
            openingSkipped = true;
            skipAt = Time.unscaledTimeAsDouble;
            openingAutomatic = 0;
            if (phase == Phase.OpeningPan || phase == Phase.OpeningCard) Stage(Phase.OpeningToss);
            else if (phase == Phase.Lineups || phase == Phase.WalkOut || phase == Phase.Hush)
            {
                sound.Hush(false);
                NextBall();
            }
        }

        private void ContinueOpening()
        {
            if (openingSkipped) NextBall();
            else Stage(Phase.Lineups);
        }

        private void FinishOpening()
        {
            double now = Time.unscaledTimeAsDouble;
            Debug.Log(FormattableString.Invariant($"RGC_OPENING session={match.Seed} skipped={openingSkipped} automatic_s={openingAutomatic:F2} wall_s={now-(openingSkipped ? skipAt : openingStart):F2}"));
            openingInProgress = false;
            sound.Hush(false);
        }

        private void AnimateOpening(float dt)
        {
            switch (phase)
            {
                case Phase.OpeningPan:
                    float pan = Mathf.SmoothStep(0,1,timer/PanSeconds);
                    CameraTo(Vector3.Lerp(MenuEye,new Vector3(19,39,-97),pan),Vector3.zero,MenuFieldOfView,dt);
                    if (timer >= PanSeconds) Stage(Phase.OpeningCard);
                    break;
                case Phase.OpeningCard:
                    CameraTo(new Vector3(19,39,-97),Vector3.zero,MenuFieldOfView,dt);
                    if (timer >= CardSeconds) Stage(Phase.OpeningToss);
                    break;
                case Phase.OpeningToss: case Phase.TossChoice: case Phase.Lineups:
                    CameraTo(new Vector3(7,5,-12),new Vector3(0,1,-2),45,dt);
                    umpire.Set(new Vector3(0,0,-2),Vector3.back,Pose.Idle,timer);
                    striker.Set(new Vector3(-.8f,0,-1.8f),Vector3.right,Pose.Idle,timer);
                    bowler.Set(new Vector3(.8f,0,-1.8f),Vector3.left,Pose.Idle,timer);
                    if (phase == Phase.Lineups && timer >= LineupSeconds)
                    {
                        sound.Swell(false);
                        crowd = 1;
                        Stage(Phase.WalkOut);
                    }
                    break;
                case Phase.WalkOut:
                    float walk = Mathf.Clamp01(timer/WalkSeconds);
                    var entry = new Vector3(-15,0,2);
                    striker.Set(Vector3.Lerp(entry,Striking,walk),Striking-entry,Pose.Walk,timer);
                    partner.Set(Vector3.Lerp(entry+Vector3.forward,RunningEnd,walk),RunningEnd-entry,Pose.Walk,timer);
                    CameraTo(new Vector3(-19,6,-8),Vector3.Lerp(entry,Vector3.zero,walk)+Vector3.up,47,dt);
                    if (timer >= WalkSeconds) { sound.Hush(true); Stage(Phase.Hush); }
                    break;
                case Phase.Hush:
                    CameraTo(new Vector3(7,4,-18),new Vector3(0,1,4),44,dt);
                    if (timer >= HushSeconds) NextBall();
                    break;
            }
        }
    }
}
