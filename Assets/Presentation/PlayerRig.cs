using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Playables;
using UnityEngine.Animations;
using RealGroundCricket.MatchLogic;

namespace RealGroundCricket.Presentation
{
    internal enum Pose { Idle, Guard, Backlift, Leave, Run, Walk, Swing, Deliver, Take, PickUp, Throw, Catch, Appeal, Four, Six, Out, Wide, NoBall, Celebrate }

    internal sealed class PlayerRig
    {
        private enum Joint { Hips, Spine, Chest, Neck, Head, RightUpperArm, RightLowerArm, RightHand,
            LeftUpperArm, LeftLowerArm, LeftHand, RightUpperLeg, RightLowerLeg, RightFoot, LeftUpperLeg, LeftLowerLeg, LeftFoot }

        private static readonly string[] HumanJointNames = {
            "Hips", "Spine", "Chest", "Neck", "Head", "Right Upper Arm", "Right Lower Arm", "Right Hand",
            "Left Upper Arm", "Left Lower Arm", "Left Hand", "Right Upper Leg", "Right Lower Leg", "Right Foot",
            "Left Upper Leg", "Left Lower Leg", "Left Foot" };
        private readonly Transform[] joints = new Transform[17];
        private readonly Vector3[] restPositions = new Vector3[17];
        private readonly Quaternion[] restRotations = new Quaternion[17];
        private readonly Vector3[] neutralPositions = new Vector3[17];
        private readonly Quaternion[] neutralRotations = new Quaternion[17];
        private readonly Quaternion[] modelBasis = new Quaternion[17];
        private readonly SkinnedMeshRenderer[] skins;
        private readonly Transform root;
        private readonly bool batter;
        private PlayableGraph graph;
        private AnimationClipPlayable[] bases;
        private AnimationMixerPlayable mixer;
        private readonly float rightSide, leftSide;
        private bool hiddenInBattingView;
        private bool proceduralIdle;
        public Vector3 Position => root.position;

        public PlayerRig(GameObject prefab, string label, Material material, bool batter, AnimationClip[] clips)
        {
            this.batter = batter;
            root = Object.Instantiate(prefab).transform;
            root.name = label;
            skins = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var skin in skins)
            {
                skin.gameObject.SetActive(skin.gameObject.name == "Athlete" ||
                    skin.gameObject.name == (batter ? "Batting Gear" : "Fielder Cap"));
                skin.shadowCastingMode = ShadowCastingMode.On;
                skin.localBounds = new Bounds(Vector3.zero,new Vector3(4,4,4));
            }
            SetKit(material);
            foreach (var bone in root.GetComponentsInChildren<Transform>(true))
            {
                int index = System.Array.IndexOf(HumanJointNames, bone.name);
                if (index >= 0) joints[index] = bone;
            }
            for (int i = 0; i < joints.Length; i++)
            {
                if (!joints[i]) throw new System.InvalidOperationException("Missing imported player bone " + HumanJointNames[i]);
                restPositions[i] = joints[i].localPosition;
                restRotations[i] = joints[i].localRotation;
            }
            rightSide = Mathf.Sign(root.InverseTransformPoint(joints[(int)Joint.RightUpperArm].position).x);
            leftSide = Mathf.Sign(root.InverseTransformPoint(joints[(int)Joint.LeftUpperArm].position).x);

            // Drop the resting T-pose arms. All procedural rotations then use model-space axes.
            LowerArm(Joint.RightUpperArm, Joint.RightLowerArm);
            LowerArm(Joint.LeftUpperArm, Joint.LeftLowerArm);
            for (int i = 0; i < joints.Length; i++)
            {
                neutralPositions[i] = joints[i].localPosition;
                neutralRotations[i] = joints[i].localRotation;
                modelBasis[i] = Quaternion.Inverse(root.rotation) * joints[i].rotation;
            }

            var animator = root.GetComponent<Animator>();
            if (animator) animator.applyRootMotion = false;
            if (clips != null && clips.Length == 3 && clips[0] && clips[1] && clips[2])
            {
                if (animator && animator.avatar && animator.avatar.isValid && animator.avatar.isHuman &&
                    clips[0].isHumanMotion && clips[1].isHumanMotion && clips[2].isHumanMotion)
                    BindMixamo(animator, clips);
                else Debug.LogWarning($"Mixamo requires a valid imported humanoid and three humanoid clips for '{label}'. Using procedural animation.",root);
            }
        }

        private void LowerArm(Joint upper, Joint lower)
        {
            var shoulder = joints[(int)upper];
            var elbow = joints[(int)lower];
            shoulder.rotation = Quaternion.FromToRotation(elbow.position-shoulder.position,-root.up) * shoulder.rotation;
        }

        public void SetKit(Material material)
        {
            foreach (var skin in skins) skin.sharedMaterial = material;
        }

        public void HideInBattingView(bool hide)
        {
            if (hide == hiddenInBattingView) return;
            hiddenInBattingView = hide;
            foreach (var skin in skins)
                skin.shadowCastingMode = hide ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }

