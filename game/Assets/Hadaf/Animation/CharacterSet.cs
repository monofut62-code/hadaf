using UnityEngine;

namespace Hadaf.Animation
{
    /// A character model and its locomotion clips, with each clip's ground speed measured on this model
    /// (the speed at which its planted feet stand still; CharacterLab T6). Built by the editor
    /// (Hadaf.EditorTools.CharacterLabSetup) into a local, git-ignored Resources folder.
    public sealed class CharacterSet : ScriptableObject
    {
        public const string ResourceName = "HadafCharacterRef";

        [System.Serializable]
        public struct Clip
        {
            public AnimationClip Motion;
            /// m/s on this model; 0 for an idle.
            public float GroundSpeed;
        }

        public GameObject Model;
        /// The model's humanScale, for a set that goes without the model (the rooftop's; 0: ask the model).
        public float HumanScale;
        /// Forward locomotion from slowest to fastest; the first is the idle.
        public Clip[] Forward;
        public Clip Backward, StrafeLeft, StrafeRight;
        /// One-shot actions (M5 P7): the penalty kick, the keeper's stance, his dives to his left and right.
        public AnimationClip Penalty, KeeperIdle, DiveLeft, DiveRight;
        /// Street match: a clip and the second in it when the foot meets the ball (or, for the tackle, when the leg is out).
        [System.Serializable]
        public struct Action { public AnimationClip Motion; public float Contact; }
        public Action Pass, Strike, Tackle, Trip, Catch;
        /// Every street clip by its name ("name L": the same one mirrored); Contact is the foot's, or for a loop its sideways speed (m/s).
        public Action[] Street;
        /// Upper limit on the playback rate when the simulation runs faster than the fastest clip.
        public float MaxRate = 2.5f;
        /// Kit templates (T8): the kit maps with colour removed (brightness kept), tinted per team by _BaseColor.
        /// The match makes one material per kit and slot, shared by every player wearing that kit.
        public Material KitShirt, KitShorts;
        /// Original Hadaf kit masks (KitDesign): shirt R = trim, G and B = place on the torso (0: sleeve); shorts R = trim, G = socks, B = under the shirt. Readable, linear.
        public Texture2D KitMaskShirt, KitMaskShorts;
        /// Back numbers (KitDesign): mesh skinned like the shirt; one alpha-tested material template.
        public Mesh KitNumberMesh;
        /// The model's mesh with the shorts' waistband drawn in (KitDesign), so it cannot come through the shirt.
        public Mesh KitBodyMesh;
        public Material KitNumber;
        /// Original fine-knit detail normal for the shirt.
        public Texture2D KitFabricNormal;

        public static CharacterSet LoadRef() => Resources.Load<CharacterSet>(ResourceName);
    }
}
