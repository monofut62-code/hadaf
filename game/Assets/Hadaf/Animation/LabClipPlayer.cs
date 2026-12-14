using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Hadaf.Animation
{
    /// CharacterLab only: plays one clip on a character through a PlayableGraph, looping, with root motion
    /// discarded (the simulation owns positions). Presentation layer; reads nothing from the simulation.
    [RequireComponent(typeof(Animator))]
    public sealed class LabClipPlayer : MonoBehaviour
    {
        public AnimationClip Clip;
        [Range(0.1f, 3f)] public float Speed = 1f;
        PlayableGraph _graph;

        void OnEnable()
        {
            if (!Clip) return;
            var animator = GetComponent<Animator>();
            animator.applyRootMotion = false;
            _graph = PlayableGraph.Create("LabClipPlayer." + Clip.name);
            var output = AnimationPlayableOutput.Create(_graph, "Pose", animator);
            var clip = AnimationClipPlayable.Create(_graph, Clip);
            clip.SetSpeed(Speed);
            output.SetSourcePlayable(clip);
            _graph.Play();
        }

        void Update()
        {
            if (!_graph.IsValid() || Clip.isLooping) return;
            var p = (AnimationClipPlayable)_graph.GetOutput(0).GetSourcePlayable();
            if (p.GetTime() > Clip.length + 0.5f) p.SetTime(0);   // replay one-shot clips
        }

        void OnDisable()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }
    }
}
