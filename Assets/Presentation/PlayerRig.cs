using System.Collections.Generic;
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
        private static readonly int[] Parents = { -1,0,1,2,3,2,5,6,2,8,9,0,11,12,0,14,15 };
        private static readonly Vector3[] Offsets = {
            new Vector3(0,.98f,0), new Vector3(0,.14f,0), new Vector3(0,.29f,0), new Vector3(0,.14f,0), new Vector3(0,.105f,0),
            new Vector3(-.245f,.04f,0), new Vector3(0,-.27f,0), new Vector3(0,-.25f,0),
            new Vector3(.245f,.04f,0), new Vector3(0,-.27f,0), new Vector3(0,-.25f,0),
            new Vector3(-.105f,-.07f,0), new Vector3(0,-.43f,0), new Vector3(0,-.40f,0),
            new Vector3(.105f,-.07f,0), new Vector3(0,-.43f,0), new Vector3(0,-.40f,0) };
        private static readonly Vector3[] Dimensions = {
            new Vector3(.36f,.24f,.25f), new Vector3(.36f,.28f,.24f), new Vector3(.43f,.24f,.26f), new Vector3(.11f,.12f,.11f), new Vector3(.21f,.24f,.2f),
            new Vector3(.13f,.29f,.14f), new Vector3(.105f,.25f,.11f), new Vector3(.105f,.14f,.09f),
            new Vector3(.13f,.29f,.14f), new Vector3(.105f,.25f,.11f), new Vector3(.105f,.14f,.09f),
            new Vector3(.16f,.43f,.17f), new Vector3(.135f,.39f,.135f), new Vector3(.16f,.12f,.26f),
            new Vector3(.16f,.43f,.17f), new Vector3(.135f,.39f,.135f), new Vector3(.16f,.12f,.26f) };
        private readonly Transform[] joints = new Transform[17];
        private readonly Material material;
        private readonly Transform root;
        private readonly bool batter;
        private PlayableGraph graph;
        private AnimationClipPlayable[] bases;
        private AnimationMixerPlayable mixer;

        public Vector3 Position => root.position;
        public const int MaximumTriangles = (17 + 2) * 12;

        public PlayerRig(string label, Material material, bool batter, AnimationClip[] bases)
        {
            this.material = material;
            this.batter = batter;
            root = new GameObject(label).transform;
            for (int i = 0; i < joints.Length; i++)
            {
                joints[i] = new GameObject(((Joint)i).ToString()).transform;
                joints[i].SetParent(Parents[i] < 0 ? root : joints[Parents[i]], false);
                joints[i].localPosition = Offsets[i];
            }
            BindMesh();
            if (bases != null && bases.Length == 3 && bases[0] && bases[1] && bases[2]) BindMixamo(bases);
        }

        private void BindMesh()
        {
            var vertices = new List<Vector3>(); var normals = new List<Vector3>();
            var tex = new List<Vector2>(); var triangles = new List<int>(); var weights = new List<BoneWeight>();
            var binds = new Matrix4x4[joints.Length];
            for (int i = 0; i < joints.Length; i++)
            {
                binds[i] = joints[i].worldToLocalMatrix * root.localToWorldMatrix;
                var center = joints[i].position;
                if ((i >= 5 && i <= 10) || i == 11 || i == 12 || i == 14 || i == 15) center.y -= Dimensions[i].y * .43f;
                if (i == 13 || i == 16) center.z += .065f;
                int shade = i == 3 || i == 4 || i == 6 || i == 7 || i == 9 || i == 10 ? 2 : i >= 11 ? 1 : 0;
                if (i == 13 || i == 16) shade = 3;
                AddBox(center, Dimensions[i], i, shade);
            }
            if (batter)
            {
                AddBox(joints[4].position + Vector3.up * .065f, new Vector3(.23f,.155f,.219f), 4, 1);
                AddBox(joints[7].position + new Vector3(0,-.33f,.073f), new Vector3(.1f,.68f,.055f), 7, 4);
            }
            var mesh = new Mesh { name = "Cricket kit, single skinned mesh", bindposes = binds };
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, tex);
            mesh.SetTriangles(triangles, 0); mesh.boneWeights = weights.ToArray(); mesh.RecalculateBounds();
            var skin = root.gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = mesh; skin.sharedMaterial = material; skin.bones = joints; skin.rootBone = joints[0];
            skin.localBounds = new Bounds(new Vector3(0,.25f,0), new Vector3(3,3,3));
            skin.shadowCastingMode = ShadowCastingMode.On;

            void AddBox(Vector3 center, Vector3 size, int bone, int palette)
            {
                var directions = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                foreach (var normal in directions)
                {
                    Vector3 a = Mathf.Abs(normal.y) > .5f ? Vector3.forward : Vector3.up;
                    Vector3 b = Vector3.Cross(normal, a);
                    int first = vertices.Count;
                    foreach (var corner in new[] { -a-b, a-b, a+b, -a+b })
                    {
                        vertices.Add(center + Vector3.Scale(size * .5f, normal + corner));
                        normals.Add(normal); tex.Add(new Vector2((palette + .5f) / 5f, .5f));
                        weights.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1 });
                    }
                    triangles.AddRange(new[] { first, first+1, first+2, first, first+2, first+3 });
                }
            }
        }

        private void BindMixamo(AnimationClip[] clips)
        {
            var h = new HumanBone[joints.Length];
            var skeleton = new SkeletonBone[joints.Length + 1];
            skeleton[0] = new SkeletonBone { name = root.name, position = Vector3.zero, rotation = Quaternion.identity, scale = Vector3.one };
            for (int i = 0; i < joints.Length; i++)
            {
                h[i] = new HumanBone { boneName = joints[i].name, humanName = HumanJointNames[i], limit = new HumanLimit { useDefaultValues = true } };
                skeleton[i+1] = new SkeletonBone { name = joints[i].name, position = Offsets[i], rotation = Quaternion.identity, scale = Vector3.one };
            }
            // Build a proper T-pose avatar while preserving the authored geometry bind pose.
            var rt = Quaternion.Euler(0,0,-90); var lt = Quaternion.Euler(0,0,90);
            joints[5].localRotation = rt; joints[8].localRotation = lt;
            skeleton[6].rotation = rt; skeleton[9].rotation = lt;
            var description = new HumanDescription { human = h, skeleton = skeleton, armStretch = .05f, legStretch = .05f,
                upperArmTwist = .5f, lowerArmTwist = .5f, upperLegTwist = .5f, lowerLegTwist = .5f, feetSpacing = 0 };
            var avatar = AvatarBuilder.BuildHumanAvatar(root.gameObject, description);
            joints[5].localRotation = Quaternion.identity; joints[8].localRotation = Quaternion.identity;
            if (!avatar || !avatar.isValid || !avatar.isHuman)
            {
                Debug.LogWarning($"Mixamo humanoid avatar validation failed for '{root.name}'. Using procedural animation.", root);
                Object.Destroy(avatar);
                return;
            }
            var animator = root.gameObject.AddComponent<Animator>(); animator.avatar = avatar; animator.applyRootMotion = false;
            graph = PlayableGraph.Create(root.name); graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, 3);
            bases = new AnimationClipPlayable[3];
            for (int i = 0; i < bases.Length; i++)
            { bases[i] = AnimationClipPlayable.Create(graph, clips[i]); graph.Connect(bases[i], 0, mixer, i); }
            AnimationPlayableOutput.Create(graph, "Mixamo bases", animator).SetSourcePlayable(mixer);
            graph.Play();
        }

        public void Dispose() { if (graph.IsValid()) graph.Destroy(); }

        public void Set(Vector3 position, Vector3 look, Pose pose, float t, Shot shot = Shot.Leave, bool loft = false)
        {
            root.position = position;
            var level = Vector3.ProjectOnPlane(look,Vector3.up);
            if (level.sqrMagnitude > .001f) root.rotation = Quaternion.LookRotation(level);
            for (int i = 0; i < joints.Length; i++) { joints[i].localRotation = Quaternion.identity; joints[i].localPosition = Offsets[i]; }
            if (graph.IsValid() && (pose == Pose.Idle || pose == Pose.Run || pose == Pose.Celebrate))
            {
                int index = pose == Pose.Idle ? 0 : pose == Pose.Run ? 1 : 2;
                for (int i = 0; i < bases.Length; i++) mixer.SetInputWeight(i, i == index ? 1 : 0);
                bases[index].SetTime(t % bases[index].GetAnimationClip().length); graph.Evaluate(0);
                root.position = position;
                if (level.sqrMagnitude > .001f) root.rotation = Quaternion.LookRotation(level);
                return;
            }
            float stride = Mathf.Sin(t * (pose == Pose.Walk ? 6 : 12));
            switch (pose)
            {
                case Pose.Run: case Pose.Walk:
                    Leg(35 * stride, -35 * stride); Arms(-31*stride,31*stride,8); Rotate(2,12,0,0); break;
                case Pose.Guard:
                    Arms(-30,-42,13); Rotate(6, -18+10*Mathf.Sin(t*5),0,0); Rotate(2,11,-18,0); Leg(-10,-6); break;
                case Pose.Backlift:
                    Arms(77,51,13); Rotate(6,-52,0,0); Rotate(2,12,-31,0); Leg(-13,-7); break;
                case Pose.Leave:
                    float withdrawal = Mathf.Clamp01(t);
                    joints[0].localPosition += new Vector3(-.12f,0,-.14f) * withdrawal;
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
                    joints[0].localPosition -= Vector3.up * (pose == Pose.Take ? .30f : .42f);
                    Leg(-45,-38); Rotate(12,68,0,0); Rotate(15,68,0,0); Arms(-57,-57,9); break;
                case Pose.Throw: Arms(Mathf.Lerp(-170,20,t),-35,19); Rotate(2,18,35*(1-t),0); break;
                case Pose.Catch: Arms(-148,-148,8); Rotate(6,-24,0,0); Rotate(9,-24,0,0); break;
                case Pose.Appeal: case Pose.Six: case Pose.Celebrate: Arms(-179,-179,6); break;
                case Pose.Out: Arms(-171,0,4); break;
                case Pose.Wide: Arms(0,0,90); break;
                case Pose.NoBall: Arms(0,0,90); Rotate(8,0,0,0); break;
                case Pose.Four: Rotate(5,-38,0,-52 * Mathf.Sin(t*6)); break;
                default: if (batter) Arms(-12,-10,9); break;
            }
        }

        private void Rotate(int i, float x, float y, float z) => joints[i].localRotation = Quaternion.Euler(x,y,z);
        private void Leg(float a,float b) { Rotate(11,a,0,0); Rotate(14,b,0,0); }
        private void Arms(float a,float b,float spread) { Rotate(5,a,0,-spread); Rotate(8,b,0,spread); }
    }
}