        private void BindMixamo(Animator animator, AnimationClip[] clips)
        {
            graph = PlayableGraph.Create(root.name);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, 3);
            bases = new AnimationClipPlayable[3];
            for (int i = 0; i < bases.Length; i++)
            {
                bases[i] = AnimationClipPlayable.Create(graph, clips[i]);
                graph.Connect(bases[i], 0, mixer, i);
            }
            AnimationPlayableOutput.Create(graph, "Mixamo bases", animator).SetSourcePlayable(mixer);
            graph.Play();
        }

        private void ResetBones(Vector3[] positions, Quaternion[] rotations)
        {
            for (int i = 0; i < joints.Length; i++)
            {
                joints[i].localPosition = positions[i];
                joints[i].localRotation = rotations[i];
            }
        }
        public void Dispose() { if (graph.IsValid()) graph.Destroy(); Object.Destroy(root.gameObject); }

        public void Set(Vector3 position, Vector3 look, Pose pose, float t, Shot shot = Shot.Leave, bool loft = false)
        {
            root.position = position;
            var level = Vector3.ProjectOnPlane(look,Vector3.up);
            if (level.sqrMagnitude > .001f) root.rotation = Quaternion.LookRotation(level);
            if (graph.IsValid() && (pose == Pose.Idle || pose == Pose.Run || pose == Pose.Celebrate))
            {
                proceduralIdle = false;
                ResetBones(restPositions, restRotations);
                int index = pose == Pose.Idle ? 0 : pose == Pose.Run ? 1 : 2;
                for (int i = 0; i < bases.Length; i++) mixer.SetInputWeight(i, i == index ? 1 : 0);
                bases[index].SetTime(t % bases[index].GetAnimationClip().length); graph.Evaluate(0);
                root.position = position;
                if (level.sqrMagnitude > .001f) root.rotation = Quaternion.LookRotation(level);
                return;
            }
            if (pose != Pose.Idle || !proceduralIdle) ResetBones(neutralPositions, neutralRotations);
            proceduralIdle = pose == Pose.Idle;
            float stride = Mathf.Sin(t * (pose == Pose.Walk ? 6 : 12));
            switch (pose)
            {
                case Pose.Run: case Pose.Walk:
                    Leg(35 * stride, -35 * stride); Arms(-31*stride,31*stride,8); Rotate(2,12,0,0); break;
                case Pose.Guard:
                    float tap = Mathf.Pow(Mathf.Max(0,Mathf.Cos(t*7)),4);
                    Arms(-30,-42,13); Rotate(6,-18+21*tap,0,0); Rotate(2,11,-18,2*Mathf.Sin(t*4)); Leg(-10,-6); break;
                case Pose.Backlift:
                    Arms(77,51,13); Rotate(6,-52,0,0); Rotate(2,12,-31,0); Leg(-13,-7); break;
                case Pose.Leave:
                    float withdrawal = Mathf.Clamp01(t);
                    MoveHips(new Vector3(-.12f,0,-.14f) * withdrawal);
                    Arms(34,24,9); Rotate(2,-9,-27,10); break;
                case Pose.Deliver:
                    float wind = Mathf.Lerp(72,-235,Mathf.Clamp01(t));
                    Arms(wind,-45,9); Rotate(2,Mathf.Lerp(-16,38,t),Mathf.Lerp(-46,20,t),0); Leg(-29,20); break;
                case Pose.Swing:
                    float angle = shot == Shot.Pull ? 82 : shot == Shot.Cut ? -58 : shot == Shot.CoverDrive ? -37 : shot == Shot.OnDrive ? 40 : 5;
                    float p = Mathf.Clamp01(t); float arc = Mathf.Lerp(78,-140,p);
                    Rotate(2,20-18*p,Mathf.Lerp(-40,angle,p),-8*p); Arms(arc,arc+22,loft ? 29 : 8);
                    Rotate(6,Mathf.Lerp(-60,-6,p),-angle*.35f,0); Leg(-20,9); break;
                case Pose.Take: case Pose.PickUp:
                    MoveHips(Vector3.down * (pose == Pose.Take ? .29f + .028f*Mathf.Sin(t*5) : .42f));
                    Leg(-45,-38); Rotate(12,68,0,0); Rotate(15,68,0,0);
                    Arms(-57+8*Mathf.Sin(t*6),-57+8*Mathf.Sin(t*6),9); break;
                case Pose.Throw: Arms(Mathf.Lerp(-170,20,t),-35,19); Rotate(2,18,35*(1-t),0); break;
                case Pose.Catch: Arms(-148,-148,8); Rotate(6,-24,0,0); Rotate(9,-24,0,0); break;
                case Pose.Appeal: case Pose.Six: case Pose.Celebrate: Arms(-179,-179,6); break;
                case Pose.Out: Arms(-171,0,4); break;
                case Pose.Wide: Arms(0,0,90); break;
                case Pose.NoBall: Arms(0,0,90); Rotate(8,0,0,0); break;
                case Pose.Four: Rotate(5,-38,0,rightSide * 52 * Mathf.Sin(t*6)); break;
                default:
                    float ready = Mathf.Sin(t*3+rightSide);
                    Rotate(2,2.3f*ready,5*ready,2*ready);
                    Rotate(4,0,7*Mathf.Sin(t*2),0);
                    Arms((batter ? -12 : -4)+5*ready,(batter ? -10 : -5)-5*ready,9);
                    break;
            }
        }

        private void MoveHips(Vector3 offset) => joints[0].localPosition +=
            joints[0].parent.InverseTransformVector(root.TransformVector(offset));

        private void Rotate(int i, float x, float y, float z) => joints[i].localRotation =
            neutralRotations[i] * Quaternion.Inverse(modelBasis[i]) * Quaternion.Euler(x,y,z) * modelBasis[i];
        private void Leg(float a,float b) { Rotate(11,a,0,0); Rotate(14,b,0,0); }
        private void Arms(float a,float b,float spread) { Rotate(5,a,0,rightSide*spread); Rotate(8,b,0,leftSide*spread); }
    }
}
