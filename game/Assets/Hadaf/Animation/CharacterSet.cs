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
        /// Forward locomotion from slowest to fastest; the first is the idle.
        public Clip[] Forward;
        public Clip Backward, StrafeLeft, StrafeRight;
        /// Upper limit on the playback rate when the simulation runs faster than the fastest clip.
        public float MaxRate = 2.5f;

        public static CharacterSet LoadRef() => Resources.Load<CharacterSet>(ResourceName);
    }
}
