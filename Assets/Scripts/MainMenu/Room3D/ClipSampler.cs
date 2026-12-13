using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// summary
// Poses an object at a chosen time of an AnimationClip, in the Editor AND in the built game.
// AnimationClip.SampleAnimation only works for non-legacy clips inside the Editor (the build logs
// "Non-Legacy animations cannot be sampled outside the Editor without an Animator" and nothing moves),
// so this drives the clip through a manual PlayableGraph on an Animator instead.
//
// The Animator (added if missing) has no controller and no root motion: only the clip's curves are written,
// relative to the target, exactly like SampleAnimation(target, time) did.
public class ClipSampler
{
    private readonly AnimationClip clip;
    private PlayableGraph graph;
    private AnimationClipPlayable playable;

    public ClipSampler(GameObject target, AnimationClip clip)
    {
        this.clip = clip;
        Animator animator = target.GetComponent<Animator>();
        if (animator == null) animator = target.AddComponent<Animator>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        graph = PlayableGraph.Create(target.name + "_ClipSampler");
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        playable = AnimationClipPlayable.Create(graph, clip);
        playable.SetApplyFootIK(false);
        AnimationPlayableOutput output = AnimationPlayableOutput.Create(graph, "Clip", animator);
        output.SetSourcePlayable(playable);
        graph.Play();
    }

    // pose the target at this time of the clip (clamped to the clip's length)
    public void Sample(float time)
    {
        if (!graph.IsValid()) return;
        playable.SetTime(Mathf.Clamp(time, 0f, clip.length));
        graph.Evaluate(0f);
    }

    public void Destroy()
    {
        if (graph.IsValid()) graph.Destroy();
    }
}
